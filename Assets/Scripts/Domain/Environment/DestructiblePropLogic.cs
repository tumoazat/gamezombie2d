using System;
using System.Collections.Generic;
using GameZombie.Domain.Combat;
using GameZombie.Domain.Events;
using GameZombie.Domain.Health;
using GameZombie.Domain.Input;

namespace GameZombie.Domain.Environment
{
    /// <summary>
    /// Pure C# domain logic for destructible and explosive props (ADR-0002, ADR-0007, ADR-0008).
    /// Owns health registration lifecycle, explosion target deduplication, and HealthService DamageRequest submission.
    /// </summary>
    public sealed class DestructiblePropLogic : IDisposable
    {
        public const float DefaultExplosionStagger = 20f;

        private readonly IHealthService _healthService;
        private readonly IEventBus _eventBus;
        private readonly HashSet<EntityId> _uniqueTargets = new HashSet<EntityId>();
        private bool _isRegistered;
        private bool _isDestroyed;
        private bool _isDisposed;

        public DestructiblePropLogic(
            EntityId propId,
            int maxHealth,
            bool isExplosive,
            float explosionRadius,
            int explosionDamage,
            IHealthService healthService,
            IEventBus eventBus = null,
            float explosionStagger = DefaultExplosionStagger)
        {
            if (!propId.IsValid) throw new ArgumentException("Prop EntityId must be valid.", nameof(propId));
            if (maxHealth <= 0) throw new ArgumentOutOfRangeException(nameof(maxHealth), "MaxHealth must be positive.");
            if (explosionRadius < 0f) throw new ArgumentOutOfRangeException(nameof(explosionRadius), "ExplosionRadius cannot be negative.");
            if (explosionDamage < 0) throw new ArgumentOutOfRangeException(nameof(explosionDamage), "ExplosionDamage cannot be negative.");

            PropId = propId;
            MaxHealth = maxHealth;
            IsExplosive = isExplosive;
            ExplosionRadius = explosionRadius;
            ExplosionDamage = explosionDamage;
            ExplosionStagger = Math.Max(0f, explosionStagger);
            _healthService = healthService ?? throw new ArgumentNullException(nameof(healthService));
            _eventBus = eventBus;
        }

        public EntityId PropId { get; }
        public int MaxHealth { get; }
        public bool IsExplosive { get; }
        public float ExplosionRadius { get; }
        public int ExplosionDamage { get; }
        public float ExplosionStagger { get; }
        public bool IsRegistered => _isRegistered;
        public bool IsDestroyed => _isDestroyed;

        public bool Register()
        {
            if (_isDisposed || _isRegistered)
            {
                return false;
            }

            _isRegistered = _healthService.Register(PropId, MaxHealth);
            return _isRegistered;
        }

        public bool ShouldHandleDamage(DamageAppliedEvent evt)
        {
            return !_isDisposed &&
                   !_isDestroyed &&
                   evt.Request.Target == PropId &&
                   evt.AmountApplied > 0;
        }

        public bool TryProcessDeath(
            EntityDiedEvent evt,
            Vector2D origin,
            Func<IReadOnlyList<EntityId>> collectExplosionTargets,
            out int affectedTargets)
        {
            affectedTargets = 0;
            if (_isDisposed || _isDestroyed || evt.Entity != PropId)
            {
                return false;
            }

            _isDestroyed = true;

            if (IsExplosive)
            {
                IReadOnlyList<EntityId> candidates = collectExplosionTargets != null
                    ? collectExplosionTargets()
                    : Array.Empty<EntityId>();

                affectedTargets = TriggerExplosion(origin, candidates);
            }

            return true;
        }

        public int TriggerExplosion(Vector2D origin, IReadOnlyList<EntityId> candidateTargets)
        {
            if (!IsExplosive)
            {
                return 0;
            }

            _uniqueTargets.Clear();
            if (candidateTargets != null)
            {
                for (int i = 0; i < candidateTargets.Count; i++)
                {
                    EntityId target = candidateTargets[i];
                    if (!target.IsValid || target == PropId)
                    {
                        continue;
                    }

                    _uniqueTargets.Add(target);
                }
            }

            int affectedCount = 0;
            if (ExplosionDamage > 0 && _uniqueTargets.Count > 0)
            {
                HitId explosionHitId = HitResolver.GenerateHitId("explosion");
                foreach (EntityId target in _uniqueTargets)
                {
                    DamageRequest request = new DamageRequest(
                        explosionHitId,
                        PropId,
                        target,
                        ExplosionDamage,
                        ExplosionStagger,
                        DamageCause.Hazard,
                        canInterrupt: true);

                    DamageResult result = _healthService.ApplyDamage(request);
                    if (result.Accepted)
                    {
                        affectedCount++;
                    }
                }
            }

            _uniqueTargets.Clear();

            _eventBus?.Publish(new PropExplodedEvent(
                PropId,
                origin,
                ExplosionRadius,
                ExplosionDamage,
                affectedCount));

            return affectedCount;
        }

        public void Dispose()
        {
            if (_isDisposed)
            {
                return;
            }

            _isDisposed = true;
            if (_isRegistered)
            {
                _healthService.Unregister(PropId);
                _isRegistered = false;
            }
        }
    }
}
