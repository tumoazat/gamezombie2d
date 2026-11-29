using NUnit.Framework;
using GameZombie.Domain.Combat;
using GameZombie.Domain.Inventory;

namespace GameZombie.Tests.Unit
{
    [TestFixture]
    public sealed class InventoryServiceTests
    {
        private static readonly ItemId HandgunAmmo = new ItemId("ammo.handgun");
        private static readonly ItemId ScrapMetal = new ItemId("mat.scrap_metal");
        private static readonly ItemId HeavyBarrel = new ItemId("part.barrel_heavy");

        private ItemCatalog _catalog;
        private InventoryService _inventory;

        [SetUp]
        public void SetUp()
        {
            _catalog = new ItemCatalog();
            _catalog.Register(new ItemDefinition(HandgunAmmo, "Handgun Ammo", ItemCategory.Ammo, maxStack: 60));
            _catalog.Register(new ItemDefinition(ScrapMetal, "Scrap Metal", ItemCategory.Material, maxStack: 99));
            _catalog.Register(new ItemDefinition(HeavyBarrel, "Heavy Barrel", ItemCategory.WeaponPart, maxStack: 1));

            _inventory = new InventoryService(_catalog, slotCapacity: 3); // Small capacity for rigorous edge-case testing
        }

        [Test]
        public void TryAdd_StacksUpToMaxStack_AndFillsConsecutiveSlots()
        {
            Assert.That(_inventory.TryAdd(HandgunAmmo, 90), Is.True);
            Assert.That(_inventory.ReadSlot(0).Amount, Is.EqualTo(60));
            Assert.That(_inventory.ReadSlot(1).Amount, Is.EqualTo(30));
            Assert.That(_inventory.GetTotalAmount(HandgunAmmo), Is.EqualTo(90));
        }

        [Test]
        public void TryAdd_AtomicRejection_WhenCapacityExceeded()
        {
            // Capacity is 3 slots. Max ammo per slot is 60 -> total possible = 180.
            // Attempt to add 200 -> must fail completely with ZERO side effects.
            bool added = _inventory.TryAdd(HandgunAmmo, 200);

            Assert.That(added, Is.False);
            Assert.That(_inventory.GetTotalAmount(HandgunAmmo), Is.Zero);
            Assert.That(_inventory.ReadSlot(0).IsEmpty, Is.True);
        }

        [Test]
        public void TryConsume_AtomicTransaction_SucceedsOrDoesZeroMutation()
        {
            _inventory.TryAdd(ScrapMetal, 20);

            // Consume 5 -> succeeds
            Assert.That(_inventory.TryConsume(ScrapMetal, 5), Is.True);
            Assert.That(_inventory.GetTotalAmount(ScrapMetal), Is.EqualTo(15));

            // Attempt to consume 25 -> fails completely, retains 15
            Assert.That(_inventory.TryConsume(ScrapMetal, 25), Is.False);
            Assert.That(_inventory.GetTotalAmount(ScrapMetal), Is.EqualTo(15));
        }

        [Test]
        public void WeaponSlots_SwapAndActiveAssignment()
        {
            WeaponId pistol = new WeaponId("weapon.pistol");
            WeaponId shotgun = new WeaponId("weapon.shotgun");

            _inventory.SetActiveWeapon(pistol);
            _inventory.SetSecondaryWeapon(shotgun);

            Assert.That(_inventory.ActiveWeapon, Is.EqualTo(pistol));
            Assert.That(_inventory.SecondaryWeapon, Is.EqualTo(shotgun));

            _inventory.SwapWeapons();

            Assert.That(_inventory.ActiveWeapon, Is.EqualTo(shotgun));
            Assert.That(_inventory.SecondaryWeapon, Is.EqualTo(pistol));
        }
    }
}
