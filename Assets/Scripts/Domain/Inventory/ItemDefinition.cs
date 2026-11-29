using System;
using GameZombie.Domain.Combat;

namespace GameZombie.Domain.Inventory
{
    public enum ItemCategory
    {
        Ammo,
        Material,
        WeaponPart,
        Consumable,
        KeyItem
    }

    public sealed class ItemDefinition
    {
        public ItemDefinition(
            ItemId id,
            string displayName,
            ItemCategory category,
            int maxStack,
            string description = "")
        {
            if (!id.IsValid) throw new ArgumentException("ItemId must be valid.", nameof(id));
            if (maxStack <= 0) throw new ArgumentOutOfRangeException(nameof(maxStack), "MaxStack must be > 0.");

            Id = id;
            DisplayName = string.IsNullOrWhiteSpace(displayName) ? id.Value : displayName;
            Category = category;
            MaxStack = maxStack;
            Description = description ?? string.Empty;
        }

        public ItemId Id { get; }
        public string DisplayName { get; }
        public ItemCategory Category { get; }
        public int MaxStack { get; }
        public string Description { get; }
    }
}
