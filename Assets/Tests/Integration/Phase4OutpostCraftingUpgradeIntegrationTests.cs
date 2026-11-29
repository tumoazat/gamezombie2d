using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using GameZombie.Domain.Combat;
using GameZombie.Domain.Health;
using GameZombie.Domain.Inventory;
using GameZombie.Presentation;
using EntityId = GameZombie.Domain.Health.EntityId;

namespace GameZombie.Tests.Integration
{
    [TestFixture]
    public sealed class Phase4OutpostCraftingUpgradeIntegrationTests
    {
        private const string OutpostSpritesheetPath = "Assets/Art/Outpost/phase4_outpost_loot_spritesheet.png";
        private const string OutpostWorkbenchPrefabPath = "Assets/Prefabs/Environment/Prop_Outpost_Workbench.prefab";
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
        public void Phase4OutpostSpritesheet_AndWorkbenchPrefab_AreSlicedWithCleanAlphaAndComponents()
        {
            // 1. Verify Phase 4 Outpost loot spritesheet is sliced into 12 sprites at 16 PPU (SpriteImportMode.Multiple)
            VerifySlicedSpritesheet(OutpostSpritesheetPath, expectedSpriteCount: 12, expectedPpu: 16f);

            // 2. Verify Prop_Outpost_Workbench.prefab exists and has OutpostWorkbenchPresenter, SpriteRenderer (with non-null sprite), and Collider2D
            GameObject workbenchPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(OutpostWorkbenchPrefabPath);
            Assert.That(workbenchPrefab, Is.Not.Null, $"Outpost Workbench prefab must exist at '{OutpostWorkbenchPrefabPath}'.");

            OutpostWorkbenchPresenter presenter = workbenchPrefab.GetComponentInChildren<OutpostWorkbenchPresenter>(true);
            Assert.That(presenter, Is.Not.Null, $"'{OutpostWorkbenchPrefabPath}' must have an OutpostWorkbenchPresenter component.");

            SpriteRenderer spriteRenderer = workbenchPrefab.GetComponentInChildren<SpriteRenderer>(true);
            Assert.That(spriteRenderer, Is.Not.Null, $"'{OutpostWorkbenchPrefabPath}' must have a SpriteRenderer component.");
            Assert.That(spriteRenderer.sprite, Is.Not.Null, $"'{OutpostWorkbenchPrefabPath}' SpriteRenderer must have a non-null sprite.");

            Collider2D collider = workbenchPrefab.GetComponentInChildren<Collider2D>(true);
            Assert.That(collider, Is.Not.Null, $"'{OutpostWorkbenchPrefabPath}' must have a Collider2D component.");
        }

        [Test]
        public void PlayerPresenter_CraftsAmmoAndMedkitFromScrapMetal_AndHealsWithMedkit()
        {
            GameBootstrap bootstrap = CreateInitializedBootstrap();
            PlayerPresenter player = CreatePlayerPresenter(Vector3.zero);

            player.InitializeCombatLoadout(bootstrap);

            ItemId scrapMetalId = CraftingAndUpgradeService.ScrapMetalId;
            ItemId smallMedkitId = CraftingAndUpgradeService.SmallMedkitId;
            ItemId shotgunAmmoId = new ItemId("ammo.shotgun");

            int initialScrap = bootstrap.InventoryService.GetTotalAmount(scrapMetalId);
            Assert.That(initialScrap, Is.GreaterThanOrEqualTo(10),
                "Player must start with at least 10 mat.scrap_metal after InitializeCombatLoadout.");

            int initialShotgunAmmo = bootstrap.InventoryService.GetTotalAmount(shotgunAmmoId);
            Assert.That(initialShotgunAmmo, Is.EqualTo(24),
                "Player must start with 24 shotgun reserve ammo.");

            // 1. Craft shotgun ammo ("craft.shotgun_ammo": 3 scrap -> 6 ammo.shotgun)
            CraftResult ammoCraftResult = player.TryCraftItem(CraftingAndUpgradeService.RecipeShotgunAmmo);
            Assert.That(ammoCraftResult.Success, Is.True, "Crafting shotgun ammo must succeed.");

            int shotgunAmmoAfterCraft = bootstrap.InventoryService.GetTotalAmount(shotgunAmmoId);
            Assert.That(shotgunAmmoAfterCraft, Is.EqualTo(initialShotgunAmmo + 6),
                "Shotgun reserve ammo must increase by +6 (24 -> 30).");

            int scrapAfterAmmoCraft = bootstrap.InventoryService.GetTotalAmount(scrapMetalId);
            Assert.That(scrapAfterAmmoCraft, Is.EqualTo(initialScrap - 3),
                "Scrap metal must decrease by 3 after crafting shotgun ammo.");

            // 2. Craft small medkit ("craft.medkit_small": 2 scrap -> 1 medkit.small)
            int initialMedkits = bootstrap.InventoryService.GetTotalAmount(smallMedkitId);
            CraftResult medkitCraftResult = player.TryCraftItem(CraftingAndUpgradeService.RecipeMedkitSmall);
            Assert.That(medkitCraftResult.Success, Is.True, "Crafting small medkit must succeed.");

            int medkitsAfterCraft = bootstrap.InventoryService.GetTotalAmount(smallMedkitId);
            Assert.That(medkitsAfterCraft, Is.EqualTo(initialMedkits + 1),
                "Small medkit count must increase by +1.");

            int scrapAfterMedkitCraft = bootstrap.InventoryService.GetTotalAmount(scrapMetalId);
            Assert.That(scrapAfterMedkitCraft, Is.EqualTo(scrapAfterAmmoCraft - 2),
                "Scrap metal must decrease by 2 after crafting small medkit.");

            // 3. Apply 50 damage to player (100 -> 50 HP)
            DamageResult damageResult = bootstrap.HealthService.ApplyDamage(new DamageRequest(
                HitResolver.GenerateHitId("test_player_damage_50"),
                new EntityId("entity.hazard"),
                player.EntityId,
                amount: 50,
                staggerAmount: 0f,
                DamageCause.Hazard,
                canInterrupt: false));

            Assert.That(damageResult.Accepted, Is.True, "Applying 50 damage to player must be accepted.");
            Assert.That(bootstrap.HealthService.Read(player.EntityId).CurrentHealth, Is.EqualTo(50),
                "Player HP must drop from 100 to 50.");

            // 4. Heal with medkit (+35 HP -> 85 HP)
            MedkitUseResult healResult = player.TryUseMedkit();
            Assert.That(healResult.Success, Is.True, "TryUseMedkit must succeed when player is damaged and has medkit.");
            Assert.That(healResult.AmountHealed, Is.EqualTo(35), "Small medkit must heal 35 HP.");
            Assert.That(bootstrap.HealthService.Read(player.EntityId).CurrentHealth, Is.EqualTo(85),
                "Player health must be 85 HP after healing 35 from 50 HP.");
        }

        [Test]
        public void OutpostWorkbench_InstallsSuppressorMagazineRedDotAndScope_UpgradingWeaponInCombatService()
        {
            GameBootstrap bootstrap = CreateInitializedBootstrap();
            PlayerPresenter player = CreatePlayerPresenter(Vector3.zero);
            OutpostWorkbenchPresenter workbench = CreateOutpostWorkbenchPresenter(new Vector3(1.5f, 0f, 0f));

            player.InitializeCombatLoadout(bootstrap);
            bootstrap.InventoryService.TryAdd(CraftingAndUpgradeService.ScrapMetalId, 20);

            // Baseline Service Pistol stats
            WeaponDefinition baselinePistol = player.EquippedWeapon;
            Assert.That(baselinePistol, Is.Not.Null);
            Assert.That(baselinePistol.MagazineSize, Is.EqualTo(12));
            Assert.That(baselinePistol.Damage, Is.EqualTo(25));
            Assert.That(baselinePistol.FireRate, Is.EqualTo(6f).Within(0.001f));
            Assert.That(baselinePistol.Range, Is.EqualTo(18f).Within(0.001f));
            Assert.That(baselinePistol.Spread, Is.EqualTo(1.5f).Within(0.001f));

            // Install all 4 attachments via OutpostWorkbenchPresenter
            WeaponUpgradeResult suppressorResult = workbench.InteractInstallAttachment(player, WeaponAttachmentType.Suppressor);
            Assert.That(suppressorResult.Success, Is.True, "Installing Suppressor attachment must succeed.");

            WeaponUpgradeResult magazineResult = workbench.InteractInstallAttachment(player, WeaponAttachmentType.Magazine);
            Assert.That(magazineResult.Success, Is.True, "Installing Magazine attachment must succeed.");

            WeaponUpgradeResult redDotResult = workbench.InteractInstallAttachment(player, WeaponAttachmentType.RedDot);
            Assert.That(redDotResult.Success, Is.True, "Installing RedDot attachment must succeed.");

            WeaponUpgradeResult scopeResult = workbench.InteractInstallAttachment(player, WeaponAttachmentType.Scope);
            Assert.That(scopeResult.Success, Is.True, "Installing Scope attachment must succeed.");

            IReadOnlyCollection<WeaponAttachmentType> installedAttachments = player.GetEquippedWeaponAttachments();
            Assert.That(installedAttachments, Is.Not.Null);
            Assert.That(installedAttachments.Count, Is.EqualTo(4), "Equipped weapon must have all 4 attachments installed.");

            WeaponDefinition upgradedPistol = player.EquippedWeapon;
            Assert.That(upgradedPistol.MagazineSize, Is.GreaterThan(12), "Upgraded MagazineSize must be > 12.");
            Assert.That(upgradedPistol.Damage, Is.GreaterThan(25), "Upgraded Damage must be > 25.");
            Assert.That(upgradedPistol.FireRate, Is.GreaterThan(6f), "Upgraded FireRate must be > 6f.");
            Assert.That(upgradedPistol.Range, Is.GreaterThan(18f), "Upgraded Range must be > 18f.");
            Assert.That(upgradedPistol.Spread, Is.LessThan(1.5f), "Upgraded Spread must be < 1.5f.");

            int combatMagazineAmmo = bootstrap.CombatService.GetMagazineAmmo(player.EntityId, upgradedPistol.Id);
            Assert.That(combatMagazineAmmo, Is.EqualTo(upgradedPistol.MagazineSize),
                "CombatService magazine ammo for equipped weapon must match the upgraded MagazineSize.");
        }

        [Test]
        public void CombatPrototypeScene_ContainsOutpostWorkbenchPresenter()
        {
            var scene = EditorSceneManager.OpenScene(CombatPrototypeScenePath, OpenSceneMode.Single);
            Assert.That(scene.IsValid(), Is.True, $"Scene '{CombatPrototypeScenePath}' must be valid.");

            OutpostWorkbenchPresenter workbench = UnityEngine.Object.FindAnyObjectByType<OutpostWorkbenchPresenter>();
            Assert.That(workbench, Is.Not.Null,
                "CombatPrototype scene must contain an OutpostWorkbenchPresenter instance.");
        }

        private static void VerifySlicedSpritesheet(string assetPath, int expectedSpriteCount, float expectedPpu)
        {
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            Assert.That(importer, Is.Not.Null, $"TextureImporter must exist at '{assetPath}'.");
            Assert.That(importer.spriteImportMode, Is.EqualTo(SpriteImportMode.Multiple),
                $"Spritesheet '{assetPath}' must use SpriteImportMode.Multiple.");
            Assert.That(importer.spritePixelsPerUnit, Is.EqualTo(expectedPpu),
                $"Spritesheet '{assetPath}' must have spritePixelsPerUnit == {expectedPpu}.");

            Sprite[] sprites = AssetDatabase.LoadAllAssetsAtPath(assetPath).OfType<Sprite>().ToArray();
            Assert.That(sprites.Length, Is.EqualTo(expectedSpriteCount),
                $"Spritesheet '{assetPath}' must be sliced into {expectedSpriteCount} sprites.");

            foreach (Sprite sprite in sprites)
            {
                Assert.That(sprite, Is.Not.Null, $"Sliced sprite in '{assetPath}' must not be null.");
                Assert.That(sprite.pixelsPerUnit, Is.EqualTo(expectedPpu),
                    $"Sprite '{sprite.name}' in '{assetPath}' must have pixelsPerUnit == {expectedPpu}.");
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
