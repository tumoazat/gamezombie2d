using System;
using System.Threading;
using GameZombie.Domain.Health;

namespace GameZombie.Domain.Combat
{
    public enum HitZone
    {
        Body,
        Head,
        WeakPoint
    }

    public enum HitResolutionStatus
    {
        Accepted,
        Blocked,
        InvalidTarget
    }

    public readonly struct HitCandidate
    {
        public HitCandidate(
            HitId hitId,
            EntityId source,
            EntityId target,
            HitZone hitZone,
            float distance = 0f,
            bool isBlocked = false,
            bool isWeakPoint = false)
        {
            HitId = hitId;
            Source = source;
            Target = target;
            HitZone = hitZone;
            Distance = distance;
            IsBlocked = isBlocked;
            IsWeakPoint = isWeakPoint;
        }

        public HitCandidate(
            EntityId source,
            EntityId target,
            HitZone hitZone,
            float distance = 0f,
            bool isBlocked = false,
            bool isWeakPoint = false)
            : this(default(HitId), source, target, hitZone, distance, isBlocked, isWeakPoint)
        {
        }

        public HitId HitId { get; }
        public EntityId Source { get; }
        public EntityId Target { get; }
        public HitZone HitZone { get; }
        public float Distance { get; }
        public bool IsBlocked { get; }
        public bool IsWeakPoint { get; }
    }

    public readonly struct TargetRuntimeData
    {
        public TargetRuntimeData(float resistance = 0f, bool isInvulnerable = false)
        {
            Resistance = resistance;
            IsInvulnerable = isInvulnerable;
        }

        public float Resistance { get; }
        public bool IsInvulnerable { get; }
    }

    public readonly struct HitResolution
    {
        public HitResolution(
            HitId hitId,
            EntityId source,
            EntityId target,
            HitResolutionStatus status,
            int damage,
            float staggerAmount,
            HitZone hitZone,
            bool isCritical,
            bool isWeakPoint,
            bool canPenetrate,
            DamageRequest damageRequest)
        {
            HitId = hitId;
            Source = source;
            Target = target;
            Status = status;
            Damage = damage;
            StaggerAmount = staggerAmount;
            HitZone = hitZone;
            IsCritical = isCritical;
            IsWeakPoint = isWeakPoint;
            CanPenetrate = canPenetrate;
            DamageRequest = damageRequest;
        }

        public HitId HitId { get; }
        public EntityId Source { get; }
        public EntityId Target { get; }
        public HitResolutionStatus Status { get; }
        public int Damage { get; }
        public float StaggerAmount { get; }
        public HitZone HitZone { get; }
        public bool IsCritical { get; }
        public bool IsWeakPoint { get; }
        public bool CanPenetrate { get; }
        public DamageRequest DamageRequest { get; }
    }

    public interface IHitResolver
    {
        HitResolution Resolve(
            HitCandidate candidate,
            WeaponDefinition weapon,
            TargetRuntimeData target = default(TargetRuntimeData),
            float criticalMultiplier = 1.0f,
            float upgradeMultiplier = 1.0f);

        DamageRequest CreateDamageRequest(
            HitId hitId,
            EntityId source,
            EntityId target,
            int damage,
            float staggerAmount,
            DamageCause cause = DamageCause.Bullet,
            bool canInterrupt = false);
    }

    public sealed class HitResolver : IHitResolver
    {
        public const float BodyMultiplier = 1.0f;
        public const float HeadMultiplier = 1.5f;
        public const float WeakpointMultiplier = 2.5f;

        private static long _hitCounter;

        public static HitId GenerateHitId(string prefix = "hit")
        {
            long sequence = Interlocked.Increment(ref _hitCounter);
            return new HitId($"{prefix}_{sequence}_{Guid.NewGuid():N}");
        }

        public static float GetHitZoneMultiplier(HitZone zone, bool isWeakPoint = false)
        {
            if (isWeakPoint || zone == HitZone.WeakPoint)
            {
                return WeakpointMultiplier;
            }

            switch (zone)
            {
                case HitZone.Head:
                    return HeadMultiplier;
                case HitZone.Body:
                default:
                    return BodyMultiplier;
            }
        }

        public HitResolution Resolve(
            HitCandidate candidate,
            WeaponDefinition weapon,
            TargetRuntimeData target = default(TargetRuntimeData),
            float criticalMultiplier = 1.0f,
            float upgradeMultiplier = 1.0f)
        {
            if (weapon == null)
            {
                throw new ArgumentNullException(nameof(weapon));
            }

            HitId hitId = candidate.HitId.IsValid ? candidate.HitId : GenerateHitId();

            if (candidate.IsBlocked || target.IsInvulnerable)
            {
                return new HitResolution(
                    hitId,
                    candidate.Source,
                    candidate.Target,
                    HitResolutionStatus.Blocked,
                    0,
                    0f,
                    candidate.HitZone,
                    false,
                    candidate.IsWeakPoint || candidate.HitZone == HitZone.WeakPoint,
                    false,
                    default(DamageRequest));
            }

            if (!candidate.Target.IsValid)
            {
                return new HitResolution(
                    hitId,
                    candidate.Source,
                    candidate.Target,
                    HitResolutionStatus.InvalidTarget,
                    0,
                    0f,
                    candidate.HitZone,
                    false,
                    candidate.IsWeakPoint || candidate.HitZone == HitZone.WeakPoint,
                    false,
                    default(DamageRequest));
            }

            bool isWeakPoint = candidate.IsWeakPoint || candidate.HitZone == HitZone.WeakPoint;
            float hitZoneMultiplier = GetHitZoneMultiplier(candidate.HitZone, isWeakPoint);

            float crit = Math.Max(1.0f, criticalMultiplier);
            float upgrade = Math.Max(1.0f, upgradeMultiplier);
            float rawDamage = weapon.Damage * hitZoneMultiplier * crit * upgrade;

            float resistance = Math.Max(0f, Math.Min(0.99f, target.Resistance));
            rawDamage *= (1.0f - resistance);

            int finalDamage = Math.Max(0, (int)Math.Round(rawDamage, MidpointRounding.AwayFromZero));
            float staggerAmount = weapon.StaggerAmount * hitZoneMultiplier;

            DamageCause cause = weapon.FireMode == FireMode.PelletSpread ? DamageCause.Bullet : DamageCause.Bullet;
            bool canInterrupt = isWeakPoint || crit > 1.0f;

            DamageRequest damageRequest = CreateDamageRequest(
                hitId,
                candidate.Source,
                candidate.Target,
                finalDamage,
                staggerAmount,
                cause,
                canInterrupt);

            return new HitResolution(
                hitId,
                candidate.Source,
                candidate.Target,
                HitResolutionStatus.Accepted,
                finalDamage,
                staggerAmount,
                candidate.HitZone,
                crit > 1.0f,
                isWeakPoint,
                canPenetrate: false,
                damageRequest);
        }

        public DamageRequest CreateDamageRequest(
            HitId hitId,
            EntityId source,
            EntityId target,
            int damage,
            float staggerAmount,
            DamageCause cause = DamageCause.Bullet,
            bool canInterrupt = false)
        {
            HitId validHitId = hitId.IsValid ? hitId : GenerateHitId();
            return new DamageRequest(
                validHitId,
                source,
                target,
                damage,
                staggerAmount,
                cause,
                canInterrupt);
        }
    }
}
