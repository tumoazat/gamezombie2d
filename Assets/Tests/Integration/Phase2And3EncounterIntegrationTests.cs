using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using GameZombie.Domain.AI;
using GameZombie.Domain.Combat;
using GameZombie.Domain.Health;
using GameZombie.Presentation;

namespace GameZombie.Tests.Integration
{
    [TestFixture]
    public sealed class Phase2And3EncounterIntegrationTests
    {
        private const string BossSpritesheetPath = "Assets/Art/Characters/Boss/boss_giant_spritesheet.png";
        private const string CleanupSoldierSpritesheetPath = "Assets/Art/Characters/CleanupForce/cleanup_soldier_spritesheet.png";
        private const string BossAnimatorPath = "Assets/Animations/Boss/BossAnimator.controller";
        private const string CleanupSoldierAnimatorPath = "Assets/Animations/CleanupForce/CleanupSoldierAnimator.controller";
        private const string BossPrefabPath = "Assets/Prefabs/Boss_BioTitan.prefab";
        private const string CleanupSoldierPrefabPath = "Assets/Prefabs/Cleanup_Soldier.prefab";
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
        public void Phase2And3Assets_BossAndCleanupSoldierSpritesAnimatorsAndPrefabs_AreValid()
        {
            // 1. Verify Boss giant spritesheet is sliced into 8 sprites at 16 PPU
            VerifySlicedSpritesheet(BossSpritesheetPath, expectedSpriteCount: 8, expectedPpu: 16f);

            // 2. Verify Cleanup Soldier spritesheet is sliced into 12 sprites at 16 PPU
            VerifySlicedSpritesheet(CleanupSoldierSpritesheetPath, expectedSpriteCount: 12, expectedPpu: 16f);

            // 3. Verify Boss and Cleanup Soldier AnimatorControllers exist
            RuntimeAnimatorController bossAnimator = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(BossAnimatorPath);
            Assert.That(bossAnimator, Is.Not.Null, $"BossAnimator controller must exist at '{BossAnimatorPath}'.");

            RuntimeAnimatorController soldierAnimator = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(CleanupSoldierAnimatorPath);
            Assert.That(soldierAnimator, Is.Not.Null, $"CleanupSoldierAnimator controller must exist at '{CleanupSoldierAnimatorPath}'.");

            // 4. Verify Boss_BioTitan.prefab has BossPresenter, SpriteRenderer, Animator, and Collider2D
            GameObject bossPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefabPath);
            Assert.That(bossPrefab, Is.Not.Null, $"Boss prefab must exist at '{BossPrefabPath}'.");
            Assert.That(bossPrefab.GetComponentInChildren<BossPresenter>(true), Is.Not.Null,
                $"'{BossPrefabPath}' must have a BossPresenter component.");
            Assert.That(bossPrefab.GetComponentInChildren<SpriteRenderer>(true), Is.Not.Null,
                $"'{BossPrefabPath}' must have a SpriteRenderer component.");
            Assert.That(bossPrefab.GetComponentInChildren<Animator>(true), Is.Not.Null,
                $"'{BossPrefabPath}' must have an Animator component.");
            Assert.That(bossPrefab.GetComponentInChildren<Collider2D>(true), Is.Not.Null,
                $"'{BossPrefabPath}' must have a Collider2D component.");

            // 5. Verify Cleanup_Soldier.prefab has CleanupSoldierPresenter, SpriteRenderer, Animator, and Collider2D
            GameObject soldierPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CleanupSoldierPrefabPath);
            Assert.That(soldierPrefab, Is.Not.Null, $"Cleanup Soldier prefab must exist at '{CleanupSoldierPrefabPath}'.");
            Assert.That(soldierPrefab.GetComponentInChildren<CleanupSoldierPresenter>(true), Is.Not.Null,
                $"'{CleanupSoldierPrefabPath}' must have a CleanupSoldierPresenter component.");
            Assert.That(soldierPrefab.GetComponentInChildren<SpriteRenderer>(true), Is.Not.Null,
                $"'{CleanupSoldierPrefabPath}' must have a SpriteRenderer component.");
            Assert.That(soldierPrefab.GetComponentInChildren<Animator>(true), Is.Not.Null,
                $"'{CleanupSoldierPrefabPath}' must have an Animator component.");
            Assert.That(soldierPrefab.GetComponentInChildren<Collider2D>(true), Is.Not.Null,
                $"'{CleanupSoldierPrefabPath}' must have a Collider2D component.");
        }

        [Test]
        public void BioTitanBoss_TakesWeakPointCriticalDamageFromPlayerShot_AndEntersPhase2EnragedAtHalfHealth()
        {
            GameBootstrap bootstrap = CreateInitializedBootstrap();
            PlayerPresenter player = CreatePlayerPresenter(Vector3.zero);
            BossPresenter boss = CreateBossPresenter(new Vector3(3.5f, 0.4f, 0f));

            player.InitializeCombatLoadout(bootstrap);
            boss.Initialize(bootstrap);

            HealthSnapshot initialSnapshot = bootstrap.HealthService.Read(boss.EntityId);
            Assert.That(initialSnapshot.CurrentHealth, Is.EqualTo(1200), "Bio-Titan Boss should start with 1200 HP.");
            Assert.That(boss.CurrentPhase, Is.EqualTo(1), "Bio-Titan Boss should start in Phase 1.");
            Assert.That(boss.AttackSpeedMultiplier, Is.EqualTo(1.0f).Within(0.001f));

            boss.SetWeakPointExposed(true);
            Assert.That(boss.IsWeakPointExposed, Is.True);
            Physics2D.SyncTransforms();

            // Switch to Slot 2 (Tactical Shotgun) and fire into exposed weak point
            Assert.That(player.SwitchWeaponSlot(2), Is.True);
            FireResult result = player.TryFireWeapon();

            Assert.That(result.Success, Is.True, "Shotgun shot against Bio-Titan Boss must succeed.");
            Assert.That(result.HitResolutions.Count, Is.GreaterThan(0), "Shotgun shot must resolve at least one pellet hit on Boss.");
            Assert.That(
                result.HitResolutions.Any(h => h.Target == boss.EntityId && h.HitZone == HitZone.WeakPoint && h.IsWeakPoint),
                Is.True,
                "Hits against exposed Bio-Titan Boss must resolve with HitZone.WeakPoint.");

            int healthAfterShot = bootstrap.HealthService.Read(boss.EntityId).CurrentHealth;
            Assert.That(healthAfterShot, Is.LessThan(1200), "Bio-Titan Boss HP must decrease from 1200 after weak-point shotgun hit.");

            // Apply additional damage via HealthService to bring Boss HP down to 550 (<= 600 threshold)
            int damageToReach550 = healthAfterShot - 550;
            if (damageToReach550 > 0)
            {
                DamageResult additionalDamageResult = bootstrap.HealthService.ApplyDamage(new DamageRequest(
                    HitResolver.GenerateHitId("boss_phase2_transition"),
                    player.EntityId,
                    boss.EntityId,
                    damageToReach550,
                    staggerAmount: 5.0f,
                    DamageCause.Bullet,
                    canInterrupt: true));

                Assert.That(additionalDamageResult.Accepted, Is.True);
            }

            int enragedHealth = bootstrap.HealthService.Read(boss.EntityId).CurrentHealth;
            Assert.That(enragedHealth, Is.LessThanOrEqualTo(600));
            Assert.That(boss.CurrentPhase, Is.EqualTo(2), "Bio-Titan Boss must transition to Phase 2 (Phase2Enraged) at <= 600 HP.");
            Assert.That(boss.AttackSpeedMultiplier, Is.EqualTo(1.25f).Within(0.001f),
                "Bio-Titan Boss Phase 2 enraged attack speed multiplier must be 1.25x.");
        }

        [Test]
        public void CleanupSoldier_ActivatesLaserSightInAimState_AndStaggersIntoHurtStateWhenShotByShotgun()
        {
            GameBootstrap bootstrap = CreateInitializedBootstrap();
            PlayerPresenter player = CreatePlayerPresenter(Vector3.zero);
            CleanupSoldierPresenter soldier = CreateCleanupSoldierPresenter(new Vector3(5.5f, 0.4f, 0f));

            player.InitializeCombatLoadout(bootstrap);
            soldier.Initialize(bootstrap);

            HealthSnapshot initialSnapshot = bootstrap.HealthService.Read(soldier.EntityId);
            Assert.That(initialSnapshot.CurrentHealth, Is.EqualTo(60), "Cleanup Soldier should start with 60 HP.");

            // Step brain with player at (0,0) -> distance 5.51m is within mid-range (4.5m..7.5m) -> enters Aim state with laser sight active
            soldier.TickBrain(Vector2.zero);
            Assert.That(soldier.CurrentState, Is.EqualTo(CleanupSoldierState.Aim),
                "Cleanup Soldier at mid-range (4.5m..7.5m) must enter Aim state.");
            Assert.That(soldier.IsLaserSightActive, Is.True,
                "Cleanup Soldier must activate laser sight telegraph while in Aim state.");

            // Switch player to Slot 2 (Tactical Shotgun) and shoot the soldier
            Assert.That(player.SwitchWeaponSlot(2), Is.True);
            Physics2D.SyncTransforms();

            FireResult result = player.TryFireWeapon();
            Assert.That(result.Success, Is.True);

            int currentHealth = bootstrap.HealthService.Read(soldier.EntityId).CurrentHealth;
            Assert.That(currentHealth, Is.LessThan(60), "Cleanup Soldier must take damage from Tactical Shotgun.");
            Assert.That(soldier.CurrentState, Is.EqualTo(CleanupSoldierState.Hurt),
                "Cleanup Soldier must stagger into Hurt state when shot by Tactical Shotgun.");
            Assert.That(soldier.IsLaserSightActive, Is.False,
                "Cleanup Soldier laser sight must deactivate when staggered out of Aim state.");
        }

        [Test]
        public void CombatPrototypeScene_ContainsBioTitanBossCleanupSoldiersAndEscalationWavePresenter()
        {
            var scene = EditorSceneManager.OpenScene(CombatPrototypeScenePath, OpenSceneMode.Single);
            Assert.That(scene.IsValid(), Is.True, $"Scene '{CombatPrototypeScenePath}' must be valid.");

            BossPresenter[] bosses = UnityEngine.Object.FindObjectsByType<BossPresenter>();
            Assert.That(bosses.Length, Is.GreaterThanOrEqualTo(1),
                "CombatPrototype scene must contain at least 1 BossPresenter.");

            CleanupSoldierPresenter[] soldiers = UnityEngine.Object.FindObjectsByType<CleanupSoldierPresenter>();
            Assert.That(soldiers.Length, Is.GreaterThanOrEqualTo(2),
                "CombatPrototype scene must contain at least 2 CleanupSoldierPresenter instances.");

            EscalationWavePresenter wavePresenter = UnityEngine.Object.FindAnyObjectByType<EscalationWavePresenter>();
            Assert.That(wavePresenter, Is.Not.Null,
                "CombatPrototype scene must have an EscalationWavePresenter attached.");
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

        private BossPresenter CreateBossPresenter(Vector3 position)
        {
            GameObject bossGo = CreateGameObject("TestBioTitanBoss");
            bossGo.transform.position = position;
            CapsuleCollider2D collider = bossGo.AddComponent<CapsuleCollider2D>();
            collider.size = new Vector2(2.2f, 2.5f);
            collider.isTrigger = false;

            BossPresenter boss = bossGo.AddComponent<BossPresenter>();
            InvokePrivateMethodIfExists(boss, "Awake");
            return boss;
        }

        private CleanupSoldierPresenter CreateCleanupSoldierPresenter(Vector3 position)
        {
            GameObject soldierGo = CreateGameObject("TestCleanupSoldier");
            soldierGo.transform.position = position;
            BoxCollider2D collider = soldierGo.AddComponent<BoxCollider2D>();
            collider.size = new Vector2(0.8f, 0.8f);
            collider.isTrigger = false;

            CleanupSoldierPresenter soldier = soldierGo.AddComponent<CleanupSoldierPresenter>();
            InvokePrivateMethodIfExists(soldier, "Awake");
            return soldier;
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
