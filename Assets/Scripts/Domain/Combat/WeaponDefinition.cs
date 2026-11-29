using System;

namespace GameZombie.Domain.Combat
{
    public readonly struct WeaponId : IEquatable<WeaponId>
    {
        public WeaponId(string value)
        {
            Value = value == null ? string.Empty : value.Trim();
        }

        public string Value { get; }
        public bool IsValid => !string.IsNullOrEmpty(Value);

        public bool Equals(WeaponId other) => string.Equals(Value, other.Value, StringComparison.Ordinal);
        public override bool Equals(object obj) => obj is WeaponId other && Equals(other);
        public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Value ?? string.Empty);
        public override string ToString() => Value;

        public static bool operator ==(WeaponId left, WeaponId right) => left.Equals(right);
        public static bool operator !=(WeaponId left, WeaponId right) => !left.Equals(right);
    }

    public readonly struct ItemId : IEquatable<ItemId>
    {
        public ItemId(string value)
        {
            Value = value == null ? string.Empty : value.Trim();
        }

        public string Value { get; }
        public bool IsValid => !string.IsNullOrEmpty(Value);

        public bool Equals(ItemId other) => string.Equals(Value, other.Value, StringComparison.Ordinal);
        public override bool Equals(object obj) => obj is ItemId other && Equals(other);
        public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Value ?? string.Empty);
        public override string ToString() => Value;

        public static bool operator ==(ItemId left, ItemId right) => left.Equals(right);
        public static bool operator !=(ItemId left, ItemId right) => !left.Equals(right);
    }

    public enum AmmoType
    {
        None = 0,
        Handgun,
        ShotgunShell,
        SmgRound,
        RifleRound,
        HeavyAmmo
    }

    public enum FireMode
    {
        Semi,
        Auto,
        Burst,
        PelletSpread
    }

    public enum ReloadType
    {
        Magazine,
        PerShell
    }

    public sealed class WeaponDefinition
    {
        public WeaponDefinition(
            WeaponId id,
            ItemId itemId,
            string displayName,
            float fireRate,
            int magazineSize,
            int damage,
            float staggerAmount,
            float range,
            float spread,
            float reloadDuration,
            AmmoType ammoType,
            FireMode fireMode,
            ReloadType? reloadType = null,
            int pelletsPerShot = 1,
            int burstCount = 1)
        {
            if (!id.IsValid)
            {
                throw new ArgumentException("WeaponId cannot be empty.", nameof(id));
            }

            Id = id;
            ItemId = itemId.IsValid ? itemId : new ItemId(id.Value);
            DisplayName = displayName ?? id.Value;
            FireRate = fireRate > 0f ? fireRate : throw new ArgumentOutOfRangeException(nameof(fireRate), "FireRate must be positive.");
            MagazineSize = magazineSize > 0 ? magazineSize : throw new ArgumentOutOfRangeException(nameof(magazineSize), "MagazineSize must be positive.");
            Damage = Math.Max(0, damage);
            StaggerAmount = Math.Max(0f, staggerAmount);
            Range = Math.Max(0f, range);
            Spread = Math.Max(0f, spread);
            ReloadDuration = Math.Max(0f, reloadDuration);
            AmmoType = ammoType;
            FireMode = fireMode;

            if (reloadType.HasValue)
            {
                ReloadType = reloadType.Value;
            }
            else
            {
                ReloadType = (ammoType == AmmoType.ShotgunShell || fireMode == FireMode.PelletSpread)
                    ? ReloadType.PerShell
                    : ReloadType.Magazine;
            }

            PelletsPerShot = fireMode == FireMode.PelletSpread ? Math.Max(1, pelletsPerShot) : 1;
            BurstCount = fireMode == FireMode.Burst ? Math.Max(1, burstCount) : 1;
        }

        public WeaponDefinition(
            WeaponId id,
            float fireRate,
            int magazineSize,
            int damage,
            float staggerAmount,
            float range,
            float spread,
            float reloadDuration,
            AmmoType ammoType,
            FireMode fireMode,
            ReloadType? reloadType = null,
            int pelletsPerShot = 1,
            int burstCount = 1)
            : this(
                id,
                new ItemId(id.Value),
                id.Value,
                fireRate,
                magazineSize,
                damage,
                staggerAmount,
                range,
                spread,
                reloadDuration,
                ammoType,
                fireMode,
                reloadType,
                pelletsPerShot,
                burstCount)
        {
        }

        public WeaponId Id { get; }
        public ItemId ItemId { get; }
        public string DisplayName { get; }
        public float FireRate { get; }
        public int MagazineSize { get; }
        public int Damage { get; }
        public float StaggerAmount { get; }
        public float Range { get; }
        public float Spread { get; }
        public float ReloadDuration { get; }
        public AmmoType AmmoType { get; }
        public FireMode FireMode { get; }
        public ReloadType ReloadType { get; }
        public int PelletsPerShot { get; }
        public int BurstCount { get; }

        public float FireInterval => FireRate > 0f ? (1f / FireRate) : 0f;
    }
}
