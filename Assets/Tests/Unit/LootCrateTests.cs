using System.Collections.Generic;
using NUnit.Framework;
using GameZombie.Domain.Combat;
using GameZombie.Domain.Environment;
using GameZombie.Domain.Events;
using GameZombie.Domain.Health;
using GameZombie.Domain.Input;
using GameZombie.Domain.Inventory;

namespace GameZombie.Tests.Unit
{
    [TestFixture]
    public sealed class LootCrateTests
    {
        private static readonly EntityId PlayerId = new EntityId("entity.player");
        private static readonly ItemId HandgunAmmoId = new ItemId("ammo.handgun");
        private static readonly ItemId MedkitId = new ItemId("medkit.small");
        private static readonly ItemId HeavyPartId = new ItemId("part.barrel_heavy");

        private ItemCatalog _catalog;
        private EventBus _eventBus;

        [SetUp]
        public void SetUp()
        {
            _catalog = new ItemCatalog();
            _catalog.Register(new ItemDefinition(HandgunAmmoId, "Handgun Ammo", ItemCategory.Ammo, maxStack: 120));
            _catalog.Register(new ItemDefinition(MedkitId, "Small Medkit", ItemCategory.Consumable, maxStack: 5));
            _catalog.Register(new ItemDefinition(HeavyPartId, "Heavy Barrel", ItemCategory.WeaponPart, maxStack: 1));
            _eventBus = new EventBus();
        }

        [TearDown]
        public void TearDown()
        {
            _eventBus?.Clear();
        }

        [Test]
        public void TryCollect_AmmoCanister_Adds24HandgunRounds_UpdatesCombatReserveAndPublishesEvent()
        {
            InventoryService inventory = new InventoryService(_catalog, slotCapacity: 12);
            CombatService combat = new CombatService(new HealthService(new StubHealthClock()), new HitResolver(), new DefaultCombatClock(), inventory, _eventBus);
            WeaponDefinition pistol = new WeaponDefinition(
                new WeaponId("weapon.pistol"),
                new ItemId("weapon.pistol"),
                "Handgun",
                fireRate: 3f,
                magazineSize: 12,
                damage: 15,
                staggerAmount: 5f,
                range: 14f,
                spread: 0.04f,
                reloadDuration: 1.0f,
                ammoType: AmmoType.Handgun,
                fireMode: FireMode.Semi,
                reloadType: ReloadType.Magazine);
            combat.InitializeWeapon(PlayerId, pistol, initialMagazineAmmo: 4, initialReserveAmmo: 0);

            EntityId canisterId = new EntityId("loot.Prop_Ammo_Canister.1");
            LootCrateLogic crate = new LootCrateLogic(canisterId, inventory, _catalog, _eventBus);

            List<LootCollectedEvent> collected = new List<LootCollectedEvent>();
            using (_eventBus.Subscribe<LootCollectedEvent>(e => collected.Add(e)))
            {
                bool ok = crate.TryCollect(PlayerId, new Vector2D(3f, 4f), HandgunAmmoId, 24);

                Assert.That(ok, Is.True);
                Assert.That(crate.IsCollected, Is.True);
                Assert.That(inventory.GetTotalAmount(HandgunAmmoId), Is.EqualTo(24));
                Assert.That(combat.GetReserveAmmo(PlayerId, pistol.Id), Is.EqualTo(24));
                Assert.That(collected.Count, Is.EqualTo(1));
                Assert.That(collected[0].Collector, Is.EqualTo(PlayerId));
                Assert.That(collected[0].SourceProp, Is.EqualTo(canisterId));
                Assert.That(collected[0].ItemId, Is.EqualTo(HandgunAmmoId));
                Assert.That(collected[0].Amount, Is.EqualTo(24));
            }
        }

        [Test]
        public void TryCollect_MedkitCrate_PreventsDoubleCollection()
        {
            InventoryService inventory = new InventoryService(_catalog, slotCapacity: 4);
            LootCrateLogic crate = new LootCrateLogic(new EntityId("loot.Prop_Medkit.2"), inventory, _catalog, _eventBus);

            Assert.That(crate.TryCollect(PlayerId, Vector2D.Zero, MedkitId, 1), Is.True);
            Assert.That(crate.TryCollect(PlayerId, Vector2D.Zero, MedkitId, 1), Is.False);
            Assert.That(inventory.GetTotalAmount(MedkitId), Is.EqualTo(1));
        }

        [Test]
        public void TryCollect_WhenInventoryFull_RejectsAtomicallyWithoutConsumingCrate()
        {
            InventoryService inventory = new InventoryService(_catalog, slotCapacity: 1);
            Assert.That(inventory.TryAdd(HeavyPartId, 1), Is.True);

            LootCrateLogic crate = new LootCrateLogic(new EntityId("loot.Prop_Ammo_Canister.3"), inventory, _catalog, _eventBus);
            int eventsPublished = 0;

            using (_eventBus.Subscribe<LootCollectedEvent>(_ => eventsPublished++))
            {
                bool ok = crate.TryCollect(PlayerId, Vector2D.Zero, HandgunAmmoId, 24);

                Assert.That(ok, Is.False);
                Assert.That(crate.IsCollected, Is.False);
                Assert.That(inventory.GetTotalAmount(HandgunAmmoId), Is.Zero);
                Assert.That(eventsPublished, Is.Zero);
            }
        }

        [Test]
        public void TryCollect_MultiRewardSupplyCrate_WhenSecondItemCannotFit_RollsBackWithZeroPartialMutation()
        {
            InventoryService inventory = new InventoryService(_catalog, slotCapacity: 1);
            LootCrateLogic crate = new LootCrateLogic(new EntityId("loot.Prop_Military_SupplyCrate.4"), inventory, _catalog, _eventBus);

            var rewards = new[]
            {
                new LootRewardEntry(HandgunAmmoId, 24),
                new LootRewardEntry(MedkitId, 1)
            };

            int eventsPublished = 0;
            using (_eventBus.Subscribe<LootCollectedEvent>(_ => eventsPublished++))
            {
                bool ok = crate.TryCollect(PlayerId, Vector2D.Zero, rewards);

                Assert.That(ok, Is.False);
                Assert.That(crate.IsCollected, Is.False);
                Assert.That(inventory.GetTotalAmount(HandgunAmmoId), Is.Zero);
                Assert.That(inventory.GetTotalAmount(MedkitId), Is.Zero);
                Assert.That(inventory.ReadSlot(0).IsEmpty, Is.True);
                Assert.That(eventsPublished, Is.Zero);
            }
        }

        private sealed class StubHealthClock : IHealthClock
        {
            public float Now => 0f;
        }
    }
}
