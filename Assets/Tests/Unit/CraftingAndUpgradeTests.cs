using System;
using NUnit.Framework;
using GameZombie.Domain.Combat;
using GameZombie.Domain.Events;
using GameZombie.Domain.Health;
using GameZombie.Domain.Input;
using GameZombie.Domain.Inventory;

namespace GameZombie.Tests.Unit
{
    [TestFixture]
    public sealed class CraftingAndUpgradeTests
    {
        private static readonly EntityId PlayerId = new EntityId("player.survivor");

        private EventBus _eventBus;
        private ManualHealthClock _clock;
        private HealthService _healthService;
        private ItemCatalog _catalog;
        private InventoryService _inventory;
        private CombatService _combatService;
        private CraftingAndUpgradeService _craftingService;

        [SetUp]
        public void SetUp()
        {
            _eventBus = new EventBus();
            _clock = new ManualHealthClock();
            _healthService = new HealthService(_clock);
            _healthService.Register(PlayerId, 100);

            _catalog = new ItemCatalog();
            CraftingAndUpgradeService.EnsurePhase4CatalogItems(_catalog);

            _inventory = new InventoryService(_catalog, InventoryService.DefaultSlotCapacity);
            _combatService = new CombatService(_healthService, new HitResolver(), null, _inventory, _eventBus);
            _craftingService = new CraftingAndUpgradeService(_eventBus);
        }

        [Test]
        public void TryCraft_CraftsMedkitAndAllThreeAmmoTypes_ConsumingScrapMetalAtomically()
        {
            // Seed 10 scrap metal (2 + 2 + 3 + 3 = 10 total needed for all 4 recipes)
            Assert.That(_inventory.TryAdd(CraftingAndUpgradeService.ScrapMetalId, 10), Is.True);

            // 1. Small Medkit (2 Scrap -> 1 Medkit)
            CraftResult medkitResult = _craftingService.TryCraft(CraftingAndUpgradeService.RecipeMedkitSmall, _inventory);
            Assert.That(medkitResult.Success, Is.True);
            Assert.That(medkitResult.OutputItemId, Is.EqualTo(CraftingAndUpgradeService.SmallMedkitId));
            Assert.That(medkitResult.OutputAmount, Is.EqualTo(1));
            Assert.That(medkitResult.ScrapConsumed, Is.EqualTo(2));
            Assert.That(medkitResult.RemainingScrap, Is.EqualTo(8));
            Assert.That(_inventory.GetTotalAmount(CraftingAndUpgradeService.SmallMedkitId), Is.EqualTo(1));

            // 2. Handgun Ammo (2 Scrap -> 15 Handgun Ammo)
            CraftResult handgunResult = _craftingService.TryCraft(CraftingAndUpgradeService.RecipeHandgunAmmo, _inventory);
            Assert.That(handgunResult.Success, Is.True);
            Assert.That(handgunResult.OutputItemId, Is.EqualTo(CraftingAndUpgradeService.HandgunAmmoId));
            Assert.That(handgunResult.OutputAmount, Is.EqualTo(15));
            Assert.That(handgunResult.ScrapConsumed, Is.EqualTo(2));
            Assert.That(handgunResult.RemainingScrap, Is.EqualTo(6));
            Assert.That(_inventory.GetTotalAmount(CraftingAndUpgradeService.HandgunAmmoId), Is.EqualTo(15));

            // 3. Shotgun Shells (3 Scrap -> 6 Shotgun Ammo)
            CraftResult shotgunResult = _craftingService.TryCraft(CraftingAndUpgradeService.RecipeShotgunAmmo, _inventory);
            Assert.That(shotgunResult.Success, Is.True);
            Assert.That(shotgunResult.OutputItemId, Is.EqualTo(CraftingAndUpgradeService.ShotgunAmmoId));
            Assert.That(shotgunResult.OutputAmount, Is.EqualTo(6));
            Assert.That(shotgunResult.ScrapConsumed, Is.EqualTo(3));
            Assert.That(shotgunResult.RemainingScrap, Is.EqualTo(3));
            Assert.That(_inventory.GetTotalAmount(CraftingAndUpgradeService.ShotgunAmmoId), Is.EqualTo(6));

            // 4. SMG Rounds (3 Scrap -> 25 SMG Ammo)
            CraftResult smgResult = _craftingService.TryCraft(CraftingAndUpgradeService.RecipeSmgAmmo, _inventory);
            Assert.That(smgResult.Success, Is.True);
            Assert.That(smgResult.OutputItemId, Is.EqualTo(CraftingAndUpgradeService.SmgAmmoId));
            Assert.That(smgResult.OutputAmount, Is.EqualTo(25));
            Assert.That(smgResult.ScrapConsumed, Is.EqualTo(3));
            Assert.That(smgResult.RemainingScrap, Is.EqualTo(0));
            Assert.That(_inventory.GetTotalAmount(CraftingAndUpgradeService.SmgAmmoId), Is.EqualTo(25));
            Assert.That(_inventory.GetTotalAmount(CraftingAndUpgradeService.ScrapMetalId), Is.EqualTo(0));
        }

        [Test]
        public void TryCraft_WhenInsufficientScrapOrInventoryFull_RejectsWithZeroMaterialLoss()
        {
            // Case A: Insufficient scrap (have 1, need 2)
            _inventory.TryAdd(CraftingAndUpgradeService.ScrapMetalId, 1);

            CraftResult insufficient = _craftingService.TryCraft(CraftingAndUpgradeService.RecipeMedkitSmall, _inventory);
            Assert.That(insufficient.Success, Is.False);
            Assert.That(insufficient.RejectionReason, Is.EqualTo(CraftRejectionReason.InsufficientScrap));
            Assert.That(_inventory.GetTotalAmount(CraftingAndUpgradeService.ScrapMetalId), Is.EqualTo(1));
            Assert.That(_inventory.GetTotalAmount(CraftingAndUpgradeService.SmallMedkitId), Is.EqualTo(0));

            // Case B: Inventory full (2-slot inventory: Slot 0 has 10 Scrap, Slot 1 has 5/5 Medkits max stack)
            InventoryService tightInventory = new InventoryService(_catalog, slotCapacity: 2);
            Assert.That(tightInventory.TryAdd(CraftingAndUpgradeService.ScrapMetalId, 10), Is.True);
            Assert.That(tightInventory.TryAdd(CraftingAndUpgradeService.SmallMedkitId, 5), Is.True);

            CraftResult fullResult = _craftingService.TryCraft(CraftingAndUpgradeService.RecipeMedkitSmall, tightInventory);
            Assert.That(fullResult.Success, Is.False);
            Assert.That(fullResult.RejectionReason, Is.EqualTo(CraftRejectionReason.InventoryFull));
            // Scrap must be refunded atomically with zero material loss
            Assert.That(tightInventory.GetTotalAmount(CraftingAndUpgradeService.ScrapMetalId), Is.EqualTo(10));
            Assert.That(tightInventory.GetTotalAmount(CraftingAndUpgradeService.SmallMedkitId), Is.EqualTo(5));
        }

        [Test]
        public void TryUseMedkit_HealsDamagedPlayerBy35Hp_AndRejectsAtFullHealthOrWhenDead()
        {
            _inventory.TryAdd(CraftingAndUpgradeService.SmallMedkitId, 2);

            // 1. At full health (100/100) -> rejected without consuming medkit
            MedkitUseResult fullHealthTry = _craftingService.TryUseMedkit(PlayerId, _inventory, _healthService);
            Assert.That(fullHealthTry.Success, Is.False);
            Assert.That(fullHealthTry.RejectionReason, Is.EqualTo(MedkitRejectionReason.AlreadyFullHealth));
            Assert.That(_inventory.GetTotalAmount(CraftingAndUpgradeService.SmallMedkitId), Is.EqualTo(2));

            // 2. Take 50 damage (100 -> 50 HP), then use medkit -> heals +35 HP to 85 HP and consumes 1 medkit
            _healthService.ApplyDamage(new DamageRequest(
                new HitId("hit.medkit.test.1"),
                new EntityId("zombie.1"),
                PlayerId,
                50,
                0f,
                DamageCause.Melee,
                false));
            Assert.That(_healthService.Read(PlayerId).CurrentHealth, Is.EqualTo(50));

            MedkitUseResult healResult = _craftingService.TryUseMedkit(PlayerId, _inventory, _healthService);
            Assert.That(healResult.Success, Is.True);
            Assert.That(healResult.RejectionReason, Is.EqualTo(MedkitRejectionReason.None));
            Assert.That(healResult.AmountHealed, Is.EqualTo(35));
            Assert.That(healResult.CurrentHealth, Is.EqualTo(85));
            Assert.That(healResult.RemainingMedkits, Is.EqualTo(1));
            Assert.That(_healthService.Read(PlayerId).CurrentHealth, Is.EqualTo(85));

            // 3. Kill player (85 -> 0 HP Dead), then try to use remaining medkit -> rejected as EntityDead
            _healthService.ApplyDamage(new DamageRequest(
                new HitId("hit.medkit.test.lethal"),
                new EntityId("zombie.1"),
                PlayerId,
                200,
                0f,
                DamageCause.Melee,
                true));
            Assert.That(_healthService.Read(PlayerId).State, Is.EqualTo(HealthState.Dead));

            MedkitUseResult deadTry = _craftingService.TryUseMedkit(PlayerId, _inventory, _healthService);
            Assert.That(deadTry.Success, Is.False);
            Assert.That(deadTry.RejectionReason, Is.EqualTo(MedkitRejectionReason.EntityDead));
            Assert.That(_inventory.GetTotalAmount(CraftingAndUpgradeService.SmallMedkitId), Is.EqualTo(1));
        }

        [Test]
        public void TryInstallAttachment_AppliesStatUpgradesForSuppressorMagazineRedDotAndScope()
        {
            _inventory.TryAdd(CraftingAndUpgradeService.ScrapMetalId, 30);
            WeaponDefinition basePistol = WeaponArsenal.CreateServicePistol();
            _combatService.InitializeWeapon(PlayerId, basePistol, basePistol.MagazineSize, 0);

            // 1. Suppressor: +15% Damage, -25% Spread
            WeaponUpgradeResult supRes = _craftingService.TryInstallAttachment(
                PlayerId,
                basePistol,
                WeaponAttachmentType.Suppressor,
                _inventory,
                _combatService);

            Assert.That(supRes.Success, Is.True);
            Assert.That(supRes.NewTier, Is.EqualTo(2));
            Assert.That(supRes.UpgradedWeapon.Damage, Is.GreaterThan(basePistol.Damage));
            Assert.That(supRes.UpgradedWeapon.Spread, Is.EqualTo(basePistol.Spread * 0.75f).Within(0.001f));

            // 2. Magazine: +50% MagazineSize, -20% ReloadDuration
            WeaponUpgradeResult magRes = _craftingService.TryInstallAttachment(
                PlayerId,
                supRes.UpgradedWeapon,
                WeaponAttachmentType.Magazine,
                _inventory,
                _combatService);

            Assert.That(magRes.Success, Is.True);
            Assert.That(magRes.NewTier, Is.EqualTo(3));
            Assert.That(magRes.UpgradedWeapon.MagazineSize, Is.EqualTo(18));
            Assert.That(magRes.UpgradedWeapon.ReloadDuration, Is.EqualTo(basePistol.ReloadDuration * 0.8f).Within(0.001f));
            Assert.That(_combatService.GetMagazineAmmo(PlayerId, basePistol.Id), Is.EqualTo(18));

            // 3. RedDot: +20% FireRate, -30% Spread
            WeaponUpgradeResult redDotRes = _craftingService.TryInstallAttachment(
                PlayerId,
                magRes.UpgradedWeapon,
                WeaponAttachmentType.RedDot,
                _inventory,
                _combatService);

            Assert.That(redDotRes.Success, Is.True);
            Assert.That(redDotRes.NewTier, Is.EqualTo(4));
            Assert.That(redDotRes.UpgradedWeapon.FireRate, Is.EqualTo(basePistol.FireRate * 1.2f).Within(0.001f));
            Assert.That(redDotRes.UpgradedWeapon.Spread, Is.LessThan(magRes.UpgradedWeapon.Spread));

            // 4. Scope: +35% Range, +20% Damage
            WeaponUpgradeResult scopeRes = _craftingService.TryInstallAttachment(
                PlayerId,
                redDotRes.UpgradedWeapon,
                WeaponAttachmentType.Scope,
                _inventory,
                _combatService);

            Assert.That(scopeRes.Success, Is.True);
            Assert.That(scopeRes.NewTier, Is.EqualTo(5));
            Assert.That(scopeRes.UpgradedWeapon.Range, Is.EqualTo(basePistol.Range * 1.35f).Within(0.001f));
            Assert.That(scopeRes.UpgradedWeapon.Damage, Is.GreaterThan(redDotRes.UpgradedWeapon.Damage));
        }

        [Test]
        public void TryInstallAttachment_DuplicateAttachment_IsRejectedWithoutConsumingMaterials()
        {
            _inventory.TryAdd(CraftingAndUpgradeService.ScrapMetalId, 10);
            WeaponDefinition shotgun = WeaponArsenal.CreateTacticalShotgun();

            WeaponUpgradeResult firstInstall = _craftingService.TryInstallAttachment(
                PlayerId,
                shotgun,
                WeaponAttachmentType.Suppressor,
                _inventory);
            Assert.That(firstInstall.Success, Is.True);
            Assert.That(_inventory.GetTotalAmount(CraftingAndUpgradeService.ScrapMetalId), Is.EqualTo(7));

            WeaponUpgradeResult duplicateInstall = _craftingService.TryInstallAttachment(
                PlayerId,
                firstInstall.UpgradedWeapon,
                WeaponAttachmentType.Suppressor,
                _inventory);

            Assert.That(duplicateInstall.Success, Is.False);
            Assert.That(duplicateInstall.RejectionReason, Is.EqualTo(UpgradeRejectionReason.AlreadyInstalled));
            Assert.That(_inventory.GetTotalAmount(CraftingAndUpgradeService.ScrapMetalId), Is.EqualTo(7));
        }

        [Test]
        public void TryInstallAttachment_PrefersWeaponPartItemOverScrapMetal_WhenPartIsInInventory()
        {
            _inventory.TryAdd(CraftingAndUpgradeService.ScrapMetalId, 10);
            _inventory.TryAdd(CraftingAndUpgradeService.MagazinePartId, 1);

            WeaponDefinition smg = WeaponArsenal.CreateCompactSmg();

            WeaponUpgradeResult upgradeResult = _craftingService.TryInstallAttachment(
                PlayerId,
                smg,
                WeaponAttachmentType.Magazine,
                _inventory);

            Assert.That(upgradeResult.Success, Is.True);
            Assert.That(upgradeResult.PartItemConsumed, Is.True);
            Assert.That(upgradeResult.ScrapConsumed, Is.EqualTo(0));
            Assert.That(_inventory.GetTotalAmount(CraftingAndUpgradeService.MagazinePartId), Is.EqualTo(0));
            Assert.That(_inventory.GetTotalAmount(CraftingAndUpgradeService.ScrapMetalId), Is.EqualTo(10));
        }

        [Test]
        public void CraftingMedkitAndUpgrade_PublishTypedEventsToEventBus()
        {
            int craftedEventCount = 0;
            int medkitEventCount = 0;
            int upgradeEventCount = 0;

            ItemCraftedEvent lastCrafted = default;
            MedkitUsedEvent lastMedkit = default;
            WeaponAttachmentInstalledEvent lastUpgrade = default;

            using (_eventBus.Subscribe<ItemCraftedEvent>(evt => { craftedEventCount++; lastCrafted = evt; }))
            using (_eventBus.Subscribe<MedkitUsedEvent>(evt => { medkitEventCount++; lastMedkit = evt; }))
            using (_eventBus.Subscribe<WeaponAttachmentInstalledEvent>(evt => { upgradeEventCount++; lastUpgrade = evt; }))
            {
                _inventory.TryAdd(CraftingAndUpgradeService.ScrapMetalId, 10);

                // 1. Craft a Small Medkit
                CraftResult craftRes = _craftingService.TryCraft(CraftingAndUpgradeService.RecipeMedkitSmall, _inventory);
                Assert.That(craftRes.Success, Is.True);
                Assert.That(craftedEventCount, Is.EqualTo(1));
                Assert.That(lastCrafted.RecipeId, Is.EqualTo(CraftingAndUpgradeService.RecipeMedkitSmall));
                Assert.That(lastCrafted.OutputItemId, Is.EqualTo(CraftingAndUpgradeService.SmallMedkitId));

                // 2. Damage player and use the crafted Small Medkit
                _healthService.ApplyDamage(new DamageRequest(
                    new HitId("hit.event.test"),
                    new EntityId("zombie.2"),
                    PlayerId,
                    40,
                    0f,
                    DamageCause.Melee,
                    false));

                MedkitUseResult medkitRes = _craftingService.TryUseMedkit(PlayerId, _inventory, _healthService);
                Assert.That(medkitRes.Success, Is.True);
                Assert.That(medkitEventCount, Is.EqualTo(1));
                Assert.That(lastMedkit.Entity, Is.EqualTo(PlayerId));
                Assert.That(lastMedkit.AmountHealed, Is.EqualTo(35));
                Assert.That(lastMedkit.CurrentHealth, Is.EqualTo(95));

                // 3. Install RedDot attachment onto Service Pistol
                WeaponDefinition pistol = WeaponArsenal.CreateServicePistol();
                WeaponUpgradeResult upgradeRes = _craftingService.TryInstallAttachment(
                    PlayerId,
                    pistol,
                    WeaponAttachmentType.RedDot,
                    _inventory,
                    _combatService);

                Assert.That(upgradeRes.Success, Is.True);
                Assert.That(upgradeEventCount, Is.EqualTo(1));
                Assert.That(lastUpgrade.Owner, Is.EqualTo(PlayerId));
                Assert.That(lastUpgrade.WeaponId, Is.EqualTo(pistol.Id));
                Assert.That(lastUpgrade.Attachment, Is.EqualTo(WeaponAttachmentType.RedDot));
                Assert.That(lastUpgrade.NewTier, Is.EqualTo(2));
            }
        }

        [Test]
        public void TryQuickCraftAmmoForWeapon_CraftsMatchingAmmoForPistolShotgunAndSmg()
        {
            Assert.That(_inventory.TryAdd(CraftingAndUpgradeService.ScrapMetalId, 10), Is.True);

            WeaponDefinition pistol = WeaponArsenal.CreateServicePistol();
            WeaponDefinition shotgun = WeaponArsenal.CreateTacticalShotgun();
            WeaponDefinition smg = WeaponArsenal.CreateCompactSmg();

            Assert.That(
                CraftingAndUpgradeService.ResolveAmmoRecipeForWeapon(pistol),
                Is.EqualTo(CraftingAndUpgradeService.RecipeHandgunAmmo));
            Assert.That(
                CraftingAndUpgradeService.ResolveAmmoRecipeForWeapon(shotgun),
                Is.EqualTo(CraftingAndUpgradeService.RecipeShotgunAmmo));
            Assert.That(
                CraftingAndUpgradeService.ResolveAmmoRecipeForWeapon(smg),
                Is.EqualTo(CraftingAndUpgradeService.RecipeSmgAmmo));
            Assert.That(
                CraftingAndUpgradeService.ResolveAmmoRecipeForWeapon(null),
                Is.EqualTo(CraftingAndUpgradeService.RecipeHandgunAmmo));

            CraftResult pistolAmmoRes = _craftingService.TryQuickCraftAmmoForWeapon(pistol, _inventory);
            Assert.That(pistolAmmoRes.Success, Is.True);
            Assert.That(pistolAmmoRes.OutputItemId, Is.EqualTo(CraftingAndUpgradeService.HandgunAmmoId));
            Assert.That(pistolAmmoRes.OutputAmount, Is.EqualTo(15));
            Assert.That(pistolAmmoRes.ScrapConsumed, Is.EqualTo(2));

            CraftResult shotgunAmmoRes = _craftingService.TryQuickCraftAmmoForWeapon(shotgun, _inventory);
            Assert.That(shotgunAmmoRes.Success, Is.True);
            Assert.That(shotgunAmmoRes.OutputItemId, Is.EqualTo(CraftingAndUpgradeService.ShotgunAmmoId));
            Assert.That(shotgunAmmoRes.OutputAmount, Is.EqualTo(6));
            Assert.That(shotgunAmmoRes.ScrapConsumed, Is.EqualTo(3));

            CraftResult smgAmmoRes = _craftingService.TryQuickCraftAmmoForWeapon(smg, _inventory);
            Assert.That(smgAmmoRes.Success, Is.True);
            Assert.That(smgAmmoRes.OutputItemId, Is.EqualTo(CraftingAndUpgradeService.SmgAmmoId));
            Assert.That(smgAmmoRes.OutputAmount, Is.EqualTo(25));
            Assert.That(smgAmmoRes.ScrapConsumed, Is.EqualTo(3));
            Assert.That(smgAmmoRes.RemainingScrap, Is.EqualTo(2));
        }

        [Test]
        public void TryInstallNextAttachment_SequentiallyInstallsAll4Attachments_ThenRejectsWithMaxTierReached()
        {
            Assert.That(_inventory.TryAdd(CraftingAndUpgradeService.ScrapMetalId, 20), Is.True);

            WeaponDefinition currentWeapon = WeaponArsenal.CreateServicePistol();
            _combatService.InitializeWeapon(PlayerId, currentWeapon, currentWeapon.MagazineSize, 0);

            WeaponAttachmentType[] expectedOrder =
            {
                WeaponAttachmentType.Suppressor,
                WeaponAttachmentType.Magazine,
                WeaponAttachmentType.RedDot,
                WeaponAttachmentType.Scope
            };

            for (int i = 0; i < expectedOrder.Length; i++)
            {
                Assert.That(
                    _craftingService.TryGetNextUninstalledAttachment(currentWeapon.Id, out WeaponAttachmentType nextCandidate),
                    Is.True);
                Assert.That(nextCandidate, Is.EqualTo(expectedOrder[i]));

                WeaponUpgradeResult stepResult = _craftingService.TryInstallNextAttachment(
                    PlayerId,
                    currentWeapon,
                    _inventory,
                    _combatService);

                Assert.That(stepResult.Success, Is.True);
                Assert.That(stepResult.Attachment, Is.EqualTo(expectedOrder[i]));
                Assert.That(stepResult.NewTier, Is.EqualTo(i + 2));
                currentWeapon = stepResult.UpgradedWeapon;
            }

            Assert.That(
                _craftingService.TryGetNextUninstalledAttachment(currentWeapon.Id, out WeaponAttachmentType terminalCandidate),
                Is.False);
            Assert.That(terminalCandidate, Is.EqualTo(WeaponAttachmentType.Scope));

            int scrapBeforeMaxTry = _inventory.GetTotalAmount(CraftingAndUpgradeService.ScrapMetalId);
            WeaponUpgradeResult maxTierResult = _craftingService.TryInstallNextAttachment(
                PlayerId,
                currentWeapon,
                _inventory,
                _combatService);

            Assert.That(maxTierResult.Success, Is.False);
            Assert.That(maxTierResult.RejectionReason, Is.EqualTo(UpgradeRejectionReason.MaxTierReached));
            Assert.That(maxTierResult.Attachment, Is.EqualTo(WeaponAttachmentType.Scope));
            Assert.That(_inventory.GetTotalAmount(CraftingAndUpgradeService.ScrapMetalId), Is.EqualTo(scrapBeforeMaxTry));
        }

        [Test]
        public void GameplayInputFrame_ExposesHealPressedAndCraftPressed_WhilePreservingBackwardsCompatibility()
        {
            // 9-argument legacy constructor call
            GameplayInputFrame legacyFrame = new GameplayInputFrame(
                new Vector2D(1f, 0f),
                new Vector2D(0f, 1f),
                firePressed: true,
                fireHeld: true,
                dodgePressed: false,
                reloadPressed: false,
                interactPressed: true,
                quickSlotSelect: 2,
                activeDevice: InputDeviceType.KeyboardMouse);

            Assert.That(legacyFrame.HealPressed, Is.False);
            Assert.That(legacyFrame.CraftPressed, Is.False);
            Assert.That(legacyFrame.InteractPressed, Is.True);
            Assert.That(legacyFrame.QuickSlotSelect, Is.EqualTo(2));

            // 11-argument extended constructor call
            GameplayInputFrame hotkeyFrame = new GameplayInputFrame(
                Vector2D.Zero,
                new Vector2D(1f, 0f),
                firePressed: false,
                fireHeld: false,
                dodgePressed: false,
                reloadPressed: false,
                interactPressed: false,
                quickSlotSelect: 0,
                activeDevice: InputDeviceType.KeyboardMouse,
                healPressed: true,
                craftPressed: true);

            Assert.That(hotkeyFrame.HealPressed, Is.True);
            Assert.That(hotkeyFrame.CraftPressed, Is.True);
            Assert.That(GameplayInputFrame.Empty.HealPressed, Is.False);
            Assert.That(GameplayInputFrame.Empty.CraftPressed, Is.False);
        }

        private sealed class ManualHealthClock : IHealthClock
        {
            public float Now { get; set; }
        }
    }
}
