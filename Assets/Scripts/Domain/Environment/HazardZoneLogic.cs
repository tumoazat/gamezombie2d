using System;
using System.Collections.Generic;
using GameZombie.Domain.Combat;
using GameZombie.Domain.Events;
using GameZombie.Domain.Health;

namespace GameZombie.Domain.Environment
{
    public enum HazardZoneType
    {
        AcidPool = 0,
        FirePool = 1
    }

    public readonly struct HazardDamageAppliedEvent
    {
        public HazardDamageAppliedEvent(
            string hazardId,
            HazardZoneType hazardType,
            EntityId target,
            int damageApplied)
        {
            HazardId = hazardId ?? string.Empty;
            HazardType = hazardType;
            Target = target;
            DamageApplied = damageApplied;
        }

        public string HazardId { get; }
        public HazardZoneType HazardType { get; }
        public EntityId Target { get; }
        public int DamageApplied { get; }
    }

    /// <summary>
    /// Pure C# domain logic for floor hazard zones (AcidPool, FirePool) per ADR-0001, ADR-0002, ADR-0007.
    /// Applies periodic DamageCause.Hazard damage through IHealthService while respecting tick intervals
    /// and dodge immunity windows.
    /// </summary>
    public sealed class HazardZoneLogic
    {
        private readonly IEventBus _eventBus;
        private readonly Dictionary<EntityId, float> _lastTickTimeByTarget = new Dictionary<EntityId, float>();

        public HazardZoneLogic(
            string hazardId,
            HazardZoneType hazardType,
            int damagePerTick = 12,
            float tickInterval = 0.75f,
            float radius = 1.6f,
            IEventBus eventBus = null)
        {
            string normalizedId = string.IsNullOrWhiteSpace(hazardId) ? "hazard.zone" : hazardId.Trim();
            HazardId = normalizedId;
            HazardType = hazardType;
            DamagePerTick = Math.Max(1, damagePerTick);
            TickInterval = Math.Max(0.05f, tickInterval);
            Radius = Math.Max(0.1f, radius);
            HazardEntityId = new EntityId(normalizedId);
            _eventBus = eventBus;
        }

        public string HazardId { get; }
        public HazardZoneType HazardType { get; }
        public int DamagePerTick { get; }
        public float TickInterval { get; }
        public float Radius { get; }
        public EntityId HazardEntityId { get; }

        public event Action<HazardDamageAppliedEvent> OnHazardDamageApplied;

        public bool CanTickTarget(EntityId target, float currentTime)
        {
            if (!target.IsValid)
            {
                return false;
            }

            if (_lastTickTimeByTarget.TryGetValue(target, out float lastTime) && currentTime >= 0f)
            {
                return (currentTime - lastTime) >= TickInterval - 0.0001f;
            }

            return true;
        }

        public DamageResult TryApplyHazardTick(EntityId target, IHealthService healthService, float currentTime = -1f)
        {
            if (!target.IsValid || healthService == null)
            {
                return DamageResult.Rejected(DamageRejectionReason.MissingTarget);
            }

            HealthSnapshot snap = healthService.Read(target);
            if (snap.MaxHealth <= 0 || snap.State == HealthState.Dead || snap.CurrentHealth <= 0)
            {
                return DamageResult.Rejected(DamageRejectionReason.Dead);
            }

            if (currentTime >= 0f && !CanTickTarget(target, currentTime))
            {
                return DamageResult.Rejected(DamageRejectionReason.InvalidRequest);
            }

            DamageRequest req = new DamageRequest(
                HitResolver.GenerateHitId("hazard"),
                HazardEntityId,
                target,
                DamagePerTick,
                staggerAmount: 0f,
                cause: DamageCause.Hazard,
                canInterrupt: false);

            DamageResult res = healthService.ApplyDamage(req);
            if (res.Accepted && res.AmountApplied > 0)
            {
                if (currentTime >= 0f)
                {
                    _lastTickTimeByTarget[target] = currentTime;
                }

                HazardDamageAppliedEvent evt = new HazardDamageAppliedEvent(
                    HazardId,
                    HazardType,
                    target,
                    res.AmountApplied);

                OnHazardDamageApplied?.Invoke(evt);
                _eventBus?.Publish(evt);
            }

            return res;
        }

        public void ResetCooldowns() => _lastTickTimeByTarget.Clear();
    }
}
