using System.Collections.Generic;
using NUnit.Framework;
using GameZombie.Domain.Combat;
using GameZombie.Domain.Events;
using GameZombie.Domain.Health;
using GameZombie.Domain.Inventory;

namespace GameZombie.Tests.Unit
{
    public sealed class WeaponArsenalTests
    {
        private static readonly EntityId Player = new EntityId("player");

        private ManualCombatClock _clock;
        private HealthService _healthService;
        private HitResolver _hitResolver;
        private EventBus _eventBus;

        [SetUp]
        public void SetUp()
        {
            _clock = new ManualCombatClock();
            ManualHealthClock healthClock = new ManualHealthClock();
            _healthService = new HealthService(healthClock);
            _hitResolver = new HitResolver();
            _eventBus = new EventBus();
        }

        [Test]
        public void DefaultLoadout_CreatesThreeCanonicalWeapons_WithExpectedStats()
        {
            WeaponLoadout loadout = new WeaponLoadout();

            Assert.That(loadout.Slots.Count, Is.EqualTo(3));
            Assert.That(loadout.ActiveQuickSlot, Is.EqualTo(1));
            Assert.That(loadout.ActiveWeapon.Id, Is.EqualTo(WeaponArsenal.ServicePistolId));

            // Slot 1: Service Pistol
            WeaponDefinition pistol = loadout.GetWeaponInSlot(1);
            Assert.That(pistol, Is.Not.Null);
            Assert.That(pistol.Id, Is.EqualTo(WeaponArsenal.ServicePistolId));
            Assert.That(pistol.DisplayName, Is.EqualTo("Service Pistol"));
            Assert.That(pistol.FireMode, Is.EqualTo(FireMode.Semi));
            Assert.That(pistol.ReloadType, Is.EqualTo(ReloadType.Magazine));
            Assert.That(pistol.AmmoType, Is.EqualTo(AmmoType.Handgun));
            Assert.That(pistol.MagazineSize, Is.EqualTo(12));
            Assert.That(pistol.Damage, Is.EqualTo(25));
            Assert.That(pistol.PelletsPerShot, Is.EqualTo(1));

            // Slot 2: Tactical Shotgun
            WeaponDefinition shotgun = loadout.GetWeaponInSlot(2);
            Assert.That(shotgun, Is.Not.Null);
            Assert.That(shotgun.Id, Is.EqualTo(WeaponArsenal.TacticalShotgunId));
            Assert.That(shotgun.DisplayName, Is.EqualTo("Tactical Shotgun"));
            Assert.That(shotgun.FireMode, Is.EqualTo(FireMode.PelletSpread));
            Assert.That(shotgun.ReloadType, Is.EqualTo(ReloadType.PerShell));
            Assert.That(shotgun.AmmoType, Is.EqualTo(AmmoType.ShotgunShell));
            Assert.That(shotgun.MagazineSize, Is.EqualTo(6));
            Assert.That(shotgun.Damage, Is.EqualTo(18));
            Assert.That(shotgun.PelletsPerShot, Is.EqualTo(5));
            Assert.That(shotgun.Spread, Is.EqualTo(14f).Within(0.001f));

            // Slot 3: Compact SMG
            WeaponDefinition smg = loadout.GetWeaponInSlot(3);
            Assert.That(smg, Is.Not.Null);
            Assert.That(smg.Id, Is.EqualTo(WeaponArsenal.CompactSmgId));
            Assert.That(smg.DisplayName, Is.EqualTo("Compact SMG"));
            Assert.That(smg.FireMode, Is.EqualTo(FireMode.Auto));
            Assert.That(smg.ReloadType, Is.EqualTo(ReloadType.Magazine));
            Assert.That(smg.AmmoType, Is.EqualTo(AmmoType.SmgRound));
            Assert.That(smg.MagazineSize, Is.EqualTo(30));
            Assert.That(smg.Damage, Is.EqualTo(14));
            Assert.That(smg.PelletsPerShot, Is.EqualTo(1));
        }

        [Test]
        public void TrySwitchSlot_SwitchesBetweenValidSlots_AndRejectsInvalidOrRedundantSlots()
        {
            WeaponLoadout loadout = new WeaponLoadout();

            // Redundant switch to already-active slot 1
            Assert.That(loadout.TrySwitchSlot(1), Is.False);
            Assert.That(loadout.ActiveQuickSlot, Is.EqualTo(1));
            Assert.That(loadout.ActiveWeapon.Id, Is.EqualTo(WeaponArsenal.ServicePistolId));

            // Invalid out-of-range slots
            Assert.That(loadout.TrySwitchSlot(0), Is.False);
            Assert.That(loadout.TrySwitchSlot(4), Is.False);
            Assert.That(loadout.TrySwitchSlot(-1), Is.False);
            Assert.That(loadout.GetWeaponInSlot(0), Is.Null);
            Assert.That(loadout.GetWeaponInSlot(4), Is.Null);

            // Switch to Slot 2 (Tactical Shotgun)
            Assert.That(loadout.TrySwitchSlot(2), Is.True);
            Assert.That(loadout.ActiveQuickSlot, Is.EqualTo(2));
            Assert.That(loadout.ActiveWeapon.Id, Is.EqualTo(WeaponArsenal.TacticalShotgunId));
            Assert.That(loadout.TrySwitchSlot(2), Is.False);

            // Switch to Slot 3 (Compact SMG)
            Assert.That(loadout.TrySwitchSlot(3), Is.True);
            Assert.That(loadout.ActiveQuickSlot, Is.EqualTo(3));
            Assert.That(loadout.ActiveWeapon.Id, Is.EqualTo(WeaponArsenal.CompactSmgId));
            Assert.That(loadout.TrySwitchSlot(3), Is.False);

            // Switch back to Slot 1 (Service Pistol)
            Assert.That(loadout.TrySwitchSlot(1), Is.True);
            Assert.That(loadout.ActiveQuickSlot, Is.EqualTo(1));
            Assert.That(loadout.ActiveWeapon.Id, Is.EqualTo(WeaponArsenal.ServicePistolId));
        }

        [Test]
        public void TrySwitchSlot_WhileReloading_CancelsActiveReloadInCombatService()
        {
            WeaponLoadout loadout = new WeaponLoadout();
            CombatService combatService = new CombatService(_healthService, _hitResolver, _clock, null, _eventBus);

            WeaponDefinition pistol = loadout.GetWeaponInSlot(1);
            WeaponDefinition shotgun = loadout.GetWeaponInSlot(2);

            combatService.InitializeWeapon(Player, pistol, initialMagazineAmmo: 4, initialReserveAmmo: 24);
            combatService.InitializeWeapon(Player, shotgun, initialMagazineAmmo: 6, initialReserveAmmo: 12);

            _clock.Now = 0f;
            ReloadResult reloadResult = combatService.TryReload(new ReloadCommand(Player, pistol));
            Assert.That(reloadResult.Success, Is.True);
            Assert.That(combatService.IsReloading(Player, pistol.Id), Is.True);

            // Switching from slot 1 to slot 2 mid-reload cancels pistol's reload state
            bool switched = loadout.TrySwitchSlot(2, Player, combatService, _eventBus);
            Assert.That(switched, Is.True);
            Assert.That(combatService.IsReloading(Player, pistol.Id), Is.False);
            Assert.That(loadout.ActiveWeapon.Id, Is.EqualTo(WeaponArsenal.TacticalShotgunId));
        }

        [Test]
        public void TrySwitchSlot_PublishesWeaponSwitchedEvent_OnEventBusAndDirectAction()
        {
            WeaponLoadout loadout = new WeaponLoadout();
            List<WeaponSwitchedEvent> busEvents = new List<WeaponSwitchedEvent>();
            List<WeaponSwitchedEvent> directEvents = new List<WeaponSwitchedEvent>();

            loadout.WeaponSwitched += evt => directEvents.Add(evt);

            using (_eventBus.Subscribe<WeaponSwitchedEvent>(evt => busEvents.Add(evt)))
            {
                bool switchedToShotgun = loadout.TrySwitchSlot(2, Player, null, _eventBus);
                Assert.That(switchedToShotgun, Is.True);

                Assert.That(busEvents.Count, Is.EqualTo(1));
                Assert.That(directEvents.Count, Is.EqualTo(1));

                WeaponSwitchedEvent evt1 = busEvents[0];
                Assert.That(evt1.Entity, Is.EqualTo(Player));
                Assert.That(evt1.QuickSlotIndex, Is.EqualTo(2));
                Assert.That(evt1.PreviousWeaponId, Is.EqualTo(WeaponArsenal.ServicePistolId));
                Assert.That(evt1.NewWeaponId, Is.EqualTo(WeaponArsenal.TacticalShotgunId));
                Assert.That(evt1.AmmoType, Is.EqualTo(AmmoType.ShotgunShell));
                Assert.That(evt1.FireMode, Is.EqualTo(FireMode.PelletSpread));

                bool switchedToSmg = loadout.TrySwitchSlot(3, Player, null, _eventBus);
                Assert.That(switchedToSmg, Is.True);
                Assert.That(busEvents.Count, Is.EqualTo(2));

                WeaponSwitchedEvent evt2 = busEvents[1];
                Assert.That(evt2.QuickSlotIndex, Is.EqualTo(3));
                Assert.That(evt2.PreviousWeaponId, Is.EqualTo(WeaponArsenal.TacticalShotgunId));
                Assert.That(evt2.NewWeaponId, Is.EqualTo(WeaponArsenal.CompactSmgId));
                Assert.That(evt2.AmmoType, Is.EqualTo(AmmoType.SmgRound));
                Assert.That(evt2.FireMode, Is.EqualTo(FireMode.Auto));
            }
        }

        [Test]
        public void CalculateShotSpreadOffsetsDegrees_ProducesPelletFanAndDeterministicAutoSpread()
        {
            WeaponDefinition shotgun = WeaponArsenal.CreateTacticalShotgun();
            float[] pelletAngles = WeaponArsenal.CalculateShotSpreadOffsetsDegrees(shotgun);

            Assert.That(pelletAngles.Length, Is.EqualTo(5));
            Assert.That(pelletAngles[0], Is.EqualTo(-7f).Within(0.001f));
            Assert.That(pelletAngles[1], Is.EqualTo(-3.5f).Within(0.001f));
            Assert.That(pelletAngles[2], Is.EqualTo(0f).Within(0.001f));
            Assert.That(pelletAngles[3], Is.EqualTo(3.5f).Within(0.001f));
            Assert.That(pelletAngles[4], Is.EqualTo(7f).Within(0.001f));

            // Compact SMG: spread = 4.5f, cyclic multipliers {-0.5f, 0f, 0.5f, -0.25f, 0.25f}
            WeaponDefinition smg = WeaponArsenal.CreateCompactSmg();
            float[] expectedSmgAngles = { -2.25f, 0f, 2.25f, -1.125f, 1.125f };

            for (int shotIndex = 0; shotIndex < 10; shotIndex++)
            {
                float[] smgOffsets = WeaponArsenal.CalculateShotSpreadOffsetsDegrees(smg, shotIndex);
                Assert.That(smgOffsets.Length, Is.EqualTo(1));
                Assert.That(smgOffsets[0], Is.EqualTo(expectedSmgAngles[shotIndex % 5]).Within(0.001f));
            }

            // Service Pistol (FireMode.Semi) returns [0f]
            WeaponDefinition pistol = WeaponArsenal.CreateServicePistol();
            float[] pistolOffsets = WeaponArsenal.CalculateShotSpreadOffsetsDegrees(pistol, 3);
            Assert.That(pistolOffsets.Length, Is.EqualTo(1));
            Assert.That(pistolOffsets[0], Is.EqualTo(0f).Within(0.001f));
        }

        [Test]
        public void AllThreeWeapons_MaintainIndependentMagazineAndReserveAmmo_WithInventoryService()
        {
            ItemCatalog catalog = new ItemCatalog();
            catalog.Register(new ItemDefinition(new ItemId("ammo.handgun"), "Handgun Ammo", ItemCategory.Ammo, 100));
            catalog.Register(new ItemDefinition(new ItemId("ammo.shotgun"), "Shotgun Shells", ItemCategory.Ammo, 50));
            catalog.Register(new ItemDefinition(new ItemId("ammo.smg"), "SMG Rounds", ItemCategory.Ammo, 200));

            InventoryService inventory = new InventoryService(catalog);
            Assert.That(inventory.TryAdd(new ItemId("ammo.handgun"), 24), Is.True);
            Assert.That(inventory.TryAdd(new ItemId("ammo.shotgun"), 12), Is.True);
            Assert.That(inventory.TryAdd(new ItemId("ammo.smg"), 60), Is.True);

            CombatService combat = new CombatService(_healthService, _hitResolver, _clock, inventory, _eventBus);
            WeaponLoadout loadout = new WeaponLoadout();

            WeaponDefinition pistol = loadout.GetWeaponInSlot(1);
            WeaponDefinition shotgun = loadout.GetWeaponInSlot(2);
            WeaponDefinition smg = loadout.GetWeaponInSlot(3);

            combat.InitializeWeapon(Player, pistol, pistol.MagazineSize, inventory.GetReserveAmmo(Player, pistol.AmmoType));
            combat.InitializeWeapon(Player, shotgun, shotgun.MagazineSize, inventory.GetReserveAmmo(Player, shotgun.AmmoType));
            combat.InitializeWeapon(Player, smg, smg.MagazineSize, inventory.GetReserveAmmo(Player, smg.AmmoType));

            // 1. Fire Service Pistol twice (12 -> 10), then reload (+2 from handgun reserve: 24 -> 22)
            _clock.Now = 0f;
            Assert.That(combat.TryFire(new FireCommand(Player, loadout.ActiveWeapon)).Success, Is.True);
            _clock.Now = 1f;
            Assert.That(combat.TryFire(new FireCommand(Player, loadout.ActiveWeapon)).Success, Is.True);
            Assert.That(combat.GetMagazineAmmo(Player, pistol.Id), Is.EqualTo(10));

            ReloadResult pistolReload = combat.TryReload(new ReloadCommand(Player, loadout.ActiveWeapon));
            Assert.That(pistolReload.Success, Is.True);
            Assert.That(pistolReload.AmmoAdded, Is.EqualTo(2));
            Assert.That(combat.GetMagazineAmmo(Player, pistol.Id), Is.EqualTo(12));
            Assert.That(combat.GetReserveAmmo(Player, pistol.Id), Is.EqualTo(22));

            // Shotgun and SMG remain untouched
            Assert.That(combat.GetMagazineAmmo(Player, shotgun.Id), Is.EqualTo(6));
            Assert.That(combat.GetReserveAmmo(Player, shotgun.Id), Is.EqualTo(12));
            Assert.That(combat.GetMagazineAmmo(Player, smg.Id), Is.EqualTo(30));
            Assert.That(combat.GetReserveAmmo(Player, smg.Id), Is.EqualTo(60));

            // 2. Switch to Tactical Shotgun (Slot 2), fire 2 shells (6 -> 4), reload 1 shell (PerShell: 4 -> 5, reserve 12 -> 11)
            Assert.That(loadout.TrySwitchSlot(2, Player, combat, _eventBus), Is.True);
            _clock.Now = 5f;
            Assert.That(combat.TryFire(new FireCommand(Player, loadout.ActiveWeapon)).Success, Is.True);
            _clock.Now = 6f;
            Assert.That(combat.TryFire(new FireCommand(Player, loadout.ActiveWeapon)).Success, Is.True);
            Assert.That(combat.GetMagazineAmmo(Player, shotgun.Id), Is.EqualTo(4));

            ReloadResult shotgunReload = combat.TryReload(new ReloadCommand(Player, loadout.ActiveWeapon));
            Assert.That(shotgunReload.Success, Is.True);
            Assert.That(shotgunReload.AmmoAdded, Is.EqualTo(1));
            Assert.That(combat.GetMagazineAmmo(Player, shotgun.Id), Is.EqualTo(5));
            Assert.That(combat.GetReserveAmmo(Player, shotgun.Id), Is.EqualTo(11));

            // 3. Switch to Compact SMG (Slot 3), fire 3 rounds (30 -> 27), reload magazine (+3 from smg reserve: 60 -> 57)
            Assert.That(loadout.TrySwitchSlot(3, Player, combat, _eventBus), Is.True);
            _clock.Now = 10f;
            Assert.That(combat.TryFire(new FireCommand(Player, loadout.ActiveWeapon)).Success, Is.True);
            _clock.Now = 10.2f;
            Assert.That(combat.TryFire(new FireCommand(Player, loadout.ActiveWeapon)).Success, Is.True);
            _clock.Now = 10.4f;
            Assert.That(combat.TryFire(new FireCommand(Player, loadout.ActiveWeapon)).Success, Is.True);
            Assert.That(combat.GetMagazineAmmo(Player, smg.Id), Is.EqualTo(27));

            ReloadResult smgReload = combat.TryReload(new ReloadCommand(Player, loadout.ActiveWeapon));
            Assert.That(smgReload.Success, Is.True);
            Assert.That(smgReload.AmmoAdded, Is.EqualTo(3));
            Assert.That(combat.GetMagazineAmmo(Player, smg.Id), Is.EqualTo(30));
            Assert.That(combat.GetReserveAmmo(Player, smg.Id), Is.EqualTo(57));

            // Verify final independent states across all 3 weapons
            Assert.That(combat.GetMagazineAmmo(Player, pistol.Id), Is.EqualTo(12));
            Assert.That(combat.GetReserveAmmo(Player, pistol.Id), Is.EqualTo(22));
            Assert.That(combat.GetMagazineAmmo(Player, shotgun.Id), Is.EqualTo(5));
            Assert.That(combat.GetReserveAmmo(Player, shotgun.Id), Is.EqualTo(11));
            Assert.That(combat.GetMagazineAmmo(Player, smg.Id), Is.EqualTo(30));
            Assert.That(combat.GetReserveAmmo(Player, smg.Id), Is.EqualTo(57));
        }

        private sealed class ManualCombatClock : ICombatClock
        {
            public float Now { get; set; }
        }

        private sealed class ManualHealthClock : IHealthClock
        {
            public float Now { get; set; }
        }
    }
}
