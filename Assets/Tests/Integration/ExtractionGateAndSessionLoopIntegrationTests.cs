using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using GameZombie.Domain.Combat;
using GameZombie.Domain.Environment;
using GameZombie.Domain.Health;
using GameZombie.Presentation;
using EntityId = GameZombie.Domain.Health.EntityId;

namespace GameZombie.Tests.Integration
{
    [TestFixture]
    public sealed class ExtractionGateAndSessionLoopIntegrationTests
    {
        private const string FinalEscapeGateSpritesheetPath = "Assets/Art/Environment/final_escape_gate_ui_spritesheet.png";
        private const string ExtractionGatePrefabPath = "Assets/Prefabs/Environment/Prop_Extraction_Gate.prefab";
        private const string CombatPrototypeScenePath = "Assets/Scenes/CombatPrototype.unity";

        private static readonly string[] ExpectedSpritesheetNames =
        {
            "Extraction_Gate_Locked",
            "Extraction_Gate_Unlocked",
            "Keycard_Zone_Escape",
            "Objective_Banner_Frame",
            "Icon_Lock_Closed",
            "Icon_Lock_Open",
            "Badge_Victory_Extraction",
            "Badge_Defeat_Skull"
        };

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
        public void FinalEscapeGateSpritesheet_AndExtractionGatePrefab_AreSlicedAt16PpuAndValid()
        {
            TextureImporter importer = AssetImporter.GetAtPath(FinalEscapeGateSpritesheetPath) as TextureImporter;
            Assert.That(importer, Is.Not.Null, $"TextureImporter must exist at '{FinalEscapeGateSpritesheetPath}'.");
            Assert.That(importer.spriteImportMode, Is.EqualTo(SpriteImportMode.Multiple),
                $"Spritesheet '{FinalEscapeGateSpritesheetPath}' must use SpriteImportMode.Multiple.");
            Assert.That(importer.spritePixelsPerUnit, Is.EqualTo(16f),
                $"Spritesheet '{FinalEscapeGateSpritesheetPath}' must have spritePixelsPerUnit == 16.");

            Sprite[] sprites = AssetDatabase.LoadAllAssetsAtPath(FinalEscapeGateSpritesheetPath).OfType<Sprite>().ToArray();
            Assert.That(sprites.Length, Is.EqualTo(8),
                $"Spritesheet '{FinalEscapeGateSpritesheetPath}' must be sliced into 8 sprites.");

            foreach (Sprite sprite in sprites)
            {
                Assert.That(sprite, Is.Not.Null);
                Assert.That(sprite.pixelsPerUnit, Is.EqualTo(16f),
                    $"Sprite '{sprite.name}' must use 16 PPU.");
            }

            foreach (string expectedName in ExpectedSpritesheetNames)
            {
                Assert.That(sprites.Any(s => s.name == expectedName), Is.True,
                    $"Sliced spritesheet '{FinalEscapeGateSpritesheetPath}' must contain sprite '{expectedName}'.");
            }

            GameObject gatePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ExtractionGatePrefabPath);
            Assert.That(gatePrefab, Is.Not.Null, $"Extraction Gate prefab must exist at '{ExtractionGatePrefabPath}'.");

            ExtractionGatePresenter gatePresenter = gatePrefab.GetComponentInChildren<ExtractionGatePresenter>(true);
            Assert.That(gatePresenter, Is.Not.Null, $"'{ExtractionGatePrefabPath}' must have an ExtractionGatePresenter component.");

            SpriteRenderer spriteRenderer = gatePrefab.GetComponentInChildren<SpriteRenderer>(true);
            Assert.That(spriteRenderer, Is.Not.Null, $"'{ExtractionGatePrefabPath}' must have a SpriteRenderer component.");
            Assert.That(spriteRenderer.sprite, Is.Not.Null, $"'{ExtractionGatePrefabPath}' SpriteRenderer must have a non-null sprite assigned.");

            Collider2D collider2D = gatePrefab.GetComponentInChildren<Collider2D>(true);
            Assert.That(collider2D, Is.Not.Null, $"'{ExtractionGatePrefabPath}' must have a Collider2D component.");
        }

        [Test]
        public void VictoryExtractionLoop_KillingBioTitanBoss_DropsZoneEscapeKey_UnlocksExitGate_AndDisplaysVictoryScreen()
        {
            GameBootstrap bootstrap = CreateInitializedBootstrap();
            PlayerPresenter player = CreatePlayerPresenter(new Vector3(300f, 300f, 0f));
            BossPresenter boss = CreateBossPresenter(new Vector3(305f, 300f, 0f));
            ExtractionGatePresenter gate = CreateExtractionGatePresenter(new Vector3(301f, 300f, 0f));

            GameObject hudGo = CreateGameObject("HUD_TestVictoryCanvas");
            HudPresenter hud = hudGo.AddComponent<HudPresenter>();
            hud.SetPlayerPresenter(player);
            hud.SetBossPresenter(boss);

            Text objectiveText = CreateUiText("Objective_Status_Text", hudGo.transform);
            GameObject overlayPanel = CreateGameObject("Center_SessionOutcomeOverlay");
            overlayPanel.transform.SetParent(hudGo.transform, false);
            overlayPanel.SetActive(false);

            Text titleText = CreateUiText("Outcome_Title_Text", overlayPanel.transform);
            Text subtitleText = CreateUiText("Outcome_Subtitle_Text", overlayPanel.transform);
            Image badgeImage = CreateUiImage("Outcome_Badge_Image", overlayPanel.transform);
            Sprite victorySprite = CreateDummySprite("Badge_Victory_Extraction");
            Sprite defeatSprite = CreateDummySprite("Badge_Defeat_Skull");

            hud.ConfigureSessionOutcomeBindings(
                objectiveText,
                overlayPanel,
                titleText,
                subtitleText,
                badgeImage,
                victorySprite,
                defeatSprite);

            player.InitializeCombatLoadout(bootstrap);
            boss.Initialize(bootstrap);
            Physics2D.SyncTransforms();

            // 1. Interacting with the gate BEFORE killing the Boss must fail with MissingEscapeKey
            GateInteractionResult lockedResult = player.TryInteractWithNearbyExtractionGate();
            Assert.That(lockedResult.Success, Is.False,
                "Interacting with Extraction Gate before defeating Boss must fail.");
            Assert.That(lockedResult.RejectionReason, Is.EqualTo(GateInteractionRejection.MissingEscapeKey));
            Assert.That(gate.GateState, Is.EqualTo(ExtractionGateState.Locked));
            Assert.That(overlayPanel.activeSelf, Is.False);

            // 2. Deal lethal damage (1200) to the Bio-Titan Boss
            DamageResult lethalDamage = bootstrap.HealthService.ApplyDamage(new DamageRequest(
                HitResolver.GenerateHitId("test_kill_biotitan_1200"),
                player.EntityId,
                boss.EntityId,
                amount: 1200,
                staggerAmount: 25f,
                DamageCause.Bullet,
                canInterrupt: true));
            Assert.That(lethalDamage.Accepted, Is.True);

            // 3. Verify Boss dropped key.zone_escape into player inventory
            Assert.That(
                bootstrap.InventoryService.GetTotalAmount(ExtractionAndSessionLoopLogic.ZoneEscapeKeyId),
                Is.EqualTo(1),
                "Defeating the Bio-Titan Boss must automatically grant 1 'key.zone_escape' to InventoryService.");

            hud.RefreshNow();
            Assert.That(objectiveText.text, Does.Contain("key.zone_escape"));

            // 4. Interact with the Extraction Gate now that player holds key.zone_escape
            GateInteractionResult extractResult = player.TryInteractWithNearbyExtractionGate();
            hud.RefreshNow();

            Assert.That(extractResult.Success, Is.True,
                "Interacting with Extraction Gate while holding 'key.zone_escape' must unlock and extract.");
            Assert.That(gate.GateState, Is.EqualTo(ExtractionGateState.Extracted));
            Assert.That(bootstrap.ExtractionSessionService.SessionOutcome, Is.EqualTo(GameSessionOutcome.Victory));
            Assert.That(overlayPanel.activeSelf, Is.True,
                "Victory outcome overlay panel must become active upon extraction.");
            Assert.That(titleText.text, Is.EqualTo("VICTORY — EXTRACTION COMPLETE"));
            Assert.That(subtitleText.text, Does.Contain("[R]"));
        }

        [Test]
        public void DefeatAndRestartLoop_PlayerDeath_DisplaysYouDiedOutpostOverrun_AndHotkeyRRestartsSession()
        {
            GameBootstrap bootstrap = CreateInitializedBootstrap();
            PlayerPresenter player = CreatePlayerPresenter(new Vector3(400f, 400f, 0f));

            GameObject hudGo = CreateGameObject("HUD_TestDefeatCanvas");
            HudPresenter hud = hudGo.AddComponent<HudPresenter>();
            hud.SetPlayerPresenter(player);

            Text objectiveText = CreateUiText("Objective_Status_Text", hudGo.transform);
            GameObject overlayPanel = CreateGameObject("Center_SessionOutcomeOverlay");
            overlayPanel.transform.SetParent(hudGo.transform, false);
            overlayPanel.SetActive(false);

            Text titleText = CreateUiText("Outcome_Title_Text", overlayPanel.transform);
            Text subtitleText = CreateUiText("Outcome_Subtitle_Text", overlayPanel.transform);
            Image badgeImage = CreateUiImage("Outcome_Badge_Image", overlayPanel.transform);
            Sprite victorySprite = CreateDummySprite("Badge_Victory_Extraction");
            Sprite defeatSprite = CreateDummySprite("Badge_Defeat_Skull");

            hud.ConfigureSessionOutcomeBindings(
                objectiveText,
                overlayPanel,
                titleText,
                subtitleText,
                badgeImage,
                victorySprite,
                defeatSprite);

            player.InitializeCombatLoadout(bootstrap);

            // 1. Apply lethal damage (100) to player
            DamageResult lethalPlayerDamage = bootstrap.HealthService.ApplyDamage(new DamageRequest(
                HitResolver.GenerateHitId("test_kill_player_100"),
                new EntityId("boss.biotitan.01"),
                player.EntityId,
                amount: 100,
                staggerAmount: 10f,
                DamageCause.Melee,
                canInterrupt: true));
            Assert.That(lethalPlayerDamage.Accepted, Is.True);

            hud.RefreshNow();

            Assert.That(bootstrap.ExtractionSessionService.SessionOutcome, Is.EqualTo(GameSessionOutcome.Defeat));
            Assert.That(overlayPanel.activeSelf, Is.True,
                "Defeat outcome overlay panel must become active when player dies.");
            Assert.That(titleText.text, Is.EqualTo("YOU DIED — OUTPOST OVERRUN"));
            Assert.That(subtitleText.text, Does.Contain("[R]"));

            // 2. Restart session via [R] handler
            bool restarted = player.TryRestartSessionIfEnded();
            hud.RefreshNow();

            Assert.That(restarted, Is.True, "TryRestartSessionIfEnded must succeed when session has ended in Defeat.");
            Assert.That(bootstrap.ExtractionSessionService.SessionOutcome, Is.EqualTo(GameSessionOutcome.InProgress));
            Assert.That(overlayPanel.activeSelf, Is.False,
                "Outcome overlay panel must hide after session restart.");
            Assert.That(bootstrap.HealthService.Read(player.EntityId).CurrentHealth, Is.EqualTo(100),
                "Player health must be restored to 100 after restarting session.");
        }

        [Test]
        public void CombatPrototypeScene_ContainsExtractionGateAndSessionOutcomeHudOverlay()
        {
            var scene = EditorSceneManager.OpenScene(CombatPrototypeScenePath, OpenSceneMode.Single);
            Assert.That(scene.IsValid(), Is.True, $"Scene '{CombatPrototypeScenePath}' must be valid.");

            ExtractionGatePresenter gatePresenter = UnityEngine.Object.FindAnyObjectByType<ExtractionGatePresenter>();
            Assert.That(gatePresenter, Is.Not.Null,
                "ExtractionGatePresenter must exist in CombatPrototype scene.");

            GameObject hudCanvasObj = GameObject.Find("HUD_Canvas");
            Assert.That(hudCanvasObj, Is.Not.Null, "HUD_Canvas must exist in CombatPrototype scene.");

            Transform[] descendants = hudCanvasObj.GetComponentsInChildren<Transform>(true);
            string[] expectedNodeNames =
            {
                "Objective_Status_Text",
                "Center_SessionOutcomeOverlay",
                "Outcome_Title_Text",
                "Outcome_Subtitle_Text"
            };

            foreach (string nodeName in expectedNodeNames)
            {
                Transform node = descendants.FirstOrDefault(t => t.name == nodeName);
                Assert.That(node, Is.Not.Null, $"HUD_Canvas must contain '{nodeName}'.");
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

        private ExtractionGatePresenter CreateExtractionGatePresenter(Vector3 position)
        {
            GameObject gateGo = CreateGameObject("TestExtractionGate");
            gateGo.transform.position = position;
            SpriteRenderer sr = gateGo.AddComponent<SpriteRenderer>();
            BoxCollider2D collider = gateGo.AddComponent<BoxCollider2D>();
            collider.size = new Vector2(2.0f, 1.5f);
            collider.isTrigger = false;

            Sprite lockedSprite = CreateDummySprite("Extraction_Gate_Locked");
            Sprite unlockedSprite = CreateDummySprite("Extraction_Gate_Unlocked");
            sr.sprite = lockedSprite;

            ExtractionGatePresenter gate = gateGo.AddComponent<ExtractionGatePresenter>();
            InvokePrivateMethodIfExists(gate, "Awake");
            gate.ConfigureSprites(lockedSprite, unlockedSprite);
            return gate;
        }

        private GameObject CreateGameObject(string name)
        {
            GameObject go = new GameObject(name);
            _createdObjects.Add(go);
            return go;
        }

        private Image CreateUiImage(string name, Transform parent)
        {
            GameObject go = CreateGameObject(name);
            go.transform.SetParent(parent, false);
            return go.AddComponent<Image>();
        }

        private Text CreateUiText(string name, Transform parent)
        {
            GameObject go = CreateGameObject(name);
            go.transform.SetParent(parent, false);
            return go.AddComponent<Text>();
        }

        private Sprite CreateDummySprite(string name)
        {
            Texture2D texture = new Texture2D(16, 16, TextureFormat.RGBA32, false);
            texture.name = name + "_Tex";
            _createdObjects.Add(texture);

            Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, 16f, 16f), new Vector2(0.5f, 0.5f), 16f);
            sprite.name = name;
            _createdObjects.Add(sprite);
            return sprite;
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
