using System;
using System.Collections.Generic;
using GameZombie.Domain.Events;
using GameZombie.Domain.Health;

namespace GameZombie.Domain.Combat
{
    public interface ICombatClock
    {
        float Now { get; }
    }

    public sealed class DefaultCombatClock : ICombatClock
    {
        public float Now => 0f;
    }

    public interface IReserveAmmoProvider
    {
        int GetReserveAmmo(EntityId entity, AmmoType ammoType);
        int ConsumeAmmo(EntityId entity, AmmoType ammoType, int requestedAmount);
    }

    public enum FireRejectionReason
    {
        None,
        OutOfAmmo,
        Cooldown,
        Reloading,
        InvalidShooter,
        InvalidWeapon
    }

    public enum ReloadRejectionReason
    {
        None,
        MagazineFull,
        NoReserveAmmo,
        AlreadyReloading,
        InvalidEntity,
        InvalidWeapon
    }

    public readonly struct FireCommand
    {
        public FireCommand(
            EntityId shooter,
            WeaponDefinition weapon,
            IReadOnlyList<HitCandidate> targets = null)
        {
            Shooter = shooter;
            Weapon = weapon;
            Targets = targets ?? Array.Empty<HitCandidate>();
        }

        public FireCommand(
            EntityId shooter,
            WeaponDefinition weapon,
            HitCandidate target)
            : this(shooter, weapon, new[] { target })
        {
        }

        public EntityId Shooter { get; }
        public WeaponDefinition Weapon { get; }
        public IReadOnlyList<HitCandidate> Targets { get; }
    }

    public readonly struct FireResult
    {
        public FireResult(
            bool success,
            FireRejectionReason rejectionReason,
            int remainingMagazineAmmo,
            int remainingReserveAmmo,
            IReadOnlyList<HitResolution> hitResolutions = null,
            IReadOnlyList<DamageResult> damageResults = null)
        {
            Success = success;
            RejectionReason = rejectionReason;
            RemainingMagazineAmmo = remainingMagazineAmmo;
            RemainingReserveAmmo = remainingReserveAmmo;
            HitResolutions = hitResolutions ?? Array.Empty<HitResolution>();
            DamageResults = damageResults ?? Array.Empty<DamageResult>();
        }

        public bool Success { get; }
        public FireRejectionReason RejectionReason { get; }
        public int RemainingMagazineAmmo { get; }
        public int RemainingReserveAmmo { get; }
        public IReadOnlyList<HitResolution> HitResolutions { get; }
        public IReadOnlyList<DamageResult> DamageResults { get; }

        public static FireResult Successful(
            int remainingMagazineAmmo,
            int remainingReserveAmmo,
            IReadOnlyList<HitResolution> hitResolutions = null,
            IReadOnlyList<DamageResult> damageResults = null)
        {
            return new FireResult(
                true,
                FireRejectionReason.None,
                remainingMagazineAmmo,
                remainingReserveAmmo,
                hitResolutions,
                damageResults);
        }

        public static FireResult Rejected(
            FireRejectionReason reason,
            int remainingMagazineAmmo = 0,
            int remainingReserveAmmo = 0)
        {
            return new FireResult(
                false,
                reason,
                remainingMagazineAmmo,
                remainingReserveAmmo);
        }
    }

    public readonly struct ReloadCommand
    {
        public ReloadCommand(
            EntityId entity,
            WeaponDefinition weapon,
            int? requestedAmount = null)
        {
            Entity = entity;
            Weapon = weapon;
            RequestedAmount = requestedAmount;
        }

        public EntityId Entity { get; }
        public WeaponDefinition Weapon { get; }
        public int? RequestedAmount { get; }
    }

    public readonly struct ReloadResult
    {
        public ReloadResult(
            bool success,
            ReloadRejectionReason rejectionReason,
            int ammoAdded,
            int newMagazineAmmo,
            int remainingReserveAmmo,
            float reloadDuration)
        {
            Success = success;
            RejectionReason = rejectionReason;
            AmmoAdded = ammoAdded;
            NewMagazineAmmo = newMagazineAmmo;
            RemainingReserveAmmo = remainingReserveAmmo;
            ReloadDuration = reloadDuration;
        }

        public bool Success { get; }
        public ReloadRejectionReason RejectionReason { get; }
        public int AmmoAdded { get; }
        public int NewMagazineAmmo { get; }
        public int RemainingReserveAmmo { get; }
        public float ReloadDuration { get; }

        public static ReloadResult Successful(
            int ammoAdded,
            int newMagazineAmmo,
            int remainingReserveAmmo,
            float reloadDuration)
        {
            return new ReloadResult(
                true,
                ReloadRejectionReason.None,
                ammoAdded,
                newMagazineAmmo,
                remainingReserveAmmo,
                reloadDuration);
        }

        public static ReloadResult Rejected(
            ReloadRejectionReason reason,
            int currentMagazineAmmo = 0,
            int remainingReserveAmmo = 0)
        {
            return new ReloadResult(
                false,
                reason,
                0,
                currentMagazineAmmo,
                remainingReserveAmmo,
                0f);
        }
    }

    public readonly struct WeaponFiredEvent
    {
        public WeaponFiredEvent(
            EntityId shooter,
            WeaponId weaponId,
            AmmoType ammoType,
            FireMode fireMode,
            int remainingMagazineAmmo,
            int remainingReserveAmmo)
        {
            Shooter = shooter;
            WeaponId = weaponId;
            AmmoType = ammoType;
            FireMode = fireMode;
            RemainingMagazineAmmo = remainingMagazineAmmo;
            RemainingReserveAmmo = remainingReserveAmmo;
        }

        public EntityId Shooter { get; }
        public WeaponId WeaponId { get; }
        public AmmoType AmmoType { get; }
        public FireMode FireMode { get; }
        public int RemainingMagazineAmmo { get; }
        public int RemainingReserveAmmo { get; }
    }

    public readonly struct CombatHitResolvedEvent
    {
        public CombatHitResolvedEvent(
            HitResolution resolution,
            WeaponId weaponId,
            AmmoType ammoType,
            bool damageAccepted,
            bool killed)
        {
            Resolution = resolution;
            WeaponId = weaponId;
            AmmoType = ammoType;
            DamageAccepted = damageAccepted;
            Killed = killed;
        }

        public HitResolution Resolution { get; }
        public WeaponId WeaponId { get; }
        public AmmoType AmmoType { get; }
        public bool DamageAccepted { get; }
        public bool Killed { get; }
    }

    public sealed class WeaponCombatState
    {
        public WeaponCombatState(WeaponDefinition definition, int initialMagazineAmmo, int initialReserveAmmo)
        {
            Definition = definition ?? throw new ArgumentNullException(nameof(definition));
            MagazineAmmo = Math.Max(0, initialMagazineAmmo);
            ReserveAmmo = Math.Max(0, initialReserveAmmo);
            LastFireTime = -1000f;
        }

        public WeaponDefinition Definition { get; set; }
        public int MagazineAmmo { get; set; }
        public int ReserveAmmo { get; set; }
        public float LastFireTime { get; set; }
        public bool IsReloading { get; set; }
        public float ReloadEndTime { get; set; }
    }

    public sealed class CombatService
    {
        private readonly struct EntityWeaponKey : IEquatable<EntityWeaponKey>
        {
            public EntityWeaponKey(EntityId entity, WeaponId weapon)
            {
                Entity = entity;
                Weapon = weapon;
            }

            public EntityId Entity { get; }
            public WeaponId Weapon { get; }

            public bool Equals(EntityWeaponKey other) => Entity.Equals(other.Entity) && Weapon.Equals(other.Weapon);
            public override bool Equals(object obj) => obj is EntityWeaponKey other && Equals(other);
            public override int GetHashCode() => (Entity.GetHashCode() * 397) ^ Weapon.GetHashCode();
        }

        private readonly IHealthService _healthService;
        private readonly IHitResolver _hitResolver;
        private readonly ICombatClock _clock;
        private readonly IReserveAmmoProvider _ammoProvider;
        private readonly IEventBus _eventBus;
        private readonly Dictionary<EntityWeaponKey, WeaponCombatState> _states =
            new Dictionary<EntityWeaponKey, WeaponCombatState>();

        public event Action<WeaponFiredEvent> WeaponFired;
        public event Action<CombatHitResolvedEvent> HitResolved;

        public CombatService(
            IHealthService healthService,
            IHitResolver hitResolver = null,
            ICombatClock clock = null,
            IReserveAmmoProvider ammoProvider = null,
            IEventBus eventBus = null)
        {
            _healthService = healthService ?? throw new ArgumentNullException(nameof(healthService));
            _hitResolver = hitResolver ?? new HitResolver();
            _clock = clock ?? new DefaultCombatClock();
            _ammoProvider = ammoProvider;
            _eventBus = eventBus;
        }

        public void InitializeWeapon(EntityId entity, WeaponDefinition weapon, int initialMagazineAmmo, int initialReserveAmmo)
        {
            if (!entity.IsValid || weapon == null)
            {
                return;
            }

            EntityWeaponKey key = new EntityWeaponKey(entity, weapon.Id);
            _states[key] = new WeaponCombatState(weapon, initialMagazineAmmo, initialReserveAmmo);
        }

        public void SetAmmo(EntityId entity, WeaponId weaponId, int magazineAmmo, int reserveAmmo)
        {
            EntityWeaponKey key = new EntityWeaponKey(entity, weaponId);
            if (_states.TryGetValue(key, out WeaponCombatState state))
            {
                state.MagazineAmmo = Math.Max(0, magazineAmmo);
                state.ReserveAmmo = Math.Max(0, reserveAmmo);
            }
        }

        public int GetMagazineAmmo(EntityId entity, WeaponId weaponId)
        {
            EntityWeaponKey key = new EntityWeaponKey(entity, weaponId);
            return _states.TryGetValue(key, out WeaponCombatState state) ? state.MagazineAmmo : 0;
        }

        public int GetReserveAmmo(EntityId entity, WeaponId weaponId)
        {
            EntityWeaponKey key = new EntityWeaponKey(entity, weaponId);
            if (_states.TryGetValue(key, out WeaponCombatState state))
            {
                return GetAvailableReserve(entity, state.Definition.AmmoType, state);
            }

            return 0;
        }

        public bool IsReloading(EntityId entity, WeaponId weaponId)
        {
            EntityWeaponKey key = new EntityWeaponKey(entity, weaponId);
            if (_states.TryGetValue(key, out WeaponCombatState state))
            {
                if (state.IsReloading && _clock.Now >= state.ReloadEndTime)
                {
                    state.IsReloading = false;
                }

                return state.IsReloading;
            }

            return false;
        }

        public bool CancelReload(EntityId entity, WeaponId weaponId)
        {
            EntityWeaponKey key = new EntityWeaponKey(entity, weaponId);
            if (_states.TryGetValue(key, out WeaponCombatState state) && state.IsReloading)
            {
                state.IsReloading = false;
                state.ReloadEndTime = 0f;
                return true;
            }

            return false;
        }

        public FireResult TryFire(FireCommand command)
        {
            if (!command.Shooter.IsValid)
            {
                return FireResult.Rejected(FireRejectionReason.InvalidShooter);
            }

            if (command.Weapon == null)
            {
                return FireResult.Rejected(FireRejectionReason.InvalidWeapon);
            }

            WeaponCombatState state = GetOrCreateState(command.Shooter, command.Weapon);
            int currentReserve = GetAvailableReserve(command.Shooter, command.Weapon.AmmoType, state);

            if (state.IsReloading)
            {
                if (_clock.Now >= state.ReloadEndTime)
                {
                    state.IsReloading = false;
                }
                else
                {
                    return FireResult.Rejected(FireRejectionReason.Reloading, state.MagazineAmmo, currentReserve);
                }
            }

            float fireInterval = command.Weapon.FireInterval;
            if (_clock.Now - state.LastFireTime < fireInterval)
            {
                return FireResult.Rejected(FireRejectionReason.Cooldown, state.MagazineAmmo, currentReserve);
            }

            if (state.MagazineAmmo <= 0)
            {
                return FireResult.Rejected(FireRejectionReason.OutOfAmmo, 0, currentReserve);
            }

            // Consume magazine ammo and update fire timestamp
            state.MagazineAmmo -= 1;
            state.LastFireTime = _clock.Now;

            EmitWeaponFired(new WeaponFiredEvent(
                command.Shooter,
                command.Weapon.Id,
                command.Weapon.AmmoType,
                command.Weapon.FireMode,
                state.MagazineAmmo,
                currentReserve));

            List<HitResolution> hitResolutions = null;
            List<DamageResult> damageResults = null;

            if (command.Targets != null && command.Targets.Count > 0)
            {
                hitResolutions = new List<HitResolution>(command.Targets.Count);
                damageResults = new List<DamageResult>(command.Targets.Count);

                for (int i = 0; i < command.Targets.Count; i++)
                {
                    HitCandidate candidate = command.Targets[i];
                    if (!candidate.HitId.IsValid)
                    {
                        candidate = new HitCandidate(
                            HitResolver.GenerateHitId(),
                            candidate.Source.IsValid ? candidate.Source : command.Shooter,
                            candidate.Target,
                            candidate.HitZone,
                            candidate.Distance,
                            candidate.IsBlocked,
                            candidate.IsWeakPoint);
                    }

                    HitResolution resolution = _hitResolver.Resolve(candidate, command.Weapon);
                    hitResolutions.Add(resolution);

                    bool damageAccepted = false;
                    bool killed = false;
                    if (resolution.Status == HitResolutionStatus.Accepted && resolution.DamageRequest.HitId.IsValid)
                    {
                        DamageResult damageResult = _healthService.ApplyDamage(resolution.DamageRequest);
                        damageResults.Add(damageResult);
                        damageAccepted = damageResult.Accepted;
                        killed = damageResult.Killed;
                    }

                    EmitHitResolved(new CombatHitResolvedEvent(
                        resolution,
                        command.Weapon.Id,
                        command.Weapon.AmmoType,
                        damageAccepted,
                        killed));
                }
            }

            return FireResult.Successful(
                state.MagazineAmmo,
                currentReserve,
                hitResolutions,
                damageResults);
        }

        public ReloadResult TryReload(ReloadCommand command)
        {
            if (!command.Entity.IsValid)
            {
                return ReloadResult.Rejected(ReloadRejectionReason.InvalidEntity);
            }

            if (command.Weapon == null)
            {
                return ReloadResult.Rejected(ReloadRejectionReason.InvalidWeapon);
            }

            WeaponCombatState state = GetOrCreateState(command.Entity, command.Weapon);
            int availableReserve = GetAvailableReserve(command.Entity, command.Weapon.AmmoType, state);

            if (state.MagazineAmmo >= command.Weapon.MagazineSize)
            {
                return ReloadResult.Rejected(ReloadRejectionReason.MagazineFull, state.MagazineAmmo, availableReserve);
            }

            if (availableReserve <= 0)
            {
                return ReloadResult.Rejected(ReloadRejectionReason.NoReserveAmmo, state.MagazineAmmo, 0);
            }

            int needed = command.Weapon.MagazineSize - state.MagazineAmmo;
            int maxPossible = Math.Min(needed, availableReserve);

            int amountToReload;
            if (command.RequestedAmount.HasValue && command.RequestedAmount.Value > 0)
            {
                amountToReload = Math.Min(command.RequestedAmount.Value, maxPossible);
            }
            else if (command.Weapon.ReloadType == ReloadType.PerShell ||
                     (command.Weapon.AmmoType == AmmoType.ShotgunShell && command.Weapon.ReloadType != ReloadType.Magazine))
            {
                // Shotgun shell reload increments by 1 shell per reload command
                amountToReload = Math.Min(1, maxPossible);
            }
            else
            {
                // Standard magazine reload fills entire remaining capacity up to reserve
                amountToReload = maxPossible;
            }

            if (amountToReload <= 0)
            {
                return ReloadResult.Rejected(ReloadRejectionReason.MagazineFull, state.MagazineAmmo, availableReserve);
            }

            int consumed;
            if (_ammoProvider != null)
            {
                consumed = _ammoProvider.ConsumeAmmo(command.Entity, command.Weapon.AmmoType, amountToReload);
            }
            else
            {
                consumed = Math.Min(amountToReload, state.ReserveAmmo);
                state.ReserveAmmo -= consumed;
            }

            state.MagazineAmmo += consumed;
            state.IsReloading = command.Weapon.ReloadDuration > 0f;
            state.ReloadEndTime = _clock.Now + command.Weapon.ReloadDuration;

            int remainingReserve = GetAvailableReserve(command.Entity, command.Weapon.AmmoType, state);
            return ReloadResult.Successful(
                consumed,
                state.MagazineAmmo,
                remainingReserve,
                command.Weapon.ReloadDuration);
        }

        public HitResolution ProcessHit(
            HitCandidate candidate,
            WeaponDefinition weapon,
            TargetRuntimeData targetData = default(TargetRuntimeData),
            float criticalMultiplier = 1.0f,
            float upgradeMultiplier = 1.0f)
        {
            if (weapon == null)
            {
                throw new ArgumentNullException(nameof(weapon));
            }

            HitCandidate validCandidate = candidate.HitId.IsValid
                ? candidate
                : new HitCandidate(
                    HitResolver.GenerateHitId(),
                    candidate.Source,
                    candidate.Target,
                    candidate.HitZone,
                    candidate.Distance,
                    candidate.IsBlocked,
                    candidate.IsWeakPoint);

            HitResolution resolution = _hitResolver.Resolve(
                validCandidate,
                weapon,
                targetData,
                criticalMultiplier,
                upgradeMultiplier);

            bool damageAccepted = false;
            bool killed = false;
            if (resolution.Status == HitResolutionStatus.Accepted && resolution.DamageRequest.HitId.IsValid)
            {
                DamageResult damageResult = _healthService.ApplyDamage(resolution.DamageRequest);
                damageAccepted = damageResult.Accepted;
                killed = damageResult.Killed;
            }

            EmitHitResolved(new CombatHitResolvedEvent(
                resolution,
                weapon.Id,
                weapon.AmmoType,
                damageAccepted,
                killed));

            return resolution;
        }

        private void EmitWeaponFired(WeaponFiredEvent evt)
        {
            WeaponFired?.Invoke(evt);
            _eventBus?.Publish(evt);
        }

        private void EmitHitResolved(CombatHitResolvedEvent evt)
        {
            HitResolved?.Invoke(evt);
            _eventBus?.Publish(evt);
        }

        private WeaponCombatState GetOrCreateState(EntityId entity, WeaponDefinition weapon)
        {
            EntityWeaponKey key = new EntityWeaponKey(entity, weapon.Id);
            if (!_states.TryGetValue(key, out WeaponCombatState state))
            {
                int reserve = _ammoProvider != null
                    ? _ammoProvider.GetReserveAmmo(entity, weapon.AmmoType)
                    : 0;

                state = new WeaponCombatState(weapon, weapon.MagazineSize, reserve);
                _states[key] = state;
            }

            return state;
        }

        private int GetAvailableReserve(EntityId entity, AmmoType ammoType, WeaponCombatState state)
        {
            if (_ammoProvider != null)
            {
                return _ammoProvider.GetReserveAmmo(entity, ammoType);
            }

            return state.ReserveAmmo;
        }
    }
}
