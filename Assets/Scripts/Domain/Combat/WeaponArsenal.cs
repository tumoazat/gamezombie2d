using System;
using System.Collections.Generic;
using GameZombie.Domain.Events;
using GameZombie.Domain.Health;

namespace GameZombie.Domain.Combat
{
    public static class WeaponArsenal
    {
        public static readonly WeaponId ServicePistolId = new WeaponId("weapon.pistol.service");
        public static readonly WeaponId TacticalShotgunId = new WeaponId("weapon.shotgun.tactical");
        public static readonly WeaponId CompactSmgId = new WeaponId("weapon.smg.compact");

        private static readonly float[] AutoSpreadCycle = { -0.5f, 0f, 0.5f, -0.25f, 0.25f };

        public static WeaponDefinition CreateServicePistol()
        {
            return new WeaponDefinition(
                id: ServicePistolId,
                itemId: new ItemId("weapon.pistol.service"),
                displayName: "Service Pistol",
                fireRate: 6f,
                magazineSize: 12,
                damage: 25,
                staggerAmount: 1.0f,
                range: 18f,
                spread: 1.5f,
                reloadDuration: 1.2f,
                ammoType: AmmoType.Handgun,
                fireMode: FireMode.Semi,
                reloadType: ReloadType.Magazine,
                pelletsPerShot: 1);
        }

        public static WeaponDefinition CreateTacticalShotgun()
        {
            return new WeaponDefinition(
                id: TacticalShotgunId,
                itemId: new ItemId("weapon.shotgun.tactical"),
                displayName: "Tactical Shotgun",
                fireRate: 1.25f,
                magazineSize: 6,
                damage: 18,
                staggerAmount: 2.5f,
                range: 10f,
                spread: 14f,
                reloadDuration: 0.55f,
                ammoType: AmmoType.ShotgunShell,
                fireMode: FireMode.PelletSpread,
                reloadType: ReloadType.PerShell,
                pelletsPerShot: 5);
        }

        public static WeaponDefinition CreateCompactSmg()
        {
            return new WeaponDefinition(
                id: CompactSmgId,
                itemId: new ItemId("weapon.smg.compact"),
                displayName: "Compact SMG",
                fireRate: 11f,
                magazineSize: 30,
                damage: 14,
                staggerAmount: 0.45f,
                range: 15f,
                spread: 4.5f,
                reloadDuration: 1.5f,
                ammoType: AmmoType.SmgRound,
                fireMode: FireMode.Auto,
                reloadType: ReloadType.Magazine,
                pelletsPerShot: 1);
        }

        public static IReadOnlyList<WeaponDefinition> CreateDefaultLoadout()
        {
            return new[]
            {
                CreateServicePistol(),
                CreateTacticalShotgun(),
                CreateCompactSmg()
            };
        }

        public static float[] CalculateShotSpreadOffsetsDegrees(WeaponDefinition weapon, int shotCounter = 0)
        {
            if (weapon == null)
            {
                return new[] { 0f };
            }

            if (weapon.FireMode == FireMode.PelletSpread && weapon.PelletsPerShot > 1)
            {
                int pelletCount = weapon.PelletsPerShot;
                float[] offsets = new float[pelletCount];
                float halfSpread = weapon.Spread * 0.5f;
                float step = weapon.Spread / (pelletCount - 1);

                for (int i = 0; i < pelletCount; i++)
                {
                    offsets[i] = -halfSpread + (step * i);
                }

                return offsets;
            }

            if (weapon.Spread <= 0.001f)
            {
                return new[] { 0f };
            }

            if (weapon.FireMode == FireMode.Auto)
            {
                int cycleLength = AutoSpreadCycle.Length;
                int index = ((shotCounter % cycleLength) + cycleLength) % cycleLength;
                return new[] { AutoSpreadCycle[index] * weapon.Spread };
            }

            return new[] { 0f };
        }
    }

    public readonly struct WeaponSwitchedEvent
    {
        public WeaponSwitchedEvent(
            EntityId entity,
            int quickSlotIndex,
            WeaponId previousWeaponId,
            WeaponId newWeaponId,
            AmmoType ammoType,
            FireMode fireMode)
        {
            Entity = entity;
            QuickSlotIndex = quickSlotIndex;
            PreviousWeaponId = previousWeaponId;
            NewWeaponId = newWeaponId;
            AmmoType = ammoType;
            FireMode = fireMode;
        }

        public EntityId Entity { get; }
        public int QuickSlotIndex { get; }
        public WeaponId PreviousWeaponId { get; }
        public WeaponId NewWeaponId { get; }
        public AmmoType AmmoType { get; }
        public FireMode FireMode { get; }
    }

    public sealed class WeaponLoadout
    {
        public const int MaxQuickSlots = 3;

        private readonly WeaponDefinition[] _slots;

        public event Action<WeaponSwitchedEvent> WeaponSwitched;

        public WeaponLoadout(IReadOnlyList<WeaponDefinition> weapons = null, int initialQuickSlot = 1)
        {
            IReadOnlyList<WeaponDefinition> source = (weapons != null && weapons.Count > 0)
                ? weapons
                : WeaponArsenal.CreateDefaultLoadout();

            int count = Math.Min(MaxQuickSlots, source.Count);
            _slots = new WeaponDefinition[count];
            for (int i = 0; i < count; i++)
            {
                _slots[i] = source[i] ?? throw new ArgumentException("Weapon slot definition cannot be null.", nameof(weapons));
            }

            ActiveQuickSlot = (initialQuickSlot >= 1 && initialQuickSlot <= _slots.Length)
                ? initialQuickSlot
                : 1;
            ActiveWeapon = _slots[ActiveQuickSlot - 1];
        }

        public int ActiveQuickSlot { get; private set; }
        public WeaponDefinition ActiveWeapon { get; private set; }
        public IReadOnlyList<WeaponDefinition> Slots => _slots;

        public WeaponDefinition GetWeaponInSlot(int quickSlotIndex)
        {
            if (quickSlotIndex < 1 || quickSlotIndex > _slots.Length)
            {
                return null;
            }

            return _slots[quickSlotIndex - 1];
        }

        public bool TrySwitchSlot(
            int quickSlotIndex,
            EntityId entity = default,
            CombatService combatService = null,
            IEventBus eventBus = null)
        {
            if (quickSlotIndex < 1 || quickSlotIndex > _slots.Length || quickSlotIndex == ActiveQuickSlot)
            {
                return false;
            }

            WeaponDefinition nextWeapon = _slots[quickSlotIndex - 1];
            if (nextWeapon == null)
            {
                return false;
            }

            WeaponId previousWeaponId = ActiveWeapon != null ? ActiveWeapon.Id : default;

            if (combatService != null && entity.IsValid && ActiveWeapon != null)
            {
                combatService.CancelReload(entity, ActiveWeapon.Id);
            }

            ActiveQuickSlot = quickSlotIndex;
            ActiveWeapon = nextWeapon;

            WeaponSwitchedEvent switchedEvent = new WeaponSwitchedEvent(
                entity,
                quickSlotIndex,
                previousWeaponId,
                nextWeapon.Id,
                nextWeapon.AmmoType,
                nextWeapon.FireMode);

            WeaponSwitched?.Invoke(switchedEvent);
            eventBus?.Publish(switchedEvent);

            return true;
        }
    }
}
