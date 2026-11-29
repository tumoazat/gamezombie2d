using System;
using System.Collections.Generic;

namespace GameZombie.Domain.Health
{
    public readonly struct EntityId : IEquatable<EntityId>
    {
        public EntityId(string value)
        {
            Value = value == null ? string.Empty : value.Trim();
        }

        public string Value { get; }
        public bool IsValid => !string.IsNullOrEmpty(Value);

        public bool Equals(EntityId other) => string.Equals(Value, other.Value, StringComparison.Ordinal);
        public override bool Equals(object obj) => obj is EntityId other && Equals(other);
        public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Value ?? string.Empty);
        public override string ToString() => Value;

        public static bool operator ==(EntityId left, EntityId right) => left.Equals(right);
        public static bool operator !=(EntityId left, EntityId right) => !left.Equals(right);
    }

    public readonly struct HitId : IEquatable<HitId>
    {
        public HitId(string value)
        {
            Value = value == null ? string.Empty : value.Trim();
        }

        public string Value { get; }
        public bool IsValid => !string.IsNullOrEmpty(Value);

        public bool Equals(HitId other) => string.Equals(Value, other.Value, StringComparison.Ordinal);
        public override bool Equals(object obj) => obj is HitId other && Equals(other);
        public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Value ?? string.Empty);
        public override string ToString() => Value;

        public static bool operator ==(HitId left, HitId right) => left.Equals(right);
        public static bool operator !=(HitId left, HitId right) => !left.Equals(right);
    }

    public enum HealthState
    {
        Alive,
        Dead
    }

    public enum DamageCause
    {
        Unknown,
        Bullet,
        Projectile,
        Melee,
        Hazard,
        Scripted
    }

    public enum ImmunityReason
    {
        Dodge,
        HurtRecovery,
        Scripted,
        InvulnerablePhase
    }

    public enum DamageRejectionReason
    {
        None,
        MissingTarget,
        InvalidRequest,
        Dead,
        Immune,
        DuplicateHit
    }

    public interface IHealthClock
    {
        float Now { get; }
    }

    public readonly struct ImmunityRequest
    {
        public ImmunityRequest(float durationSeconds, ImmunityReason reason)
        {
            DurationSeconds = durationSeconds;
            Reason = reason;
        }

        public float DurationSeconds { get; }
        public ImmunityReason Reason { get; }
    }

    public readonly struct DamageRequest
    {
        public DamageRequest(
            HitId hitId,
            EntityId source,
            EntityId target,
            int amount,
            float staggerAmount,
            DamageCause cause,
            bool canInterrupt)
        {
            HitId = hitId;
            Source = source;
            Target = target;
            Amount = amount;
            StaggerAmount = staggerAmount;
            Cause = cause;
            CanInterrupt = canInterrupt;
        }

        public HitId HitId { get; }
        public EntityId Source { get; }
        public EntityId Target { get; }
        public int Amount { get; }
        public float StaggerAmount { get; }
        public DamageCause Cause { get; }
        public bool CanInterrupt { get; }
    }

    public readonly struct HealRequest
    {
        public HealRequest(EntityId source, EntityId target, int amount)
        {
            Source = source;
            Target = target;
            Amount = amount;
        }

        public EntityId Source { get; }
        public EntityId Target { get; }
        public int Amount { get; }
    }

    public readonly struct HealthSnapshot
    {
        public HealthSnapshot(EntityId entity, int currentHealth, int maxHealth, HealthState state, bool isImmune)
        {
            Entity = entity;
            CurrentHealth = currentHealth;
            MaxHealth = maxHealth;
            State = state;
            IsImmune = isImmune;
        }

        public EntityId Entity { get; }
        public int CurrentHealth { get; }
        public int MaxHealth { get; }
        public HealthState State { get; }
        public bool IsImmune { get; }
    }

    public readonly struct DamageResult
    {
        public DamageResult(
            bool accepted,
            int amountApplied,
            float staggerApplied,
            bool killed,
            DamageRejectionReason rejectionReason)
        {
            Accepted = accepted;
            AmountApplied = amountApplied;
            StaggerApplied = staggerApplied;
            Killed = killed;
            RejectionReason = rejectionReason;
        }

        public bool Accepted { get; }
        public int AmountApplied { get; }
        public float StaggerApplied { get; }
        public bool Killed { get; }
        public DamageRejectionReason RejectionReason { get; }

        public static DamageResult Rejected(DamageRejectionReason reason)
        {
            return new DamageResult(false, 0, 0f, false, reason);
        }
    }

    public readonly struct HealResult
    {
        public HealResult(bool accepted, int amountApplied, DamageRejectionReason rejectionReason)
        {
            Accepted = accepted;
            AmountApplied = amountApplied;
            RejectionReason = rejectionReason;
        }

        public bool Accepted { get; }
        public int AmountApplied { get; }
        public DamageRejectionReason RejectionReason { get; }
    }

    public readonly struct DamageAppliedEvent
    {
        public DamageAppliedEvent(DamageRequest request, int amountApplied, int remainingHealth)
        {
            Request = request;
            AmountApplied = amountApplied;
            RemainingHealth = remainingHealth;
        }

        public DamageRequest Request { get; }
        public int AmountApplied { get; }
        public int RemainingHealth { get; }
    }

    public readonly struct EntityDiedEvent
    {
        public EntityDiedEvent(EntityId entity, EntityId killer, DamageCause cause)
        {
            Entity = entity;
            Killer = killer;
            Cause = cause;
        }

        public EntityId Entity { get; }
        public EntityId Killer { get; }
        public DamageCause Cause { get; }
    }

    public readonly struct HealthHealedEvent
    {
        public HealthHealedEvent(HealRequest request, int amountApplied, int resultingHealth)
        {
            Request = request;
            AmountApplied = amountApplied;
            ResultingHealth = resultingHealth;
        }

        public HealRequest Request { get; }
        public int AmountApplied { get; }
        public int ResultingHealth { get; }
    }

    public interface IHealthService
    {
        event Action<DamageAppliedEvent> DamageApplied;
        event Action<EntityDiedEvent> EntityDied;
        event Action<HealthHealedEvent> HealthHealed;

        bool Register(EntityId entity, int maxHealth);
        bool Unregister(EntityId entity);
        HealthSnapshot Read(EntityId entity);
        bool TryBeginImmunity(EntityId entity, ImmunityRequest request);
        DamageResult ApplyDamage(DamageRequest request);
        HealResult TryHeal(HealRequest request);
    }

    public sealed class HealthService : IHealthService
    {
        private const int MaxRememberedHitsPerEntity = 256;
        private readonly IHealthClock _clock;
        private readonly Dictionary<EntityId, HealthStateData> _entities = new Dictionary<EntityId, HealthStateData>();

        public HealthService(IHealthClock clock)
        {
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        }

        public event Action<DamageAppliedEvent> DamageApplied;
        public event Action<EntityDiedEvent> EntityDied;
        public event Action<HealthHealedEvent> HealthHealed;

        public bool Register(EntityId entity, int maxHealth)
        {
            if (!entity.IsValid || maxHealth <= 0 || _entities.ContainsKey(entity))
            {
                return false;
            }

            _entities.Add(entity, new HealthStateData(maxHealth));
            return true;
        }

        public bool Unregister(EntityId entity) => _entities.Remove(entity);

        public HealthSnapshot Read(EntityId entity)
        {
            HealthStateData data;
            if (!_entities.TryGetValue(entity, out data))
            {
                return default(HealthSnapshot);
            }

            return new HealthSnapshot(
                entity,
                data.CurrentHealth,
                data.MaxHealth,
                data.State,
                data.ImmunityUntil > _clock.Now);
        }

        public bool TryBeginImmunity(EntityId entity, ImmunityRequest request)
        {
            HealthStateData data;
            if (!_entities.TryGetValue(entity, out data) || data.State == HealthState.Dead || request.DurationSeconds <= 0f)
            {
                return false;
            }

            float requestedUntil = _clock.Now + request.DurationSeconds;
            if (requestedUntil > data.ImmunityUntil)
            {
                data.ImmunityUntil = requestedUntil;
            }

            return true;
        }

        public DamageResult ApplyDamage(DamageRequest request)
        {
            HealthStateData data;
            if (!_entities.TryGetValue(request.Target, out data))
            {
                return DamageResult.Rejected(DamageRejectionReason.MissingTarget);
            }

            if (!request.HitId.IsValid || request.Amount <= 0 || !request.Target.IsValid)
            {
                return DamageResult.Rejected(DamageRejectionReason.InvalidRequest);
            }

            if (data.State == HealthState.Dead)
            {
                return DamageResult.Rejected(DamageRejectionReason.Dead);
            }

            if (data.ImmunityUntil > _clock.Now)
            {
                return DamageResult.Rejected(DamageRejectionReason.Immune);
            }

            if (data.ProcessedHitIds.Contains(request.HitId))
            {
                return DamageResult.Rejected(DamageRejectionReason.DuplicateHit);
            }

            data.RememberHit(request.HitId);
            int amountApplied = Math.Min(request.Amount, data.CurrentHealth);
            data.CurrentHealth -= amountApplied;
            bool killed = data.CurrentHealth == 0;
            if (killed)
            {
                data.State = HealthState.Dead;
                data.ImmunityUntil = 0f;
            }

            DamageResult result = new DamageResult(
                true,
                amountApplied,
                request.StaggerAmount,
                killed,
                DamageRejectionReason.None);

            DamageApplied?.Invoke(new DamageAppliedEvent(request, amountApplied, data.CurrentHealth));
            if (killed)
            {
                EntityDied?.Invoke(new EntityDiedEvent(request.Target, request.Source, request.Cause));
            }

            return result;
        }

        public HealResult TryHeal(HealRequest request)
        {
            HealthStateData data;
            if (!_entities.TryGetValue(request.Target, out data))
            {
                return new HealResult(false, 0, DamageRejectionReason.MissingTarget);
            }

            if (request.Amount <= 0 || !request.Target.IsValid)
            {
                return new HealResult(false, 0, DamageRejectionReason.InvalidRequest);
            }

            if (data.State == HealthState.Dead)
            {
                return new HealResult(false, 0, DamageRejectionReason.Dead);
            }

            int amountApplied = Math.Min(request.Amount, data.MaxHealth - data.CurrentHealth);
            if (amountApplied <= 0)
            {
                return new HealResult(false, 0, DamageRejectionReason.None);
            }

            data.CurrentHealth += amountApplied;
            HealthHealed?.Invoke(new HealthHealedEvent(request, amountApplied, data.CurrentHealth));
            return new HealResult(true, amountApplied, DamageRejectionReason.None);
        }

        private sealed class HealthStateData
        {
            private readonly Queue<HitId> _processedHitOrder = new Queue<HitId>();

            public HealthStateData(int maxHealth)
            {
                MaxHealth = maxHealth;
                CurrentHealth = maxHealth;
                State = HealthState.Alive;
                ProcessedHitIds = new HashSet<HitId>();
            }

            public int CurrentHealth;
            public int MaxHealth;
            public HealthState State;
            public float ImmunityUntil;
            public HashSet<HitId> ProcessedHitIds { get; }

            public void RememberHit(HitId hitId)
            {
                if (!ProcessedHitIds.Add(hitId))
                {
                    return;
                }

                _processedHitOrder.Enqueue(hitId);
                while (_processedHitOrder.Count > MaxRememberedHitsPerEntity)
                {
                    ProcessedHitIds.Remove(_processedHitOrder.Dequeue());
                }
            }
        }
    }
}
