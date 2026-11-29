using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using GameZombie.Domain.Combat;
using GameZombie.Domain.Health;
using GameZombie.Domain.Inventory;
using GameZombie.Presentation;
using EntityId = GameZombie.Domain.Health.EntityId;

namespace GameZombie.Tests.Integration
{
    [TestFixture]
    public sealed class Phase4HotkeysAndHudIntegrationTests
    {
        private const string CombatPrototypeScenePath = "Assets/Scenes/CombatPrototype.unity";

        private readonly List<UnityEngine.Object> _createdObjects = new List<UnityEngine.Object>();

        [SetUp]
        public void SetUp()
        {
            ClearSingletonBootstrap();
            Physics2D.SyncTransforms();
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = _createdObjects.Count - 1; i >= 0; i--)
            {
                if (_createdObjects[i] != null)
                {
                    UnityEngine.Object.DestroyImmediate(_createdObjects[i]);
                }
            }

            _createdObjects.Clear();
            ClearSingletonBootstrap();
            Physics2D.SyncTransforms();
        }

        [Test]
        public void QuickCraftHotkeyC_CraftsAmmoMatchingCurrentlyEquippedWeaponSlot()
        {
            GameBootstrap bootstrap = CreateInitializedBootstrap();
            PlayerPresenter player = CreatePlayerPresenter(new Vector3(100f, 100f, 0f));

            player.InitializeCombatLoadout(bootstrap);

            Assert.That(bootstrap.InventoryService.GetTotalAmount(CraftingAndUpgradeService.ScrapMetalId), Is.EqualTo(16),
                "Player must start with 16 mat.scrap_metal.");

            // 1. Slot 1 (Service Pistol): 2 scrap -> +15 handgun ammo (60 -> 75), scrap 16 -> 14
            Assert.That(player.ActiveQuickSlot, Is.EqualTo(1));
            Assert.That(bootstrap.CombatService.GetReserveAmmo(player.EntityId, player.EquippedWeapon.Id), Is.EqualTo(60));

            CraftResult r1 = player.TryQuickCraftAmmoForEquippedWeapon();
            Assert.That(r1.Success, Is.True, "Quick-crafting ammo for equipped Service Pistol (Slot 1) must succeed.");
            Assert.That(r1.OutputItemId, Is.EqualTo(CraftingAndUpgradeService.HandgunAmmoId));
            Assert.That(bootstrap.InventoryService.GetTotalAmount(CraftingAndUpgradeService.HandgunAmmoId), Is.EqualTo(75));
            Assert.That(bootstrap.CombatService.GetReserveAmmo(player.EntityId, player.EquippedWeapon.Id), Is.EqualTo(75),
                "Pistol reserve ammo must increase from 60 to 75.");
            Assert.That(bootstrap.InventoryService.GetTotalAmount(CraftingAndUpgradeService.ScrapMetalId), Is.EqualTo(14),
                "Scrap must decrease from 16 to 14.");

            // 2. Switch to Slot 2 (Tactical Shotgun): 3 scrap -> +6 shotgun shells (24 -> 30), scrap 14 -> 11
            Assert.That(player.SwitchWeaponSlot(2), Is.True);
            Assert.That(player.ActiveQuickSlot, Is.EqualTo(2));
            Assert.That(bootstrap.CombatService.GetReserveAmmo(player.EntityId, player.EquippedWeapon.Id), Is.EqualTo(24));

            CraftResult r2 = player.TryQuickCraftAmmoForEquippedWeapon();
            Assert.That(r2.Success, Is.True, "Quick-crafting ammo for equipped Tactical Shotgun (Slot 2) must succeed.");
            Assert.That(r2.OutputItemId, Is.EqualTo(CraftingAndUpgradeService.ShotgunAmmoId));
            Assert.That(bootstrap.InventoryService.GetTotalAmount(CraftingAndUpgradeService.ShotgunAmmoId), Is.EqualTo(30));
            Assert.That(bootstrap.CombatService.GetReserveAmmo(player.EntityId, player.EquippedWeapon.Id), Is.EqualTo(30),
                "Shotgun reserve ammo must increase from 24 to 30.");
            Assert.That(bootstrap.InventoryService.GetTotalAmount(CraftingAndUpgradeService.ScrapMetalId), Is.EqualTo(11),
                "Scrap must decrease from 14 to 11.");

            // 3. Switch to Slot 3 (Compact SMG): 3 scrap -> +25 SMG rounds (120 -> 145), scrap 11 -> 8
            Assert.That(player.SwitchWeaponSlot(3), Is.True);
            Assert.That(player.ActiveQuickSlot, Is.EqualTo(3));
            Assert.That(bootstrap.CombatService.GetReserveAmmo(player.EntityId, player.EquippedWeapon.Id), Is.EqualTo(120));

            CraftResult r3 = player.TryQuickCraftAmmoForEquippedWeapon();
            Assert.That(r3.Success, Is.True, "Quick-crafting ammo for equipped Compact SMG (Slot 3) must succeed.");
            Assert.That(r3.OutputItemId, Is.EqualTo(CraftingAndUpgradeService.SmgAmmoId));
            Assert.That(bootstrap.InventoryService.GetTotalAmount(CraftingAndUpgradeService.SmgAmmoId), Is.EqualTo(145));
            Assert.That(bootstrap.CombatService.GetReserveAmmo(player.EntityId, player.EquippedWeapon.Id), Is.EqualTo(145),
                "SMG reserve ammo must increase from 120 to 145.");
            Assert.That(bootstrap.InventoryService.GetTotalAmount(CraftingAndUpgradeService.ScrapMetalId), Is.EqualTo(8),
                "Scrap must decrease from 11 to 8.");
        }

        [Test]
        public void InteractHotkeyE_NearWorkbench_SequentiallyInstallsAll4AttachmentsAndRejectsWhenFarOrMaxed()
        {
            GameBootstrap bootstrap = CreateInitializedBootstrap();
            PlayerPresenter player = CreatePlayerPresenter(new Vector3(100f, 100f, 0f));
            OutpostWorkbenchPresenter workbench = CreateOutpostWorkbenchPresenter(new Vector3(120f, 100f, 0f));

            player.InitializeCombatLoadout(bootstrap);
            bootstrap.InventoryService.TryAdd(CraftingAndUpgradeService.ScrapMetalId, 20);
            Physics2D.SyncTransforms();

            Assert.That(player.GetEquippedWeaponTier(), Is.EqualTo(1));

            // 1. Workbench is far away at (120, 100, 0) -> interaction must fail
            WeaponUpgradeResult farResult = player.TryInteractWithNearbyWorkbench();
            Assert.That(farResult.Success, Is.False,
                "TryInteractWithNearbyWorkbench must reject upgrade when no workbench is in range.");
            Assert.That(player.GetEquippedWeaponTier(), Is.EqualTo(1));

            // 2. Move workbench within range at (101.2, 100, 0)
            workbench.transform.position = new Vector3(101.2f, 100f, 0f);
            Physics2D.SyncTransforms();

            // 3. Install all 4 attachments sequentially in canonical order: Suppressor, Magazine, RedDot, Scope
            WeaponAttachmentType[] expectedOrder =
            {
                WeaponAttachmentType.Suppressor,
                WeaponAttachmentType.Magazine,
                WeaponAttachmentType.RedDot,
                WeaponAttachmentType.Scope
            };

            for (int i = 0; i < expectedOrder.Length; i++)
            {
                WeaponUpgradeResult upgradeResult = player.TryInteractWithNearbyWorkbench();
                Assert.That(upgradeResult.Success, Is.True,
                    $"Sequential workbench upgrade #{i + 1} ({expectedOrder[i]}) must succeed.");
                Assert.That(upgradeResult.Attachment, Is.EqualTo(expectedOrder[i]),
                    $"Upgrade #{i + 1} must install {expectedOrder[i]}.");
                Assert.That(upgradeResult.NewTier, Is.EqualTo(i + 2));
                Assert.That(player.GetEquippedWeaponTier(), Is.EqualTo(i + 2));
            }

            Assert.That(player.GetEquippedWeaponTier(), Is.EqualTo(5),
                "Equipped weapon tier must be 5 after installing all 4 attachments.");

            // 4. 5th interaction must reject with MaxTierReached
            WeaponUpgradeResult maxedResult = player.TryInteractWithNearbyWorkbench();
            Assert.That(maxedResult.Success, Is.False,
                "5th workbench upgrade attempt must fail when all 4 attachments are already installed.");
            Assert.That(maxedResult.RejectionReason, Is.EqualTo(UpgradeRejectionReason.MaxTierReached));
        }

        [Test]
        public void HudPresenter_UpdatesScrapMedkitAndWeaponTierTexts_OnQuickCraftHealAndUpgrade()
        {
            GameBootstrap bootstrap = CreateInitializedBootstrap();
            PlayerPresenter player = CreatePlayerPresenter(new Vector3(100f, 100f, 0f));
            OutpostWorkbenchPresenter workbench = CreateOutpostWorkbenchPresenter(new Vector3(101f, 100f, 0f));
            Physics2D.SyncTransforms();

            GameObject hudGo = CreateGameObject("HUD_TestPhase4Canvas");
            HudPresenter hud = hudGo.AddComponent<HudPresenter>();
            hud.SetPlayerPresenter(player);

            Text scrapText = CreateUiText("Scrap_Text", hudGo.transform);
            Text medkitText = CreateUiText("Medkit_Text", hudGo.transform);
            Text weaponTierText = CreateUiText("Weapon_Tier_Text", hudGo.transform);

            hud.ConfigurePhase4Bindings(scrapText, medkitText, weaponTierText);

            player.InitializeCombatLoadout(bootstrap);
            hud.RefreshNow();

            // 1. Initial Phase 4 HUD values
            Assert.That(scrapText.text, Is.EqualTo("SCRAP: 16"));
            Assert.That(medkitText.text, Is.EqualTo("MEDKIT: 1 [H]"));
            Assert.That(weaponTierText.text, Does.Contain("TIER 1 (0/4)"));

            // 2. Quick-craft ammo for equipped Pistol (-2 scrap -> 14)
            CraftResult craftResult = player.TryQuickCraftAmmoForEquippedWeapon();
            Assert.That(craftResult.Success, Is.True);
            hud.RefreshNow();
            Assert.That(scrapText.text, Is.EqualTo("SCRAP: 14"));

            // 3. Interact with nearby workbench (Suppressor -3 scrap -> 11, Tier 2 (1/4))
            WeaponUpgradeResult upgradeResult = player.TryInteractWithNearbyWorkbench();
            Assert.That(upgradeResult.Success, Is.True);
            Assert.That(upgradeResult.Attachment, Is.EqualTo(WeaponAttachmentType.Suppressor));
            hud.RefreshNow();
            Assert.That(scrapText.text, Is.EqualTo("SCRAP: 11"));
            Assert.That(weaponTierText.text, Does.Contain("TIER 2 (1/4)"));

            // 4. Apply 40 damage to player, heal with Medkit [H], and verify Medkit count drops to 0
            DamageResult damageResult = bootstrap.HealthService.ApplyDamage(new DamageRequest(
                HitResolver.GenerateHitId("test_phase4_hud_damage_40"),
                new EntityId("entity.hazard"),
                player.EntityId,
                amount: 40,
                staggerAmount: 0f,
                DamageCause.Hazard,
                canInterrupt: false));
            Assert.That(damageResult.Accepted, Is.True);

            MedkitUseResult healResult = player.TryUseMedkit();
            Assert.That(healResult.Success, Is.True);
            hud.RefreshNow();
            Assert.That(medkitText.text, Is.EqualTo("MEDKIT: 0 [H]"));
        }

        [Test]
        public void CombatPrototypeScene_HudCanvasContainsScrapMedkitAndWeaponTierTexts()
        {
            var scene = EditorSceneManager.OpenScene(CombatPrototypeScenePath, OpenSceneMode.Single);
            Assert.That(scene.IsValid(), Is.True, $"Scene '{CombatPrototypeScenePath}' must be valid.");

            GameObject hudCanvasObj = GameObject.Find("HUD_Canvas");
            Assert.That(hudCanvasObj, Is.Not.Null, "HUD_Canvas must exist in CombatPrototype scene.");

            Transform[] descendants = hudCanvasObj.GetComponentsInChildren<Transform>(true);
            string[] expectedTextNodeNames = { "Scrap_Text", "Medkit_Text", "Weapon_Tier_Text" };

            foreach (string nodeName in expectedTextNodeNames)
            {
                Transform textTransform = descendants.FirstOrDefault(t => t.name == nodeName);
                Assert.That(textTransform, Is.Not.Null, $"HUD_Canvas must contain '{nodeName}'.");

                Text textComponent = textTransform.GetComponent<Text>();
                Assert.That(textComponent, Is.Not.Null, $"'{nodeName}' must have a UnityEngine.UI.Text component.");
            }
        }

        private GameBootstrap CreateInitializedBootstrap()
        {
            GameObject bootstrapGo = CreateGameObject("TestGameBootstrap");
            GameBootstrap bootstrap = bootstrapGo.AddComponent<GameBootstrap>();

            SetBootstrapInstance(bootstrap);
            InvokePrivateMethod(bootstrap, "InitializeServices");
            return bootstrap;
        }

        private PlayerPresenter CreatePlayerPresenter(Vector3 position)
        {
            GameObject playerGo = CreateGameObject("TestPlayer");
            playerGo.transform.position = position;
            BoxCollider2D collider = playerGo.AddComponent<BoxCollider2D>();
            collider.size = new Vector2(0.8f, 0.8f);
            collider.isTrigger = false;

            PlayerPresenter player = playerGo.AddComponent<PlayerPresenter>();
            InvokePrivateMethodIfExists(player, "Awake");
            return player;
        }

        private OutpostWorkbenchPresenter CreateOutpostWorkbenchPresenter(Vector3 position)
        {
            GameObject workbenchGo = CreateGameObject("TestOutpostWorkbench");
            workbenchGo.transform.position = position;
            BoxCollider2D collider = workbenchGo.AddComponent<BoxCollider2D>();
            collider.size = new Vector2(1.5f, 1.0f);
            collider.isTrigger = false;

            OutpostWorkbenchPresenter workbench = workbenchGo.AddComponent<OutpostWorkbenchPresenter>();
            InvokePrivateMethodIfExists(workbench, "Awake");
            return workbench;
        }

        private GameObject CreateGameObject(string name)
        {
            GameObject go = new GameObject(name);
            _createdObjects.Add(go);
            return go;
        }

        private Text CreateUiText(string name, Transform parent)
        {
            GameObject go = CreateGameObject(name);
            go.transform.SetParent(parent, false);
            return go.AddComponent<Text>();
        }

        private static void ClearSingletonBootstrap()
        {
            if (GameBootstrap.Instance != null)
            {
                GameBootstrap.Instance.EventBus?.Clear();
                SetBootstrapInstance(null);
            }
        }

        private static void SetBootstrapInstance(GameBootstrap instance)
        {
            PropertyInfo prop = typeof(GameBootstrap).GetProperty(
                "Instance",
                BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            MethodInfo setter = prop?.GetSetMethod(true);
            setter?.Invoke(null, new object[] { instance });
        }

        private static void InvokePrivateMethod(object target, string methodName, params object[] args)
        {
            MethodInfo method = target.GetType().GetMethod(
                methodName,
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            Assert.That(method, Is.Not.Null, $"Expected method '{methodName}' on '{target.GetType().Name}'.");
            method.Invoke(target, args);
        }

        private static void InvokePrivateMethodIfExists(object target, string methodName, params object[] args)
        {
            MethodInfo method = target.GetType().GetMethod(
                methodName,
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            method?.Invoke(target, args);
        }
    }
}
