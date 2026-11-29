using System;
using System.Collections.Generic;
using GameZombie.Domain.Combat;
using GameZombie.Domain.Health;

namespace GameZombie.Domain.Inventory
{
    public interface IItemCatalog
    {
        bool TryGet(ItemId id, out ItemDefinition definition);
    }

    public sealed class ItemCatalog : IItemCatalog
    {
        private readonly Dictionary<ItemId, ItemDefinition> _definitions = new Dictionary<ItemId, ItemDefinition>();

        public void Register(ItemDefinition definition)
        {
            if (definition == null) throw new ArgumentNullException(nameof(definition));
            _definitions[definition.Id] = definition;
        }

        public bool TryGet(ItemId id, out ItemDefinition definition)
        {
            return _definitions.TryGetValue(id, out definition);
        }
    }

    public interface IInventoryService : IReserveAmmoProvider
    {
        int SlotCapacity { get; }
        bool TryAdd(ItemId itemId, int amount);
        bool TryConsume(ItemId itemId, int amount);
        int GetTotalAmount(ItemId itemId);
        InventorySlot ReadSlot(int index);
        InventorySnapshot TakeSnapshot();
        bool SetActiveWeapon(WeaponId weaponId);
        bool SetSecondaryWeapon(WeaponId weaponId);
        WeaponId ActiveWeapon { get; }
        WeaponId SecondaryWeapon { get; }
        void SwapWeapons();
    }

    /// <summary>
    /// Inventory management service strictly following ADR-0011:
    /// - 12 slots max
    /// - Atomic transactions (TryAdd and TryConsume succeed fully or make zero side effects)
    /// - Equipped weapon slots management
    /// - Implements IReserveAmmoProvider to supply ammo consumption to CombatService
    /// </summary>
    public sealed class InventoryService : IInventoryService
    {
        public const int DefaultSlotCapacity = 12;

        private readonly IItemCatalog _catalog;
        private readonly InventorySlot[] _slots;
        private WeaponId _activeWeapon;
        private WeaponId _secondaryWeapon;

        public InventoryService(IItemCatalog catalog, int slotCapacity = DefaultSlotCapacity)
        {
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            if (slotCapacity <= 0) throw new ArgumentOutOfRangeException(nameof(slotCapacity), "SlotCapacity must be > 0.");
            SlotCapacity = slotCapacity;
            _slots = new InventorySlot[SlotCapacity];
        }

        public int SlotCapacity { get; }
        public WeaponId ActiveWeapon => _activeWeapon;
        public WeaponId SecondaryWeapon => _secondaryWeapon;

        public event Action OnInventoryChanged;

        public InventorySlot ReadSlot(int index)
        {
            if (index < 0 || index >= _slots.Length) return InventorySlot.Empty;
            return _slots[index];
        }

        public int GetTotalAmount(ItemId itemId)
        {
            if (!itemId.IsValid) return 0;
            int total = 0;
            for (int i = 0; i < _slots.Length; i++)
            {
                if (_slots[i].ItemId == itemId)
                {
                    total += _slots[i].Amount;
                }
            }
            return total;
        }

        public bool TryAdd(ItemId itemId, int amount)
        {
            if (!itemId.IsValid || amount <= 0) return false;
            if (!_catalog.TryGet(itemId, out ItemDefinition def)) return false;

            // 1. Calculate can fit atomically
            int remaining = amount;
            for (int i = 0; i < _slots.Length; i++)
            {
                if (_slots[i].ItemId == itemId)
                {
                    int space = def.MaxStack - _slots[i].Amount;
                    if (space > 0)
                    {
                        remaining -= Math.Min(remaining, space);
                        if (remaining <= 0) break;
                    }
                }
            }

            if (remaining > 0)
            {
                for (int i = 0; i < _slots.Length; i++)
                {
                    if (_slots[i].IsEmpty)
                    {
                        remaining -= Math.Min(remaining, def.MaxStack);
                        if (remaining <= 0) break;
                    }
                }
            }

            // Cannot fit entirely -> atomic fail with 0 mutation
            if (remaining > 0) return false;

            // 2. Commit transaction
            int toDistribute = amount;
            for (int i = 0; i < _slots.Length; i++)
            {
                if (_slots[i].ItemId == itemId)
                {
                    int space = def.MaxStack - _slots[i].Amount;
                    if (space > 0)
                    {
                        int add = Math.Min(toDistribute, space);
                        _slots[i] = new InventorySlot(itemId, _slots[i].Amount + add);
                        toDistribute -= add;
                        if (toDistribute <= 0) break;
                    }
                }
            }

            if (toDistribute > 0)
            {
                for (int i = 0; i < _slots.Length; i++)
                {
                    if (_slots[i].IsEmpty)
                    {
                        int add = Math.Min(toDistribute, def.MaxStack);
                        _slots[i] = new InventorySlot(itemId, add);
                        toDistribute -= add;
                        if (toDistribute <= 0) break;
                    }
                }
            }

            OnInventoryChanged?.Invoke();
            return true;
        }

        public bool TryConsume(ItemId itemId, int amount)
        {
            if (!itemId.IsValid || amount <= 0) return false;
            int available = GetTotalAmount(itemId);
            if (available < amount) return false; // Atomic rejection

            int toDeduct = amount;
            for (int i = _slots.Length - 1; i >= 0; i--)
            {
                if (_slots[i].ItemId == itemId)
                {
                    if (_slots[i].Amount <= toDeduct)
                    {
                        toDeduct -= _slots[i].Amount;
                        _slots[i] = InventorySlot.Empty;
                    }
                    else
                    {
                        _slots[i] = new InventorySlot(itemId, _slots[i].Amount - toDeduct);
                        toDeduct = 0;
                    }

                    if (toDeduct <= 0) break;
                }
            }

            OnInventoryChanged?.Invoke();
            return true;
        }

        // --- IReserveAmmoProvider implementation for CombatService ---
        public int GetReserveAmmo(EntityId entity, AmmoType ammoType)
        {
            ItemId itemId = MapAmmoTypeToItemId(ammoType);
            return GetTotalAmount(itemId);
        }

        public int ConsumeAmmo(EntityId entity, AmmoType ammoType, int requestedAmount)
        {
            if (requestedAmount <= 0) return 0;
            ItemId itemId = MapAmmoTypeToItemId(ammoType);
            int available = GetTotalAmount(itemId);
            int toConsume = Math.Min(available, requestedAmount);
            if (toConsume > 0 && TryConsume(itemId, toConsume))
            {
                return toConsume;
            }
            return 0;
        }

        public static ItemId MapAmmoTypeToItemId(AmmoType ammoType)
        {
            switch (ammoType)
            {
                case AmmoType.Handgun: return new ItemId("ammo.handgun");
                case AmmoType.ShotgunShell: return new ItemId("ammo.shotgun");
                case AmmoType.SmgRound: return new ItemId("ammo.smg");
                case AmmoType.RifleRound: return new ItemId("ammo.rifle");
                case AmmoType.HeavyAmmo: return new ItemId("ammo.heavy");
                default: return default(ItemId);
            }
        }

        public bool SetActiveWeapon(WeaponId weaponId)
        {
            _activeWeapon = weaponId;
            OnInventoryChanged?.Invoke();
            return true;
        }

        public bool SetSecondaryWeapon(WeaponId weaponId)
        {
            _secondaryWeapon = weaponId;
            OnInventoryChanged?.Invoke();
            return true;
        }

        public void SwapWeapons()
        {
            WeaponId temp = _activeWeapon;
            _activeWeapon = _secondaryWeapon;
            _secondaryWeapon = temp;
            OnInventoryChanged?.Invoke();
        }

        public InventorySnapshot TakeSnapshot()
        {
            InventorySlot[] copy = new InventorySlot[_slots.Length];
            Array.Copy(_slots, copy, _slots.Length);
            return new InventorySnapshot(copy, _activeWeapon, _secondaryWeapon);
        }
    }
}
