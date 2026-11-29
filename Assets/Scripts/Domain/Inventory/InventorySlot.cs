using System;
using GameZombie.Domain.Combat;

namespace GameZombie.Domain.Inventory
{
    public readonly struct InventorySlot : IEquatable<InventorySlot>
    {
        public static readonly InventorySlot Empty = new InventorySlot(default(ItemId), 0);

        public InventorySlot(ItemId itemId, int amount)
        {
            if (amount <= 0 || !itemId.IsValid)
            {
                ItemId = default(ItemId);
                Amount = 0;
            }
            else
            {
                ItemId = itemId;
                Amount = amount;
            }
        }

        public ItemId ItemId { get; }
        public int Amount { get; }
        public bool IsEmpty => Amount <= 0 || !ItemId.IsValid;

        public bool Equals(InventorySlot other) => ItemId == other.ItemId && Amount == other.Amount;
        public override bool Equals(object obj) => obj is InventorySlot other && Equals(other);
        public override int GetHashCode() => (ItemId.GetHashCode() * 397) ^ Amount;
        public static bool operator ==(InventorySlot left, InventorySlot right) => left.Equals(right);
        public static bool operator !=(InventorySlot left, InventorySlot right) => !left.Equals(right);
    }

    public readonly struct InventorySnapshot
    {
        public InventorySnapshot(InventorySlot[] slots, WeaponId activeWeapon, WeaponId secondaryWeapon)
        {
            Slots = slots ?? Array.Empty<InventorySlot>();
            ActiveWeapon = activeWeapon;
            SecondaryWeapon = secondaryWeapon;
        }

        public InventorySlot[] Slots { get; }
        public WeaponId ActiveWeapon { get; }
        public WeaponId SecondaryWeapon { get; }
    }
}
