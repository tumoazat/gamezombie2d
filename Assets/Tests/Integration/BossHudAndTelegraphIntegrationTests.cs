using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using GameZombie.Domain.AI;
using GameZombie.Domain.Combat;
using GameZombie.Domain.Health;
using GameZombie.Presentation;
using EntityId = GameZombie.Domain.Health.EntityId;

namespace GameZombie.Tests.Integration
{
    [TestFixture]
    public sealed class BossHudAndTelegraphIntegrationTests
    {
        private const string BossTelegraphHudSpritesheetPath = "Assets/Art/VFX/boss_telegraph_hud_spritesheet.png";
        private const string BossPrefabPath = "Assets/Prefabs/Boss_BioTitan.prefab";
        private const string CombatPrototypeScenePath = "Assets/Scenes/CombatPrototype.unity";

        private static readonly string[] ExpectedSpritesheetNames =
        {
            "Telegraph_Circle_GroundSlam",
            "Telegraph_Cone_ArmSweep",
            "Telegraph_WeakPoint_Marker",
            "Telegraph_Shockwave_Ring",
            "Boss_HUD_Frame",
            "Boss_HUD_Fill",
            "Boss_HUD_Phase2_Badge",
            "Boss_HUD_WeakPoint_Icon"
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
        public void BossTelegraphAndHudSpritesheet_IsSlicedInto8SpritesAt16Ppu()
        {
            TextureImporter importer = AssetImporter.GetAtPath(BossTelegraphHudSpritesheetPath) as TextureImporter;
            Assert.That(importer, Is.Not.Null, $"TextureImporter must exist at '{BossTelegraphHudSpritesheetPath}'.");
            Assert.That(importer.spriteImportMode, Is.EqualTo(SpriteImportMode.Multiple),
                $"Spritesheet '{BossTelegraphHudSpritesheetPath}' must use SpriteImportMode.Multiple.");
            Assert.That(importer.spritePixelsPerUnit, Is.EqualTo(16f),
                $"Spritesheet '{BossTelegraphHudSpritesheetPath}' must have spritePixelsPerUnit == 16.");

            Sprite[] sprites = AssetDatabase.LoadAllAssetsAtPath(BossTelegraphHudSpritesheetPath).OfType<Sprite>().ToArray();
            Assert.That(sprites.Length, Is.EqualTo(8),
                $"Spritesheet '{BossTelegraphHudSpritesheetPath}' must be sliced into 8 sprites.");

            foreach (Sprite sprite in sprites)
            {
                Assert.That(sprite, Is.Not.Null);
                Assert.That(sprite.pixelsPerUnit, Is.EqualTo(16f),
                    $"Sprite '{sprite.name}' must use 16 PPU.");
            }

            foreach (string expectedName in ExpectedSpritesheetNames)
            {
                Assert.That(sprites.Any(s => s.name == expectedName), Is.True,
                    $"Sliced spritesheet '{BossTelegraphHudSpritesheetPath}' must contain sprite '{expectedName}'.");
            }

            GameObject bossPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefabPath);
            Assert.That(bossPrefab, Is.Not.Null, $"Boss prefab must exist at '{BossPrefabPath}'.");

            BossPresenter bossPresenter = bossPrefab.GetComponentInChildren<BossPresenter>(true);
            Assert.That(bossPresenter, Is.Not.Null, $"'{BossPrefabPath}' must have a BossPresenter component.");
            Assert.That(bossPresenter.GroundSlamTelegraphSprite, Is.Not.Null,
                $"'{BossPrefabPath}' BossPresenter must have GroundSlamTelegraphSprite assigned.");
            Assert.That(bossPresenter.ArmSweepTelegraphSprite, Is.Not.Null,
                $"'{BossPrefabPath}' BossPresenter must have ArmSweepTelegraphSprite assigned.");
        }

        [Test]
        public void BossPresenter_RendersGroundTelegraphIndicatorOnTelegraphSortingLayer_DuringGroundSlamAndArmSweep()
        {
            GameBootstrap bootstrap = CreateInitializedBootstrap();
            BossPresenter boss = CreateBossPresenter(new Vector3(4f, 2f, 0f));

            Sprite groundSlamSprite = CreateDummySprite("Dummy_Telegraph_GroundSlam");
            Sprite armSweepSprite = CreateDummySprite("Dummy_Telegraph_ArmSweep");

            boss.ConfigureTelegraphSprites(groundSlamSprite, armSweepSprite);
            boss.Initialize(bootstrap);

            Assert.That(boss.TelegraphRenderer, Is.Not.Null,
                "BossPresenter must initialize a TelegraphRenderer child SpriteRenderer.");
            Assert.That(boss.TelegraphRenderer.enabled, Is.False,
                "TelegraphRenderer must be disabled initially when Boss is not telegraphing.");

            // 1. Force GroundSlam telegraph
            boss.ForceStartTelegraph(BossAttackType.GroundSlam);

            Assert.That(boss.IsTelegraphing, Is.True, "Boss must be in telegraphing state during GroundSlam.");
            Assert.That(boss.CurrentAttack, Is.EqualTo(BossAttackType.GroundSlam));
            Assert.That(boss.TelegraphRenderer.enabled, Is.True,
                "TelegraphRenderer must be enabled during GroundSlam telegraph.");
            Assert.That(boss.TelegraphRenderer.sortingLayerName, Is.EqualTo("Telegraph"),
                "TelegraphRenderer must render on the 'Telegraph' sorting layer.");
            Assert.That(boss.TelegraphRenderer.sprite, Is.EqualTo(groundSlamSprite),
                "TelegraphRenderer must display the GroundSlam telegraph sprite.");
            Assert.That(boss.TelegraphRadius, Is.GreaterThan(0f));

            // 2. Force ArmSweep telegraph
            boss.ForceStartTelegraph(BossAttackType.ArmSweep);

            Assert.That(boss.IsTelegraphing, Is.True, "Boss must be in telegraphing state during ArmSweep.");
            Assert.That(boss.CurrentAttack, Is.EqualTo(BossAttackType.ArmSweep));
            Assert.That(boss.TelegraphRenderer.enabled, Is.True,
                "TelegraphRenderer must remain enabled during ArmSweep telegraph.");
            Assert.That(boss.TelegraphRenderer.sortingLayerName, Is.EqualTo("Telegraph"));
            Assert.That(boss.TelegraphRenderer.sprite, Is.EqualTo(armSweepSprite),
                "TelegraphRenderer must display the ArmSweep telegraph sprite.");
        }

        [Test]
        public void HudPresenter_UpdatesBossHealthBarPhase2EnragedAndWeakPointBadges_InRealTime()
        {
            GameBootstrap bootstrap = CreateInitializedBootstrap();
            BossPresenter boss = CreateBossPresenter(new Vector3(0f, 3.2f, 0f));
            boss.Initialize(bootstrap);

            GameObject hudGo = CreateGameObject("HUD_TestBossCanvas");
            HudPresenter hud = hudGo.AddComponent<HudPresenter>();

            GameObject bossPanel = CreateGameObject("TopCenter_BossHealthPanel");
            bossPanel.transform.SetParent(hudGo.transform, false);

            Image fillImage = CreateUiImage("Boss_Health_Fill", bossPanel.transform);
            Text titleText = CreateUiText("Boss_Title_Text", bossPanel.transform);
            Text healthText = CreateUiText("Boss_Health_Text", bossPanel.transform);
            Image phase2Badge = CreateUiImage("Boss_Phase2_Badge", bossPanel.transform);
            Image weakPointBadge = CreateUiImage("Boss_WeakPoint_Badge", bossPanel.transform);

            hud.SetBossPresenter(boss);
            hud.ConfigureBossHudBindings(bossPanel, fillImage, titleText, healthText, phase2Badge, weakPointBadge);
            hud.RefreshNow();

            // 1. Initial Phase 1 state (1200 / 1200 HP)
            Assert.That(fillImage.fillAmount, Is.EqualTo(1.0f).Within(0.001f));
            Assert.That(healthText.text, Is.EqualTo("1200 / 1200"));
            Assert.That(titleText.text, Does.Contain("PHASE 1"));
            Assert.That(phase2Badge.rectTransform.localScale.x, Is.EqualTo(1.0f).Within(0.001f));
            Assert.That(weakPointBadge.rectTransform.localScale.x, Is.EqualTo(1.0f).Within(0.001f));

            // 2. Expose WeakPoint -> verify WeakPoint status text and badge highlight scale
            boss.SetWeakPointExposed(true);
            hud.RefreshNow();

            Assert.That(titleText.text, Does.Contain("WEAKPOINT EXPOSED"));
            Assert.That(weakPointBadge.rectTransform.localScale.x, Is.GreaterThan(1.05f),
                "WeakPoint badge scale must pulse/highlight (> 1.05f) when Boss weak point is exposed.");

            // 3. Apply 700 damage (1200 -> 500 HP, <= 600 threshold) -> triggers Phase 2 Enraged
            DamageResult damageResult = bootstrap.HealthService.ApplyDamage(new DamageRequest(
                HitResolver.GenerateHitId("test_boss_hud_phase2_700"),
                new EntityId("entity.player"),
                boss.EntityId,
                amount: 700,
                staggerAmount: 10f,
                DamageCause.Bullet,
                canInterrupt: true));
            Assert.That(damageResult.Accepted, Is.True);

            hud.RefreshNow();

            Assert.That(healthText.text, Is.EqualTo("500 / 1200"));
            Assert.That(fillImage.fillAmount, Is.EqualTo(500f / 1200f).Within(0.001f));
            Assert.That(titleText.text, Does.Contain("PHASE 2: ENRAGED"));
            Assert.That(phase2Badge.rectTransform.localScale.x, Is.GreaterThan(1.05f),
                "Phase 2 badge scale must highlight (> 1.05f) when Boss enters Phase 2 Enraged.");
        }

        [Test]
        public void CombatPrototypeScene_HudCanvasContainsTopCenterBossHealthPanelAndBadges()
        {
            var scene = EditorSceneManager.OpenScene(CombatPrototypeScenePath, OpenSceneMode.Single);
            Assert.That(scene.IsValid(), Is.True, $"Scene '{CombatPrototypeScenePath}' must be valid.");

            GameObject hudCanvasObj = GameObject.Find("HUD_Canvas");
            Assert.That(hudCanvasObj, Is.Not.Null, "HUD_Canvas must exist in CombatPrototype scene.");

            Transform[] descendants = hudCanvasObj.GetComponentsInChildren<Transform>(true);
            string[] expectedNodeNames =
            {
                "TopCenter_BossHealthPanel",
                "Boss_Health_Fill",
                "Boss_Title_Text",
                "Boss_Health_Text",
                "Boss_Phase2_Badge",
                "Boss_WeakPoint_Badge"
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

        private static Sprite ResolveAssignedSprite(BossPresenter presenter, params string[] candidateNames)
        {
            if (presenter == null)
            {
                return null;
            }

            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            System.Type type = presenter.GetType();

            foreach (string name in candidateNames)
            {
                PropertyInfo prop = type.GetProperty(name, flags);
                if (prop != null && prop.GetValue(presenter) is Sprite propSprite && propSprite != null)
                {
                    return propSprite;
                }

                FieldInfo field = type.GetField(name, flags);
                if (field != null && field.GetValue(presenter) is Sprite fieldSprite && fieldSprite != null)
                {
                    return fieldSprite;
                }
            }

            SerializedObject so = new SerializedObject(presenter);
            foreach (string name in candidateNames)
            {
                SerializedProperty sp = so.FindProperty(name);
                if (sp != null && sp.objectReferenceValue is Sprite serializedSprite && serializedSprite != null)
                {
                    return serializedSprite;
                }
            }

            return null;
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
