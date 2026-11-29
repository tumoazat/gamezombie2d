using System;
using System.Collections.Generic;
using GameZombie.Domain.Combat;
using GameZombie.Domain.Events;
using GameZombie.Domain.Health;
using GameZombie.Domain.Input;
using GameZombie.Domain.Inventory;

namespace GameZombie.Domain.Environment
{
    public readonly struct LootRewardEntry
    {
        public LootRewardEntry(ItemId itemId, int amount)
        {
            ItemId = itemId;
            Amount = amount;
        }

        public ItemId ItemId { get; }
        public int Amount { get; }
    }

    /// <summary>
    /// Pure C# domain logic for loot containers (ADR-0002, ADR-0005, ADR-0011).
    /// Ensures atomic inventory additions with zero partial mutation and emits typed events after commit.
    /// </summary>
    public sealed class LootCrateLogic
    {
        private readonly EntityId _propId;
        private readonly IInventoryService _inventoryService;
        private readonly IItemCatalog _itemCatalog;
        private readonly IEventBus _eventBus;
        private readonly List<LootRewardEntry> _rewards = new List<LootRewardEntry>();

        public LootCrateLogic(
            EntityId propId,
            IInventoryService inventoryService,
            IItemCatalog itemCatalog = null,
            IEventBus eventBus = null)
        {
            if (!propId.IsValid) throw new ArgumentException("Prop EntityId must be valid.", nameof(propId));

            _propId = propId;
            _inventoryService = inventoryService ?? throw new ArgumentNullException(nameof(inventoryService));
            _itemCatalog = itemCatalog;
            _eventBus = eventBus;
        }

        public EntityId PropId => _propId;
        public bool IsCollected { get; private set; }

        public bool TryCollect(EntityId collectorId, Vector2D position, ItemId itemId, int amount)
        {
            return TryCollect(collectorId, position, new[] { new LootRewardEntry(itemId, amount) });
        }

        public bool TryCollect(EntityId collectorId, Vector2D position, IReadOnlyList<LootRewardEntry> rewards)
        {
            if (IsCollected || !collectorId.IsValid || rewards == null || rewards.Count == 0)
            {
                return false;
            }

            _rewards.Clear();
            for (int i = 0; i < rewards.Count; i++)
            {
                LootRewardEntry entry = rewards[i];
                if (!entry.ItemId.IsValid || entry.Amount <= 0)
                {
                    return false;
                }

                _rewards.Add(entry);
            }

            // If there are multiple entries and we have catalog metadata, verify combined capacity first (ADR-0011).
            if (_rewards.Count > 1 && _itemCatalog != null && !CanFitAllAtomically(_rewards))
            {
                return false;
            }

            List<LootRewardEntry> committed = new List<LootRewardEntry>(_rewards.Count);
            for (int i = 0; i < _rewards.Count; i++)
            {
                LootRewardEntry entry = _rewards[i];
                if (!_inventoryService.TryAdd(entry.ItemId, entry.Amount))
                {
                    // Roll back any earlier entries in this multi-reward batch to guarantee zero partial mutation.
                    for (int j = committed.Count - 1; j >= 0; j--)
                    {
                        _inventoryService.TryConsume(committed[j].ItemId, committed[j].Amount);
                    }

                    return false;
                }

                committed.Add(entry);
            }

            IsCollected = true;

            if (_eventBus != null)
            {
                for (int i = 0; i < committed.Count; i++)
                {
                    _eventBus.Publish(new LootCollectedEvent(
                        collectorId,
                        _propId,
                        committed[i].ItemId,
                        committed[i].Amount,
                        position));
                }
            }

            return true;
        }

        private bool CanFitAllAtomically(IReadOnlyList<LootRewardEntry> rewards)
        {
            InventorySnapshot snapshot = _inventoryService.TakeSnapshot();
            InventorySlot[] simulated = new InventorySlot[snapshot.Slots.Length];
            Array.Copy(snapshot.Slots, simulated, simulated.Length);

            for (int r = 0; r < rewards.Count; r++)
            {
                LootRewardEntry entry = rewards[r];
                if (!_itemCatalog.TryGet(entry.ItemId, out ItemDefinition def))
                {
                    return false;
                }

                int remaining = entry.Amount;
                for (int i = 0; i < simulated.Length; i++)
                {
                    if (simulated[i].ItemId == entry.ItemId)
                    {
                        int space = def.MaxStack - simulated[i].Amount;
                        if (space > 0)
                        {
                            int add = Math.Min(remaining, space);
                            simulated[i] = new InventorySlot(entry.ItemId, simulated[i].Amount + add);
                            remaining -= add;
                            if (remaining <= 0) break;
                        }
                    }
                }

                if (remaining > 0)
                {
                    for (int i = 0; i < simulated.Length; i++)
                    {
                        if (simulated[i].IsEmpty)
                        {
                            int add = Math.Min(remaining, def.MaxStack);
                            simulated[i] = new InventorySlot(entry.ItemId, add);
                            remaining -= add;
                            if (remaining <= 0) break;
                        }
                    }
                }

                if (remaining > 0)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
