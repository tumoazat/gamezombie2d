using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using GameZombie.Domain.AI;
using GameZombie.Domain.Environment;
using GameZombie.Domain.Health;
using GameZombie.Presentation;
using EntityId = GameZombie.Domain.Health.EntityId;

namespace GameZombie.Tests.Integration
{
    [TestFixture]
    public sealed class Phase4MutantsAndHazardsIntegrationTests
    {
        private const string MutatedZombiesSpritesheetPath = "Assets/Art/Characters/Zombies/phase4_mutated_zombies_spritesheet.png";
        private const string HazardsSpritesheetPath = "Assets/Art/VFX/phase4_hazards_spritesheet.png";
        private const string AcidSpitterPrefabPath = "Assets/Prefabs/Zombie_AcidSpitter.prefab";
        private const string ArmoredJuggernautPrefabPath = "Assets/Prefabs/Zombie_ArmoredJuggernaut.prefab";
        private const string HazardAcidPoolPrefabPath = "Assets/Prefabs/Environment/Prop_Hazard_AcidPool.prefab";
        private const string HazardFirePoolPrefabPath = "Assets/Prefabs/Environment/Prop_Hazard_FirePool.prefab";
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
        public void Phase4MutatedZombiesAndHazardsSpritesheets_AndPrefabs_AreSlicedAt16PpuAndValid()
        {
            // 1. Verify Phase 4 mutated zombies spritesheet is sliced into 12 sprites at 16 PPU (SpriteImportMode.Multiple)
            VerifySlicedSpritesheet(MutatedZombiesSpritesheetPath, expectedSpriteCount: 12, expectedPpu: 16f);

            // 2. Verify Phase 4 hazards spritesheet is sliced into 8 sprites at 16 PPU (SpriteImportMode.Multiple)
            VerifySlicedSpritesheet(HazardsSpritesheetPath, expectedSpriteCount: 8, expectedPpu: 16f);

            // 3. Verify Zombie_AcidSpitter.prefab and Zombie_ArmoredJuggernaut.prefab exist and have required components
            VerifyMutatedZombiePrefab(AcidSpitterPrefabPath, ZombieType.AcidSpitter);
            VerifyMutatedZombiePrefab(ArmoredJuggernautPrefabPath, ZombieType.ArmoredJuggernaut);

            // 4. Verify Prop_Hazard_AcidPool.prefab and Prop_Hazard_FirePool.prefab exist and have required trigger components
            VerifyHazardZonePrefab(HazardAcidPoolPrefabPath, HazardZoneType.AcidPool);
            VerifyHazardZonePrefab(HazardFirePoolPrefabPath, HazardZoneType.FirePool);
        }

        [Test]
        public void MutatedZombies_AcidSpitterAttacksFromRange_AndArmoredJuggernautHas140Hp()
        {
            GameBootstrap bootstrap = CreateInitializedBootstrap();
            Vector3 playerPos = new Vector3(100f, 100f, 0f);
            PlayerPresenter player = CreatePlayerPresenter(playerPos);
            ZombiePresenter spitter = CreateZombiePresenter("TestAcidSpitter", new Vector3(104.5f, 100f, 0f));
            ZombiePresenter juggernaut = CreateZombiePresenter("TestArmoredJuggernaut", new Vector3(103f, 100.4f, 0f));

            player.InitializeCombatLoadout(bootstrap);
            spitter.Initialize(bootstrap, ZombieType.AcidSpitter, "zombie.acid_spitter.test");
            juggernaut.Initialize(bootstrap, ZombieType.ArmoredJuggernaut, "zombie.juggernaut.test");

            // Verify domain role configs and registered max health values
            Assert.That(spitter.Type, Is.EqualTo(ZombieType.AcidSpitter));
            Assert.That(spitter.RoleConfig.IsRangedAcidSpitter, Is.True);
            Assert.That(spitter.RoleConfig.AttackRange, Is.EqualTo(5.5f).Within(0.001f));
            Assert.That(spitter.RoleConfig.AttackDamage, Is.EqualTo(18f).Within(0.001f));

            Assert.That(juggernaut.Type, Is.EqualTo(ZombieType.ArmoredJuggernaut));
            Assert.That(juggernaut.RoleConfig.ArmorDamageMultiplier, Is.EqualTo(0.6f).Within(0.001f));

            HealthSnapshot spitterHealth = bootstrap.HealthService.Read(spitter.EntityId);
            Assert.That(spitterHealth.MaxHealth, Is.EqualTo(45), "AcidSpitter must register with 45 MaxHealth.");
            Assert.That(spitterHealth.CurrentHealth, Is.EqualTo(45));

            HealthSnapshot juggernautHealth = bootstrap.HealthService.Read(juggernaut.EntityId);
            Assert.That(juggernautHealth.MaxHealth, Is.EqualTo(140), "ArmoredJuggernaut must register with 140 MaxHealth.");
            Assert.That(juggernautHealth.CurrentHealth, Is.EqualTo(140));

            Assert.That(bootstrap.HealthService.Read(player.EntityId).CurrentHealth, Is.EqualTo(100));

            // Inject deterministic AI clock for EditMode brain stepping across Alert -> Chase -> Telegraph -> Active
            DeterministicAiClock aiClock = new DeterministicAiClock(initialNow: 1.0f, deltaTime: 0.2f);
            InjectBrainClock(spitter.Brain, aiClock);

            List<ZombieBehaviorState> visitedStates = new List<ZombieBehaviorState>();
            spitter.Brain.OnStateChanged += state => visitedStates.Add(state);

            Vector2 playerPos2D = new Vector2(playerPos.x, playerPos.y);
            for (int step = 0; step < 12; step++)
            {
                aiClock.Advance(0.2f);
                spitter.TickBrain(playerPos2D, playerVisible: true);

                if (bootstrap.HealthService.Read(player.EntityId).CurrentHealth < 100)
                {
                    break;
                }
            }

            Assert.That(visitedStates, Contains.Item(ZombieBehaviorState.Alert),
                "AcidSpitter brain must transition through Alert state.");
            Assert.That(visitedStates, Contains.Item(ZombieBehaviorState.Chase),
                "AcidSpitter brain must transition through Chase state.");
            Assert.That(visitedStates, Contains.Item(ZombieBehaviorState.Telegraph),
                "AcidSpitter brain must transition through Telegraph state at 4.5m range (<= 5.5m).");
            Assert.That(visitedStates, Contains.Item(ZombieBehaviorState.Active),
                "AcidSpitter brain must transition into Active state to land its ranged acid attack.");

            int playerHealthAfterSpit = bootstrap.HealthService.Read(player.EntityId).CurrentHealth;
            Assert.That(playerHealthAfterSpit, Is.EqualTo(82),
                "AcidSpitter ranged attack at 4.5m distance must reduce Player HP from 100 to 82 (-18 damage).");
        }

        [Test]
        public void HazardZonePresenter_DealsPeriodicHazardDamageOnOverlap_AndRespectsDodgeImmunity()
        {
            GameBootstrap bootstrap = CreateInitializedBootstrap();
            Vector3 hazardPosition = new Vector3(200f, 200f, 0f);
            PlayerPresenter player = CreatePlayerPresenter(hazardPosition);
            HazardZonePresenter hazard = CreateHazardZonePresenter("TestAcidHazardZone", hazardPosition);

            player.InitializeCombatLoadout(bootstrap);
            hazard.Configure("hazard.acid.test", HazardZoneType.AcidPool, damagePerTick: 12, tickInterval: 0.75f, radius: 1.4f);
            hazard.Initialize(bootstrap);
            Physics2D.SyncTransforms();

            Assert.That(bootstrap.HealthService.Read(player.EntityId).CurrentHealth, Is.EqualTo(100));

            // 1. First overlap tick at t = 1.0s deals 12 hazard damage (100 -> 88 HP)
            int hitCount = hazard.StepHazardOverlap(currentTime: 1.0f);
            Assert.That(hitCount, Is.EqualTo(1), "First hazard overlap tick must damage 1 overlapping actor (Player).");
            Assert.That(bootstrap.HealthService.Read(player.EntityId).CurrentHealth, Is.EqualTo(88),
                "Player HP must decrease from 100 to 88 after 12 acid pool hazard damage.");

            // 2. Overlap tick at t = 1.3s (before 0.75s interval expires) must be rejected by tick cooldown
            int cooldownHitCount = hazard.StepHazardOverlap(currentTime: 1.3f);
            Assert.That(cooldownHitCount, Is.EqualTo(0),
                "Hazard overlap before 0.75s tick interval expires must deal 0 hits.");
            Assert.That(bootstrap.HealthService.Read(player.EntityId).CurrentHealth, Is.EqualTo(88),
                "Player HP must remain 88 during hazard tick cooldown.");

            // 3. Grant dodge immunity and verify hazard tick at t = 2.5s is rejected
            bool immunityGranted = bootstrap.HealthService.TryBeginImmunity(
                player.EntityId,
                new ImmunityRequest(5.0f, ImmunityReason.Dodge));
            Assert.That(immunityGranted, Is.True, "Granting Dodge immunity to player must succeed.");
            Assert.That(bootstrap.HealthService.Read(player.EntityId).IsImmune, Is.True);

            DamageResult dodgeRes = hazard.StepHazardOnTarget(player.EntityId, currentTime: 2.5f);
            Assert.That(dodgeRes.Accepted, Is.False,
                "Hazard tick against dodging/immune player must be rejected.");
            Assert.That(dodgeRes.RejectionReason, Is.EqualTo(DamageRejectionReason.Immune));
            Assert.That(bootstrap.HealthService.Read(player.EntityId).CurrentHealth, Is.EqualTo(88),
                "Player HP must remain 88 while Dodge immunity is active.");
        }

        [Test]
        public void CombatPrototypeScene_ContainsAcidSpitterArmoredJuggernautAndFloorHazardZones()
        {
            var scene = EditorSceneManager.OpenScene(CombatPrototypeScenePath, OpenSceneMode.Single);
            Assert.That(scene.IsValid(), Is.True, $"Scene '{CombatPrototypeScenePath}' must be valid.");

            ZombiePresenter[] zombies = UnityEngine.Object.FindObjectsByType<ZombiePresenter>();
            Assert.That(
                zombies.Any(z => z != null && z.Type == ZombieType.AcidSpitter),
                Is.True,
                "CombatPrototype scene must contain at least 1 ZombiePresenter with Type == ZombieType.AcidSpitter.");
            Assert.That(
                zombies.Any(z => z != null && z.Type == ZombieType.ArmoredJuggernaut),
                Is.True,
                "CombatPrototype scene must contain at least 1 ZombiePresenter with Type == ZombieType.ArmoredJuggernaut.");

            HazardZonePresenter[] hazardZones = UnityEngine.Object.FindObjectsByType<HazardZonePresenter>();
            Assert.That(
                hazardZones.Length,
                Is.GreaterThanOrEqualTo(2),
                "CombatPrototype scene must contain at least 2 HazardZonePresenter instances.");
            Assert.That(
                hazardZones.Any(h => h != null && h.HazardType == HazardZoneType.AcidPool),
                Is.True,
                "CombatPrototype scene must contain at least 1 AcidPool HazardZonePresenter.");
            Assert.That(
                hazardZones.Any(h => h != null && h.HazardType == HazardZoneType.FirePool),
                Is.True,
                "CombatPrototype scene must contain at least 1 FirePool HazardZonePresenter.");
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

        private static void VerifyMutatedZombiePrefab(string prefabPath, ZombieType expectedType)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            Assert.That(prefab, Is.Not.Null, $"Mutated zombie prefab must exist at '{prefabPath}'.");

            ZombiePresenter presenter = prefab.GetComponentInChildren<ZombiePresenter>(true);
            Assert.That(presenter, Is.Not.Null, $"'{prefabPath}' must have a ZombiePresenter component.");
            Assert.That(presenter.Type, Is.EqualTo(expectedType),
                $"'{prefabPath}' ZombiePresenter.Type must be {expectedType}.");

            SpriteRenderer spriteRenderer = prefab.GetComponentInChildren<SpriteRenderer>(true);
            Assert.That(spriteRenderer, Is.Not.Null, $"'{prefabPath}' must have a SpriteRenderer component.");

            Animator animator = prefab.GetComponentInChildren<Animator>(true);
            Assert.That(animator, Is.Not.Null, $"'{prefabPath}' must have an Animator component.");

            Collider2D collider = prefab.GetComponentInChildren<Collider2D>(true);
            Assert.That(collider, Is.Not.Null, $"'{prefabPath}' must have a Collider2D component.");
        }

        private static void VerifyHazardZonePrefab(string prefabPath, HazardZoneType expectedHazardType)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            Assert.That(prefab, Is.Not.Null, $"Hazard zone prefab must exist at '{prefabPath}'.");

            HazardZonePresenter presenter = prefab.GetComponentInChildren<HazardZonePresenter>(true);
            Assert.That(presenter, Is.Not.Null, $"'{prefabPath}' must have a HazardZonePresenter component.");
            Assert.That(presenter.HazardType, Is.EqualTo(expectedHazardType),
                $"'{prefabPath}' HazardZonePresenter.HazardType must be {expectedHazardType}.");

            SpriteRenderer spriteRenderer = prefab.GetComponentInChildren<SpriteRenderer>(true);
            Assert.That(spriteRenderer, Is.Not.Null, $"'{prefabPath}' must have a SpriteRenderer component.");

            Collider2D collider = prefab.GetComponentInChildren<Collider2D>(true);
            Assert.That(collider, Is.Not.Null, $"'{prefabPath}' must have a Collider2D component.");
            Assert.That(collider.isTrigger, Is.True, $"'{prefabPath}' Collider2D must have isTrigger == true.");
        }

        private static void InjectBrainClock(ZombieBrain brain, IAiClock clock)
        {
            FieldInfo clockField = typeof(ZombieBrain).GetField(
                "_clock",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(clockField, Is.Not.Null, "Expected private '_clock' field on ZombieBrain.");
            clockField.SetValue(brain, clock);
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

        private ZombiePresenter CreateZombiePresenter(string name, Vector3 position)
        {
            GameObject zombieGo = CreateGameObject(name);
            zombieGo.transform.position = position;
            BoxCollider2D collider = zombieGo.AddComponent<BoxCollider2D>();
            collider.size = new Vector2(0.9f, 0.9f);
            collider.isTrigger = false;

            ZombiePresenter zombie = zombieGo.AddComponent<ZombiePresenter>();
            InvokePrivateMethodIfExists(zombie, "Awake");
            return zombie;
        }

        private HazardZonePresenter CreateHazardZonePresenter(string name, Vector3 position)
        {
            GameObject hazardGo = CreateGameObject(name);
            hazardGo.transform.position = position;
            CircleCollider2D trigger = hazardGo.AddComponent<CircleCollider2D>();
            trigger.isTrigger = true;
            trigger.radius = 1.4f;

            HazardZonePresenter hazard = hazardGo.AddComponent<HazardZonePresenter>();
            InvokePrivateMethodIfExists(hazard, "Awake");
            return hazard;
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

        private sealed class DeterministicAiClock : IAiClock
        {
            public DeterministicAiClock(float initialNow, float deltaTime)
            {
                Now = initialNow;
                DeltaTime = deltaTime;
            }

            public float Now { get; private set; }
            public float DeltaTime { get; private set; }

            public void Advance(float dt)
            {
                DeltaTime = dt;
                Now += dt;
            }
        }
    }
}
