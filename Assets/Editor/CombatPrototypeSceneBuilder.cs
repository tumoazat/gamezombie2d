using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering.Universal;
using UnityEngine.Tilemaps;
using UnityEngine.UI;
using GameZombie.Domain.AI;
using GameZombie.Domain.Environment;
using GameZombie.Presentation;

namespace GameZombie.Editor
{
    public static class CombatPrototypeSceneBuilder
    {
        private const string TilesSheetPath = "Assets/Art/Environment/Tiles/environment_tiles_sheet.png";
        private const string TilesJsonPath = "Assets/Art/Environment/Tiles/environment_tiles_sheet.json";
        private const string PropsSheetPath = "Assets/Art/Environment/Props/environment_props_sheet.png";
        private const string PropsJsonPath = "Assets/Art/Environment/Props/environment_props_sheet.json";
        private const string LegacyTilesSheetPath = "Assets/Art/Environment/environment_tiles_spritesheet.png";
        private const string LegacyPropsSheetPath = "Assets/Art/Environment/environment_props_spritesheet.png";
        private const string HudUiSheetPath = "Assets/Art/UI/hud_ui_spritesheet.png";
        private const string HudUiJsonPath = "Assets/Art/UI/hud_ui_spritesheet.json";
        private const string WeaponsSheetPath = "Assets/Art/Weapons/weapons_spritesheet.png";
        private const string WeaponsJsonPath = "Assets/Art/Weapons/weapons_spritesheet.json";
        private const string BossSheetPath = "Assets/Art/Characters/Boss/boss_giant_spritesheet.png";
        private const string BossJsonPath = "Assets/Art/Characters/Boss/boss_giant_spritesheet.json";
        private const string CleanupSoldierSheetPath = "Assets/Art/Characters/CleanupForce/cleanup_soldier_spritesheet.png";
        private const string CleanupSoldierJsonPath = "Assets/Art/Characters/CleanupForce/cleanup_soldier_spritesheet.json";
        private const string OutpostSheetPath = "Assets/Art/Outpost/phase4_outpost_loot_spritesheet.png";
        private const string OutpostJsonPath = "Assets/Art/Outpost/phase4_outpost_loot_spritesheet.json";
        private const string MutatedZombiesSheetPath = "Assets/Art/Characters/Zombies/phase4_mutated_zombies_spritesheet.png";
        private const string MutatedZombiesJsonPath = "Assets/Art/Characters/Zombies/phase4_mutated_zombies_spritesheet.json";
        private const string HazardsSheetPath = "Assets/Art/VFX/phase4_hazards_spritesheet.png";
        private const string HazardsJsonPath = "Assets/Art/VFX/phase4_hazards_spritesheet.json";
        private const string BossTelegraphHudSheetPath = "Assets/Art/VFX/boss_telegraph_hud_spritesheet.png";
        private const string BossTelegraphHudJsonPath = "Assets/Art/VFX/boss_telegraph_hud_spritesheet.json";
        private const string FinalEscapeGateSheetPath = "Assets/Art/Environment/final_escape_gate_ui_spritesheet.png";
        private const string FinalEscapeGateJsonPath = "Assets/Art/Environment/final_escape_gate_ui_spritesheet.json";
        private const string EnvironmentTilesAssetDir = "Assets/Tilemaps/EnvironmentTiles";
        private const string UiPrefabsDir = "Assets/Prefabs/UI";

        [MenuItem("Tools/Build Combat Prototype Scene")]
        public static void BuildScene()
        {
            Debug.Log("[CombatPrototypeSceneBuilder] Starting scene construction...");

            Directory.CreateDirectory("Assets/Scenes");
            Directory.CreateDirectory("Assets/Prefabs");
            Directory.CreateDirectory(UiPrefabsDir);
            Directory.CreateDirectory(EnvironmentPrefabGenerator.EnvironmentPrefabsDir);
            Directory.CreateDirectory(EnvironmentTilesAssetDir);

            // Ensure spritesheets, tile assets, and environment prefabs are ready
            EnsureSpritesAndPrefabsReady();

            // Create a new blank 2D scene
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 1. Create Main Camera
            var camObj = new GameObject("Main Camera");
            camObj.tag = "MainCamera";
            camObj.transform.position = new Vector3(0, 0, -10);
            var cam = camObj.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 6.0f; // Viewport height 12 units = 192 px at 16 PPU
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.08f, 0.09f, 0.12f, 1.0f); // Dark eerie tone

            var urpCamData = camObj.AddComponent<UniversalAdditionalCameraData>();
            if (urpCamData != null)
            {
                urpCamData.renderPostProcessing = false;
            }

            var pixelPerfect = camObj.AddComponent<PixelPerfectCamera>();
            if (pixelPerfect != null)
            {
                pixelPerfect.assetsPPU = 16;
                pixelPerfect.refResolutionX = 480;
                pixelPerfect.refResolutionY = 270;
                pixelPerfect.upscaleRT = false;
                pixelPerfect.pixelSnapping = true;
                pixelPerfect.cropFrame = PixelPerfectCamera.CropFrame.None;
            }

            var camFeedback = camObj.AddComponent<CameraFeedbackPresenter>();

            // 1b. EventSystem for UI interaction (Start Menu / Buttons)
            var eventSystemObj = new GameObject("EventSystem");
            eventSystemObj.AddComponent<EventSystem>();
            eventSystemObj.AddComponent<InputSystemUIInputModule>();

            // 2. GameBootstrap & Core Presentation Services
            var bootstrapObj = new GameObject("GameBootstrap");
            bootstrapObj.AddComponent<GameBootstrap>();
            bootstrapObj.AddComponent<CombatPresenter>();
            bootstrapObj.AddComponent<VfxPresenter>();
            bootstrapObj.AddComponent<EscalationWavePresenter>();
            var audioSource = bootstrapObj.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 0f;
            bootstrapObj.AddComponent<ProceduralAudioPresenter>();
            var inputAdapter = bootstrapObj.AddComponent<UnityInputAdapter>();
            inputAdapter.SetTargetCamera(cam);

            // 3. Environment & Arena Boundaries (Grid + Floor/Walls Tilemaps + 4 Boundary BoxCollider2D walls)
            var arenaObj = new GameObject("Arena");
            CreateArenaWithTilemaps(arenaObj, 36f, 24f);

            // 3b. Spawn Environment Props around the Arena (kept outside Arena so Arena keeps 4 boundary BoxCollider2D)
            SpawnEnvironmentProps();

            // 4. Create Player
            string playerSheet = "Assets/Art/Characters/Player/player_spritesheet.png";
            var playerSprites = LoadSpriteDictionary(playerSheet);
            var playerController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Animations/Player/PlayerAnimator.controller");

            var playerObj = new GameObject("Player");
            playerObj.tag = "Player";
            playerObj.transform.position = new Vector3(0, 0, 0);
            playerObj.transform.localScale = new Vector3(0.30f, 0.30f, 1.0f);

            var playerSr = playerObj.AddComponent<SpriteRenderer>();
            playerSr.sortingLayerName = "Actors";
            playerSr.sortingOrder = 0;
            if (playerSprites.TryGetValue("Player_Idle_Down", out var pIdle))
            {
                playerSr.sprite = pIdle;
            }

            var playerAnim = playerObj.AddComponent<Animator>();
            playerAnim.runtimeAnimatorController = playerController;

            var playerRb = playerObj.AddComponent<Rigidbody2D>();
            playerRb.bodyType = RigidbodyType2D.Dynamic;
            playerRb.gravityScale = 0f;
            playerRb.freezeRotation = true;
            playerRb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

            var playerCol = playerObj.AddComponent<CapsuleCollider2D>();
            playerCol.size = new Vector2(0.6f, 1.0f);
            playerCol.offset = new Vector2(0f, 0.5f);

            var muzzleObj = new GameObject("MuzzleAnchor");
            muzzleObj.transform.SetParent(playerObj.transform, false);
            muzzleObj.transform.localPosition = new Vector3(0.5f, 0.6f, 0f);
            muzzleObj.transform.localScale = Vector3.one;

            var playerPresenter = playerObj.AddComponent<PlayerPresenter>();
            if (camFeedback != null)
            {
                camFeedback.SetTargetPlayer(playerPresenter);
                SerializedObject camFeedbackSo = new SerializedObject(camFeedback);
                var targetProp = camFeedbackSo.FindProperty("_targetPlayer");
                if (targetProp != null)
                {
                    targetProp.objectReferenceValue = playerPresenter;
                    camFeedbackSo.ApplyModifiedPropertiesWithoutUndo();
                }
            }
            inputAdapter.SetAimOrigin(playerObj.transform);

            string playerPrefabPath = "Assets/Prefabs/Player.prefab";
            PrefabUtility.SaveAsPrefabAsset(playerObj, playerPrefabPath);

            // 5. Create Zombie Prefabs and Spawns
            string zombieSheet = "Assets/Art/Characters/Zombies/zombies_spritesheet.png";
            var zombieSprites = LoadSpriteDictionary(zombieSheet);
            var shamblerController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Animations/Zombies/ZombieAnimator.controller");
            var runnerController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Animations/Zombies/ZombieRunnerAnimator.overrideController");
            var tankController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Animations/Zombies/ZombieTankAnimator.overrideController");

            var shamblerPrefab = CreateZombiePrefab(
                "Zombie_Shambler",
                ZombieType.Shambler,
                FindSprite(zombieSprites, "Zombie_Shambler_Walk_0"),
                shamblerController,
                new Vector2(0.6f, 1.0f),
                new Vector2(0f, 0.5f),
                new Vector3(0.26f, 0.26f, 1.0f)
            );

            var runnerPrefab = CreateZombiePrefab(
                "Zombie_Runner",
                ZombieType.Runner,
                FindSprite(zombieSprites, "Zombie_Runner_Walk_0"),
                runnerController,
                new Vector2(0.5f, 0.9f),
                new Vector2(0f, 0.45f),
                new Vector3(0.26f, 0.26f, 1.0f)
            );

            var tankPrefab = CreateZombiePrefab(
                "Zombie_Tank",
                ZombieType.Tank,
                FindSprite(zombieSprites, "Zombie_Tank_Walk_0"),
                tankController,
                new Vector2(1.1f, 1.4f),
                new Vector2(0f, 0.7f),
                new Vector3(0.44f, 0.44f, 1.0f)
            );

            SpawnZombie(shamblerPrefab, new Vector3(12.0f, 6.0f, 0f), "zombie.shambler.01");
            SpawnZombie(shamblerPrefab, new Vector3(14.0f, -4.0f, 0f), "zombie.shambler.02");
            SpawnZombie(shamblerPrefab, new Vector3(-12.0f, -6.0f, 0f), "zombie.shambler.03");
            SpawnZombie(runnerPrefab, new Vector3(-12.0f, 6.0f, 0f), "zombie.runner.01");
            SpawnZombie(runnerPrefab, new Vector3(-14.0f, -4.0f, 0f), "zombie.runner.02");
            SpawnZombie(tankPrefab, new Vector3(12.0f, 0.0f, 0f), "zombie.tank.01");

            // 5a-1b. Create Phase 4 Mutated Zombie Prefabs and Spawns
            var mutantSprites = LoadSpriteDictionary(MutatedZombiesSheetPath);
            var acidSpitterController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Animations/Zombies/ZombieAcidSpitterAnimator.overrideController")
                ?? runnerController
                ?? shamblerController;
            var armoredJuggernautController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Animations/Zombies/ZombieArmoredJuggernautAnimator.overrideController")
                ?? tankController
                ?? shamblerController;

            var acidSpitterPrefab = CreateZombiePrefab(
                "Zombie_AcidSpitter",
                ZombieType.AcidSpitter,
                FindSprite(mutantSprites, "Zombie_AcidSpitter_Walk_0") ?? FindSprite(zombieSprites, "Zombie_Runner_Walk_0"),
                acidSpitterController,
                new Vector2(0.6f, 1.0f),
                new Vector2(0f, 0.5f),
                new Vector3(0.28f, 0.28f, 1.0f)
            );

            var armoredJuggernautPrefab = CreateZombiePrefab(
                "Zombie_ArmoredJuggernaut",
                ZombieType.ArmoredJuggernaut,
                FindSprite(mutantSprites, "Zombie_ArmoredJuggernaut_Walk_0") ?? FindSprite(zombieSprites, "Zombie_Tank_Walk_0"),
                armoredJuggernautController,
                new Vector2(1.2f, 1.5f),
                new Vector2(0f, 0.75f),
                new Vector3(0.46f, 0.46f, 1.0f)
            );

            SpawnZombie(acidSpitterPrefab, new Vector3(-12.0f, 0.0f, 0f), "zombie.acid_spitter.01");
            SpawnZombie(armoredJuggernautPrefab, new Vector3(14.0f, 3.0f, 0f), "zombie.armored_juggernaut.01");

            // 5a-2. Create Phase 2 Government Cleanup Soldier Prefab and Spawns
            var soldierSprites = LoadSpriteDictionary(CleanupSoldierSheetPath);
            var soldierController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Animations/CleanupForce/CleanupSoldierAnimator.controller");
            var cleanupSoldierPrefab = CreateCleanupSoldierPrefab(
                FindSprite(soldierSprites, "Soldier_Walk_0"),
                soldierController
            );
            SpawnCleanupSoldier(cleanupSoldierPrefab, new Vector3(-14.0f, 8.0f, 0f), "enemy.cleanup_soldier.01");
            SpawnCleanupSoldier(cleanupSoldierPrefab, new Vector3(14.0f, -7.0f, 0f), "enemy.cleanup_soldier.02");

            // 5a-3. Create Phase 3 Bio-Titan Giant Boss Prefab and Spawn
            var bossSprites = LoadSpriteDictionary(BossSheetPath);
            var bossController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Animations/Boss/BossAnimator.controller");
            var bossPrefab = CreateBossPrefab(
                FindSprite(bossSprites, "Boss_Idle_0"),
                bossController
            );
            SpawnBoss(bossPrefab, new Vector3(0.0f, 9.0f, 0f), "boss.biotitan.01");

            // 5b. Create Dark Anime Pixel Survival HUD Canvas & Save Prefab
            CreateHudCanvas();

            // 6. Save Scene
            string scenePath = "Assets/Scenes/CombatPrototype.unity";
            EditorSceneManager.SaveScene(scene, scenePath);
            Debug.Log($"[CombatPrototypeSceneBuilder] Scene saved successfully to: {scenePath}");

            // 7. Add scene to EditorBuildSettings
            var scenes = EditorBuildSettings.scenes.ToList();
            if (!scenes.Any(s => s.path == scenePath))
            {
                scenes.Insert(0, new EditorBuildSettingsScene(scenePath, true));
                EditorBuildSettings.scenes = scenes.ToArray();
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[CombatPrototypeSceneBuilder] COMBAT PROTOTYPE SCENE SETUP COMPLETE!");
        }

        private static void EnsureSpritesAndPrefabsReady()
        {
            bool needsFullSlice =
                !HasSubSprites("Assets/Art/Characters/Player/player_spritesheet.png") ||
                !HasSubSprites("Assets/Art/Characters/Zombies/zombies_spritesheet.png") ||
                !HasSubSprites(LegacyTilesSheetPath) ||
                !HasSubSprites(LegacyPropsSheetPath) ||
                !HasSubSprites(TilesSheetPath) ||
                !HasSubSprites(PropsSheetPath);

            if (needsFullSlice)
            {
                SpriteAssetGenerator.SliceAndCreateAnimations();
            }
            else
            {
                SpriteAssetGenerator.EnsureSlicedFromMetadataJson(TilesJsonPath);
                SpriteAssetGenerator.EnsureSlicedFromMetadataJson(PropsJsonPath);
            }

            bool slicedBoss = SpriteAssetGenerator.EnsureSlicedFromMetadataJson(BossJsonPath);
            bool slicedSoldier = SpriteAssetGenerator.EnsureSlicedFromMetadataJson(CleanupSoldierJsonPath);
            bool slicedHud = SpriteAssetGenerator.EnsureSlicedFromMetadataJson(HudUiJsonPath);
            bool slicedWeapons = SpriteAssetGenerator.EnsureSlicedFromMetadataJson(WeaponsJsonPath);
            bool slicedOutpost = File.Exists(OutpostJsonPath) && SpriteAssetGenerator.EnsureSlicedFromMetadataJson(OutpostJsonPath);
            bool slicedMutatedZombies = File.Exists(MutatedZombiesJsonPath) && SpriteAssetGenerator.EnsureSlicedFromMetadataJson(MutatedZombiesJsonPath);
            bool slicedHazards = File.Exists(HazardsJsonPath) && SpriteAssetGenerator.EnsureSlicedFromMetadataJson(HazardsJsonPath);
            bool slicedBossTelegraphHud = File.Exists(BossTelegraphHudJsonPath) && SpriteAssetGenerator.EnsureSlicedFromMetadataJson(BossTelegraphHudJsonPath);
            bool slicedFinalEscapeGate = File.Exists(FinalEscapeGateJsonPath) && SpriteAssetGenerator.EnsureSlicedFromMetadataJson(FinalEscapeGateJsonPath);
            if (slicedBoss || slicedSoldier || slicedHud || slicedWeapons || slicedOutpost || slicedMutatedZombies || slicedHazards || slicedBossTelegraphHud || slicedFinalEscapeGate)
            {
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
            }

            ConfigureTextureImporterPointUncompressed(HudUiSheetPath);
            ConfigureTextureImporterPointUncompressed(WeaponsSheetPath);
            ConfigureTextureImporterPointUncompressed(BossTelegraphHudSheetPath);
            ConfigureTextureImporterPointUncompressed(FinalEscapeGateSheetPath);
            ConfigureTextureImporterPointUncompressed(OutpostSheetPath);

            EnvironmentPrefabGenerator.GenerateAll();
            CreateOutpostWorkbenchPrefab();
            CreateExtractionGatePrefab();
            CreateHazardZonePrefabs();
        }

        private static void ConfigureTextureImporterPointUncompressed(string path)
        {
            if (!File.Exists(path)) return;
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) return;
            bool modified = false;
            if (importer.filterMode != FilterMode.Point)
            {
                importer.filterMode = FilterMode.Point;
                modified = true;
            }
            if (importer.textureCompression != TextureImporterCompression.Uncompressed)
            {
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                modified = true;
            }
            if (importer.crunchedCompression)
            {
                importer.crunchedCompression = false;
                modified = true;
            }
            TextureImporterPlatformSettings defaultSettings = importer.GetDefaultPlatformTextureSettings();
            if (defaultSettings.textureCompression != TextureImporterCompression.Uncompressed)
            {
                defaultSettings.textureCompression = TextureImporterCompression.Uncompressed;
                defaultSettings.crunchedCompression = false;
                importer.SetPlatformTextureSettings(defaultSettings);
                modified = true;
            }
            if (modified)
            {
                importer.SaveAndReimport();
            }
        }

        private static bool HasSubSprites(string texturePath)
        {
            return AssetDatabase.LoadAllAssetsAtPath(texturePath).OfType<Sprite>().Any();
        }

        private static Dictionary<string, Sprite> LoadSpriteDictionary(string texturePath)
        {
            return AssetDatabase.LoadAllAssetsAtPath(texturePath)
                .OfType<Sprite>()
                .GroupBy(s => s.name)
                .ToDictionary(g => g.Key, g => g.First());
        }

        private static GameObject CreateZombiePrefab(
            string prefabName,
            ZombieType type,
            Sprite defaultSprite,
            RuntimeAnimatorController controller,
            Vector2 colliderSize,
            Vector2 colliderOffset,
            Vector3 localScale)
        {
            var go = new GameObject(prefabName);
            go.transform.localScale = localScale;

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingLayerName = "Actors";
            sr.sortingOrder = 0;
            sr.sprite = defaultSprite;

            var anim = go.AddComponent<Animator>();
            anim.runtimeAnimatorController = controller;

            var rb = go.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Dynamic;
            rb.gravityScale = 0f;
            rb.freezeRotation = true;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

            var col = go.AddComponent<CapsuleCollider2D>();
            col.size = colliderSize;
            col.offset = colliderOffset;

            var presenter = go.AddComponent<ZombiePresenter>();
            var serializedObj = new SerializedObject(presenter);
            serializedObj.FindProperty("_type").enumValueIndex = (int)type;
            serializedObj.ApplyModifiedProperties();

            string prefabPath = $"Assets/Prefabs/{prefabName}.prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
            GameObject.DestroyImmediate(go);
            return prefab;
        }

        private static void SpawnZombie(GameObject prefab, Vector3 position, string entityId)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            instance.transform.position = position;
            var presenter = instance.GetComponent<ZombiePresenter>();
            if (presenter != null)
            {
                var s = new SerializedObject(presenter);
                s.FindProperty("_entityId").stringValue = entityId;
                s.ApplyModifiedProperties();
            }
        }

        private static GameObject CreateCleanupSoldierPrefab(
            Sprite defaultSprite,
            RuntimeAnimatorController controller)
        {
            var go = new GameObject("Cleanup_Soldier");
            go.transform.localScale = new Vector3(0.44f, 0.44f, 1f);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingLayerName = "Actors";
            sr.sortingOrder = 0;
            sr.sprite = defaultSprite;

            var anim = go.AddComponent<Animator>();
            anim.runtimeAnimatorController = controller;

            var rb = go.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Dynamic;
            rb.gravityScale = 0f;
            rb.freezeRotation = true;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

            var col = go.AddComponent<CapsuleCollider2D>();
            col.size = new Vector2(0.6f, 1.0f);
            col.offset = new Vector2(0f, 0.5f);

            var presenter = go.AddComponent<CleanupSoldierPresenter>();
            var so = new SerializedObject(presenter);
            if (so.FindProperty("_entityId") != null)
            {
                so.FindProperty("_entityId").stringValue = "enemy.cleanup_soldier.01";
            }
            if (so.FindProperty("_maxHealth") != null)
            {
                so.FindProperty("_maxHealth").intValue = 60;
            }
            if (so.FindProperty("_spriteRenderer") != null)
            {
                so.FindProperty("_spriteRenderer").objectReferenceValue = sr;
            }
            if (so.FindProperty("_animator") != null)
            {
                so.FindProperty("_animator").objectReferenceValue = anim;
            }
            so.ApplyModifiedProperties();

            string prefabPath = "Assets/Prefabs/Cleanup_Soldier.prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
            GameObject.DestroyImmediate(go);
            return prefab;
        }

        private static void SpawnCleanupSoldier(GameObject prefab, Vector3 position, string entityId)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            instance.transform.position = position;
            var presenter = instance.GetComponent<CleanupSoldierPresenter>();
            if (presenter != null)
            {
                var s = new SerializedObject(presenter);
                if (s.FindProperty("_entityId") != null)
                {
                    s.FindProperty("_entityId").stringValue = entityId;
                }
                s.ApplyModifiedProperties();
            }
        }

        private static GameObject CreateBossPrefab(
            Sprite defaultSprite,
            RuntimeAnimatorController controller)
        {
            var bossTelegraphSprites = LoadSpriteDictionary(BossTelegraphHudSheetPath);
            Sprite groundSlamTelegraphSprite = FindSprite(bossTelegraphSprites, "Telegraph_Circle_GroundSlam");
            Sprite armSweepTelegraphSprite = FindSprite(bossTelegraphSprites, "Telegraph_Cone_ArmSweep");

            var go = new GameObject("Boss_BioTitan");
            go.transform.localScale = new Vector3(0.74f, 0.74f, 1f);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingLayerName = "Actors";
            sr.sortingOrder = 2;
            sr.sprite = defaultSprite;

            var anim = go.AddComponent<Animator>();
            anim.runtimeAnimatorController = controller;

            var rb = go.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Dynamic;
            rb.gravityScale = 0f;
            rb.freezeRotation = true;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

            var col = go.AddComponent<CapsuleCollider2D>();
            col.size = new Vector2(1.6f, 2.0f);
            col.offset = new Vector2(0f, 1.0f);

            var telegraphObj = new GameObject("BossTelegraphIndicator");
            telegraphObj.transform.SetParent(go.transform, false);
            telegraphObj.transform.localPosition = Vector3.zero;
            var telegraphSr = telegraphObj.AddComponent<SpriteRenderer>();
            telegraphSr.sortingLayerName = "Telegraph";
            telegraphSr.sortingOrder = 5;
            telegraphSr.sprite = groundSlamTelegraphSprite;
            telegraphSr.enabled = false;

            var presenter = go.AddComponent<BossPresenter>();
            var so = new SerializedObject(presenter);
            if (so.FindProperty("_entityId") != null)
            {
                so.FindProperty("_entityId").stringValue = "boss.biotitan.01";
            }
            if (so.FindProperty("_maxHealth") != null)
            {
                so.FindProperty("_maxHealth").intValue = 1200;
            }
            if (so.FindProperty("_spriteRenderer") != null)
            {
                so.FindProperty("_spriteRenderer").objectReferenceValue = sr;
            }
            if (so.FindProperty("_animator") != null)
            {
                so.FindProperty("_animator").objectReferenceValue = anim;
            }
            if (so.FindProperty("_telegraphRenderer") != null)
            {
                so.FindProperty("_telegraphRenderer").objectReferenceValue = telegraphSr;
            }
            if (so.FindProperty("_groundSlamTelegraphSprite") != null)
            {
                so.FindProperty("_groundSlamTelegraphSprite").objectReferenceValue = groundSlamTelegraphSprite;
            }
            if (so.FindProperty("_armSweepTelegraphSprite") != null)
            {
                so.FindProperty("_armSweepTelegraphSprite").objectReferenceValue = armSweepTelegraphSprite;
            }
            so.ApplyModifiedProperties();

            string prefabPath = "Assets/Prefabs/Boss_BioTitan.prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
            GameObject.DestroyImmediate(go);
            return prefab;
        }

        private static void SpawnBoss(GameObject prefab, Vector3 position, string entityId)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            instance.transform.position = position;
            var presenter = instance.GetComponent<BossPresenter>();
            if (presenter != null)
            {
                var s = new SerializedObject(presenter);
                if (s.FindProperty("_entityId") != null)
                {
                    s.FindProperty("_entityId").stringValue = entityId;
                }
                s.ApplyModifiedProperties();
            }
        }

        private static void CreateArenaWithTilemaps(GameObject root, float width, float height)
        {
            float halfW = width * 0.5f;
            float halfH = height * 0.5f;
            float thickness = 1.0f;

            // Grid sized to 2x2 world units matching 32x32 tiles @ 16 PPU in environment_tiles_sheet.png
            var gridObj = new GameObject("Grid");
            gridObj.transform.SetParent(root.transform, false);
            var grid = gridObj.AddComponent<Grid>();
            grid.cellSize = new Vector3(2f, 2f, 0f);
            grid.cellLayout = GridLayout.CellLayout.Rectangle;

            var floorObj = new GameObject("Floor");
            floorObj.transform.SetParent(gridObj.transform, false);
            var floorTilemap = floorObj.AddComponent<Tilemap>();
            var floorRenderer = floorObj.AddComponent<TilemapRenderer>();
            floorRenderer.sortingLayerName = "Environment";
            floorRenderer.sortingOrder = 0;

            var wallsObj = new GameObject("Walls");
            wallsObj.transform.SetParent(gridObj.transform, false);
            var wallsTilemap = wallsObj.AddComponent<Tilemap>();
            var wallsRenderer = wallsObj.AddComponent<TilemapRenderer>();
            wallsRenderer.sortingLayerName = "Environment";
            wallsRenderer.sortingOrder = 10;

            var wallsRb = wallsObj.AddComponent<Rigidbody2D>();
            wallsRb.bodyType = RigidbodyType2D.Static;
            wallsRb.simulated = true;
            var wallsCollider = wallsObj.AddComponent<TilemapCollider2D>();

            var tileSprites = LoadSpriteDictionary(TilesSheetPath);
            var floorClean = LoadOrCreateTile(tileSprites, "Tile_Floor_Concrete_Clean", Tile.ColliderType.None);
            var floorCracked = LoadOrCreateTile(tileSprites, "Tile_Floor_Cracked", Tile.ColliderType.None);
            var floorGrate = LoadOrCreateTile(tileSprites, "Tile_Floor_Metal_Grate", Tile.ColliderType.None);
            var floorAsphalt = LoadOrCreateTile(tileSprites, "Tile_Floor_Asphalt", Tile.ColliderType.None);
            var floorHazard = LoadOrCreateTile(tileSprites, "Tile_Floor_Hazard_Stripe", Tile.ColliderType.None);
            var floorBloodstained = LoadOrCreateTile(tileSprites, "Tile_Floor_Bloodstained", Tile.ColliderType.None);

            var wallConcreteMid = LoadOrCreateTile(tileSprites, "Tile_Wall_Concrete_Mid", Tile.ColliderType.Grid);
            var wallConcreteTop = LoadOrCreateTile(tileSprites, "Tile_Wall_Concrete_Top", Tile.ColliderType.Grid);
            var wallReinforced = LoadOrCreateTile(tileSprites, "Tile_Wall_Reinforced", Tile.ColliderType.Grid);
            var wallCorner = LoadOrCreateTile(tileSprites, "Tile_Wall_Corner", Tile.ColliderType.Grid);
            var wallBlastDoorLeft = LoadOrCreateTile(tileSprites, "Tile_Wall_BlastDoor_Left", Tile.ColliderType.Grid);
            var wallBlastDoorRight = LoadOrCreateTile(tileSprites, "Tile_Wall_BlastDoor_Right", Tile.ColliderType.Grid);

            int minX = (int)Math.Floor(-halfW / 2f) - 1;
            int maxX = (int)Math.Ceiling(halfW / 2f);
            int minY = (int)Math.Floor(-halfH / 2f) - 1;
            int maxY = (int)Math.Ceiling(halfH / 2f);

            // Interior walkable floor covers minX+1..maxX-1, surrounded by solid perimeter bunker walls.
            for (int x = minX; x <= maxX; x++)
            {
                for (int y = minY; y <= maxY; y++)
                {
                    Tile floorTile = SelectFloorTile(x, y, floorClean, floorCracked, floorGrate, floorAsphalt, floorHazard, floorBloodstained);
                    floorTilemap.SetTile(new Vector3Int(x, y, 0), floorTile);

                    bool isBorder = (x == minX || x == maxX || y == minY || y == maxY);
                    if (isBorder)
                    {
                        Tile wallTile = SelectWallTile(
                            x,
                            y,
                            wallConcreteMid,
                            wallConcreteTop,
                            wallReinforced,
                            wallCorner,
                            wallBlastDoorLeft,
                            wallBlastDoorRight);
                        wallsTilemap.SetTile(new Vector3Int(x, y, 0), wallTile);
                    }
                }
            }

            floorTilemap.RefreshAllTiles();
            wallsTilemap.RefreshAllTiles();
            wallsCollider.ProcessTilemapChanges();

            // 4 Boundary Colliders directly under Arena (keeps Arena BoxCollider2D count == 4 for smoke test)
            CreateWall(root, "Wall_North", new Vector2(0f, halfH + thickness * 0.5f), new Vector2(width + thickness * 2f, thickness));
            CreateWall(root, "Wall_South", new Vector2(0f, -halfH - thickness * 0.5f), new Vector2(width + thickness * 2f, thickness));
            CreateWall(root, "Wall_East", new Vector2(halfW + thickness * 0.5f, 0f), new Vector2(thickness, height));
            CreateWall(root, "Wall_West", new Vector2(-halfW - thickness * 0.5f, 0f), new Vector2(thickness, height));
        }

        private static Tile SelectFloorTile(
            int x,
            int y,
            Tile clean,
            Tile cracked,
            Tile grate,
            Tile asphalt,
            Tile hazard,
            Tile bloodstained)
        {
            if (x == -1 || x == 0)
            {
                if (y == 2 || y == -3) return hazard ?? clean;
                return grate ?? clean;
            }

            if (y == -1 || y == 0)
            {
                return (Math.Abs(x) == 4) ? (hazard ?? clean) : (asphalt ?? clean);
            }

            if ((x == 4 && y == 1) || (x == -4 && y == -2))
            {
                return bloodstained ?? cracked ?? clean;
            }

            if (((x * 7 + y * 13) & 3) == 0)
            {
                return cracked ?? clean;
            }

            return clean;
        }

        private static Tile SelectWallTile(
            int x,
            int y,
            Tile wallMid,
            Tile wallTop,
            Tile wallReinforced,
            Tile wallCorner,
            Tile doorLeft,
            Tile doorRight)
        {
            if ((x == -6 || x == 5) && (y == -4 || y == 3))
            {
                return wallCorner ?? wallReinforced ?? wallMid;
            }

            if (y == 3 || y == -4)
            {
                if (x == -1) return doorLeft ?? wallReinforced;
                if (x == 0) return doorRight ?? wallReinforced;
                if (x == -2 || x == 1) return wallReinforced ?? wallMid;
                return y == 3 ? (wallMid ?? wallTop) : (wallTop ?? wallMid);
            }

            return (y % 2 == 0) ? (wallReinforced ?? wallMid) : wallMid;
        }

        private static Tile LoadOrCreateTile(Dictionary<string, Sprite> tileSprites, string tileName, Tile.ColliderType colliderType)
        {
            string assetPath = $"{EnvironmentTilesAssetDir}/{tileName}.asset";
            var tile = AssetDatabase.LoadAssetAtPath<Tile>(assetPath);
            var sprite = FindSprite(tileSprites, tileName);

            if (tile == null)
            {
                tile = ScriptableObject.CreateInstance<Tile>();
                tile.name = tileName;
                tile.sprite = sprite;
                tile.color = Color.white;
                tile.colliderType = colliderType;
                AssetDatabase.CreateAsset(tile, assetPath);
            }
            else
            {
                if (tile.sprite == null && sprite != null) tile.sprite = sprite;
                tile.colliderType = colliderType;
            }

            EditorUtility.SetDirty(tile);
            return tile;
        }

        private static void SpawnEnvironmentProps()
        {
            var propsRoot = new GameObject("EnvironmentProps");
            var propSprites = LoadSpriteDictionary(PropsSheetPath);
            var rubbleSprite = FindSprite(propSprites, "Prop_Concrete_Rubble");

            // Strategically placed around perimeter of 36x24 outpost, keeping center (0,0) completely open for combat
            SpawnPropInstance(propsRoot, "Prop_WoodenCrate", new Vector3(-14.5f, -8.0f, 0f), "prop.wooden_crate.01", 35, true, rubbleSprite, 0.45f);
            SpawnPropInstance(propsRoot, "Prop_WoodenCrate", new Vector3(14.0f, -5.0f, 0f), "prop.wooden_crate.02", 35, true, rubbleSprite, 0.45f);
            SpawnPropInstance(propsRoot, "Prop_Toxic_Barrel", new Vector3(-6.0f, 7.5f, 0f), "prop.toxic_barrel.01", 25, true, rubbleSprite, 0.45f);
            SpawnPropInstance(propsRoot, "Prop_Toxic_Barrel", new Vector3(6.0f, 7.5f, 0f), "prop.toxic_barrel.02", 25, true, rubbleSprite, 0.45f);
            SpawnPropInstance(propsRoot, "Prop_Sandbag_Barricade", new Vector3(-8.0f, -5.5f, 0f), "prop.sandbag_barricade.01", 80, true, rubbleSprite, 0.50f);
            SpawnPropInstance(propsRoot, "Prop_Sandbag_Barricade", new Vector3(8.0f, -5.5f, 0f), "prop.sandbag_barricade.02", 80, true, rubbleSprite, 0.50f);
            SpawnPropInstance(propsRoot, "Prop_Concrete_Jersey_Barrier", new Vector3(0.0f, -9.5f, 0f), "prop.concrete_jersey_barrier.01", 200, false, rubbleSprite, 0.45f);
            SpawnPropInstance(propsRoot, "Prop_Military_SupplyCrate", new Vector3(11.0f, -8.0f, 0f), "prop.military_supply_crate.01", 60, true, rubbleSprite, 0.45f);
            SpawnPropInstance(propsRoot, "Prop_Concrete_Rubble", new Vector3(-14.0f, 2.5f, 0f), "prop.concrete_rubble.01", 150, false, rubbleSprite, 0.45f);
            SpawnPropInstance(propsRoot, "Prop_Diesel_Generator", new Vector3(14.0f, -8.0f, 0f), "prop.diesel_generator.01", 150, false, rubbleSprite, 0.45f);
            SpawnPropPickup(propsRoot, "Prop_Ammo_Canister", new Vector3(-14.5f, -5.5f, 0f), 0.45f);

            GameObject workbenchPrefab = CreateOutpostWorkbenchPrefab();
            if (workbenchPrefab != null)
            {
                GameObject workbenchInstance = (GameObject)PrefabUtility.InstantiatePrefab(workbenchPrefab);
                workbenchInstance.transform.SetParent(propsRoot.transform, true);
                workbenchInstance.transform.position = new Vector3(-12.0f, -8.0f, 0f);
                workbenchInstance.transform.localScale = new Vector3(0.55f, 0.55f, 1f);
            }

            var hazardSprites = LoadSpriteDictionary(HazardsSheetPath);
            GameObject acidPoolPrefab = CreateHazardZonePrefab(
                "Prop_Hazard_AcidPool",
                FindSprite(hazardSprites, "Hazard_Acid_Pool_0") ?? FindSprite(propSprites, "Prop_Toxic_Barrel"),
                "hazard.acid_pool.01",
                HazardZoneType.AcidPool,
                12,
                0.75f,
                1.4f);
            if (acidPoolPrefab != null)
            {
                GameObject acidInstance = (GameObject)PrefabUtility.InstantiatePrefab(acidPoolPrefab);
                acidInstance.transform.SetParent(propsRoot.transform, true);
                acidInstance.transform.position = new Vector3(-10.0f, 2.0f, 0f);
                acidInstance.transform.localScale = new Vector3(0.55f, 0.55f, 1f);
            }

            GameObject firePoolPrefab = CreateHazardZonePrefab(
                "Prop_Hazard_FirePool",
                FindSprite(hazardSprites, "Hazard_Fire_Pool_0") ?? FindSprite(propSprites, "Prop_Toxic_Barrel"),
                "hazard.fire_pool.01",
                HazardZoneType.FirePool,
                15,
                0.75f,
                1.4f);
            if (firePoolPrefab != null)
            {
                GameObject fireInstance = (GameObject)PrefabUtility.InstantiatePrefab(firePoolPrefab);
                fireInstance.transform.SetParent(propsRoot.transform, true);
                fireInstance.transform.position = new Vector3(10.0f, 2.0f, 0f);
                fireInstance.transform.localScale = new Vector3(0.55f, 0.55f, 1f);
            }

            GameObject extractionGatePrefab = CreateExtractionGatePrefab();
            if (extractionGatePrefab != null)
            {
                GameObject extractionGateInstance = (GameObject)PrefabUtility.InstantiatePrefab(extractionGatePrefab);
                extractionGateInstance.transform.SetParent(propsRoot.transform, true);
                extractionGateInstance.transform.position = new Vector3(0.0f, 10.5f, 0f);
                extractionGateInstance.transform.localScale = new Vector3(0.65f, 0.65f, 1f);
            }
        }

        private static void CreateHazardZonePrefabs()
        {
            var hazardSprites = LoadSpriteDictionary(HazardsSheetPath);
            var propSprites = LoadSpriteDictionary(PropsSheetPath);

            CreateHazardZonePrefab(
                "Prop_Hazard_AcidPool",
                FindSprite(hazardSprites, "Hazard_Acid_Pool_0") ?? FindSprite(propSprites, "Prop_Toxic_Barrel"),
                "hazard.acid_pool.01",
                HazardZoneType.AcidPool,
                12,
                0.75f,
                1.4f);

            CreateHazardZonePrefab(
                "Prop_Hazard_FirePool",
                FindSprite(hazardSprites, "Hazard_Fire_Pool_0") ?? FindSprite(propSprites, "Prop_Toxic_Barrel"),
                "hazard.fire_pool.01",
                HazardZoneType.FirePool,
                15,
                0.75f,
                1.4f);
        }

        private static GameObject CreateHazardZonePrefab(
            string prefabName,
            Sprite hazardSprite,
            string hazardId,
            HazardZoneType hazardType,
            int damagePerTick,
            float tickInterval,
            float radius)
        {
            Directory.CreateDirectory(EnvironmentPrefabGenerator.EnvironmentPrefabsDir);

            var go = new GameObject(prefabName);
            try
            {
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = hazardSprite;
                sr.sortingLayerName = "Environment";
                sr.sortingOrder = 2;

                var col = go.AddComponent<CircleCollider2D>();
                col.radius = radius;
                col.isTrigger = true;
                col.enabled = true;

                var presenter = go.AddComponent<HazardZonePresenter>();
                presenter.Configure(hazardId, hazardType, damagePerTick, tickInterval, radius);

                var so = new SerializedObject(presenter);
                if (so.FindProperty("_hazardId") != null)
                {
                    so.FindProperty("_hazardId").stringValue = hazardId;
                }
                if (so.FindProperty("_hazardType") != null)
                {
                    so.FindProperty("_hazardType").enumValueIndex = (int)hazardType;
                }
                if (so.FindProperty("_damagePerTick") != null)
                {
                    so.FindProperty("_damagePerTick").intValue = damagePerTick;
                }
                if (so.FindProperty("_tickInterval") != null)
                {
                    so.FindProperty("_tickInterval").floatValue = tickInterval;
                }
                if (so.FindProperty("_radius") != null)
                {
                    so.FindProperty("_radius").floatValue = radius;
                }
                if (so.FindProperty("_spriteRenderer") != null)
                {
                    so.FindProperty("_spriteRenderer").objectReferenceValue = sr;
                }
                if (so.FindProperty("_triggerCollider") != null)
                {
                    so.FindProperty("_triggerCollider").objectReferenceValue = col;
                }
                so.ApplyModifiedPropertiesWithoutUndo();

                string prefabPath = $"Assets/Prefabs/Environment/{prefabName}.prefab";
                return PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
            }
            finally
            {
                GameObject.DestroyImmediate(go);
            }
        }

        private static GameObject CreateOutpostWorkbenchPrefab()
        {
            Directory.CreateDirectory(EnvironmentPrefabGenerator.EnvironmentPrefabsDir);

            Dictionary<string, Sprite> outpostSprites = File.Exists(OutpostSheetPath)
                ? LoadSpriteDictionary(OutpostSheetPath)
                : new Dictionary<string, Sprite>();
            Dictionary<string, Sprite> propSprites = LoadSpriteDictionary(PropsSheetPath);

            Sprite workbenchSprite = FindSprite(outpostSprites, "Outpost_Workbench")
                ?? FindSprite(propSprites, "Prop_Military_SupplyCrate")
                ?? propSprites.Values.FirstOrDefault();

            var go = new GameObject("Prop_Outpost_Workbench");
            try
            {
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = workbenchSprite;
                sr.sortingLayerName = "Actors";
                sr.sortingOrder = 1;

                var box = go.AddComponent<BoxCollider2D>();
                box.size = new Vector2(1.8f, 1.1f);
                box.offset = new Vector2(0f, 0.55f);
                box.enabled = true;

                var presenter = go.AddComponent<OutpostWorkbenchPresenter>();
                var so = new SerializedObject(presenter);
                if (so.FindProperty("_workbenchId") != null)
                {
                    so.FindProperty("_workbenchId").stringValue = "outpost.workbench.01";
                }
                if (so.FindProperty("_interactionRange") != null)
                {
                    so.FindProperty("_interactionRange").floatValue = 2.5f;
                }
                if (so.FindProperty("_spriteRenderer") != null)
                {
                    so.FindProperty("_spriteRenderer").objectReferenceValue = sr;
                }
                if (so.FindProperty("_collider2D") != null)
                {
                    so.FindProperty("_collider2D").objectReferenceValue = box;
                }
                so.ApplyModifiedPropertiesWithoutUndo();

                string prefabPath = "Assets/Prefabs/Environment/Prop_Outpost_Workbench.prefab";
                return PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
            }
            finally
            {
                GameObject.DestroyImmediate(go);
            }
        }

        private static GameObject CreateExtractionGatePrefab()
        {
            Directory.CreateDirectory(EnvironmentPrefabGenerator.EnvironmentPrefabsDir);

            Dictionary<string, Sprite> gateSprites = File.Exists(FinalEscapeGateSheetPath)
                ? LoadSpriteDictionary(FinalEscapeGateSheetPath)
                : new Dictionary<string, Sprite>();
            Dictionary<string, Sprite> propSprites = LoadSpriteDictionary(PropsSheetPath);

            Sprite lockedSprite = FindSprite(gateSprites, "Extraction_Gate_Locked")
                ?? FindSprite(propSprites, "Prop_Concrete_Jersey_Barrier")
                ?? propSprites.Values.FirstOrDefault();
            Sprite unlockedSprite = FindSprite(gateSprites, "Extraction_Gate_Unlocked")
                ?? FindSprite(propSprites, "Prop_Military_SupplyCrate")
                ?? lockedSprite;

            var go = new GameObject("Prop_Extraction_Gate");
            try
            {
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = lockedSprite;
                sr.sortingLayerName = "Environment";
                sr.sortingOrder = 12;

                var box = go.AddComponent<BoxCollider2D>();
                box.size = new Vector2(2.4f, 1.2f);
                box.offset = new Vector2(0f, 0.6f);
                box.enabled = true;

                var presenter = go.AddComponent<ExtractionGatePresenter>();
                presenter.ConfigureSprites(lockedSprite, unlockedSprite);

                var so = new SerializedObject(presenter);
                if (so.FindProperty("_gateId") != null)
                {
                    so.FindProperty("_gateId").stringValue = "gate.final_escape.01";
                }
                if (so.FindProperty("_interactionRange") != null)
                {
                    so.FindProperty("_interactionRange").floatValue = 2.8f;
                }
                if (so.FindProperty("_spriteRenderer") != null)
                {
                    so.FindProperty("_spriteRenderer").objectReferenceValue = sr;
                }
                if (so.FindProperty("_collider2D") != null)
                {
                    so.FindProperty("_collider2D").objectReferenceValue = box;
                }
                if (so.FindProperty("_lockedSprite") != null)
                {
                    so.FindProperty("_lockedSprite").objectReferenceValue = lockedSprite;
                }
                if (so.FindProperty("_unlockedSprite") != null)
                {
                    so.FindProperty("_unlockedSprite").objectReferenceValue = unlockedSprite;
                }
                so.ApplyModifiedPropertiesWithoutUndo();

                string prefabPath = "Assets/Prefabs/Environment/Prop_Extraction_Gate.prefab";
                return PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
            }
            finally
            {
                GameObject.DestroyImmediate(go);
            }
        }

        private static void SpawnPropInstance(
            GameObject parent,
            string prefabName,
            Vector3 position,
            string propId,
            int maxHealth,
            bool isDestructible,
            Sprite rubbleSprite,
            float scale = 0.45f)
        {
            var prefab = EnvironmentPrefabGenerator.LoadEnvironmentPrefab(prefabName);
            if (prefab == null)
            {
                Debug.LogWarning($"[CombatPrototypeSceneBuilder] Missing prefab '{prefabName}' in '{EnvironmentPrefabGenerator.EnvironmentPrefabsDir}'.");
                return;
            }

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            instance.transform.SetParent(parent.transform, true);
            instance.transform.position = position;
            instance.transform.localScale = new Vector3(scale, scale, 1f);
            if (instance.GetComponent<EnvironmentPropPresenter>() != null)
            {
                EnvironmentPrefabGenerator.ConfigurePropInstance(instance, propId, maxHealth, isDestructible, rubbleSprite);
            }
        }

        private static void SpawnPropPickup(GameObject parent, string prefabName, Vector3 position, float scale = 0.45f)
        {
            var prefab = EnvironmentPrefabGenerator.LoadEnvironmentPrefab(prefabName);
            if (prefab == null)
            {
                Debug.LogWarning($"[CombatPrototypeSceneBuilder] Missing pickup prefab '{prefabName}'.");
                return;
            }

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            instance.transform.SetParent(parent.transform, true);
            instance.transform.position = position;
            instance.transform.localScale = new Vector3(scale, scale, 1f);
        }

        private static void CreateHudCanvas()
        {
            var hudSprites = LoadSpriteDictionary(HudUiSheetPath);
            var weaponSprites = LoadSpriteDictionary(WeaponsSheetPath);
            var outpostSprites = LoadSpriteDictionary(OutpostSheetPath);
            var bossTelegraphSprites = LoadSpriteDictionary(BossTelegraphHudSheetPath);
            var gateSprites = File.Exists(FinalEscapeGateSheetPath)
                ? LoadSpriteDictionary(FinalEscapeGateSheetPath)
                : new Dictionary<string, Sprite>();
            var uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var canvasObj = new GameObject("HUD_Canvas");
            var canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = true;
            canvas.sortingOrder = 100;

            var scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasObj.AddComponent<GraphicRaycaster>();

            // 1. TopLeft_HealthPanel
            var healthPanel = CreatePanel(
                canvasObj.transform,
                "TopLeft_HealthPanel",
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(32f, -28f),
                new Vector2(400f, 84f));

            CreateUiImage(
                healthPanel,
                "Health_Icon",
                FindSprite(hudSprites, "HUD_Icon_Health"),
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0f),
                new Vector2(72f, 72f));

            var healthBarFrame = CreateUiImage(
                healthPanel,
                "Health_Bar_Frame",
                FindSprite(hudSprites, "HUD_Bar_Health"),
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(84f, 10f),
                new Vector2(280f, 40f),
                preserveAspect: false);

            var fillSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd")
                ?? FindSprite(hudSprites, "HUD_Bar_Health");
            var healthBarFill = CreateUiImage(
                healthBarFrame.transform,
                "Health_Bar_Fill",
                fillSprite,
                new Vector2(0f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(-12f, -12f),
                preserveAspect: false);
            healthBarFill.color = new Color(0.85f, 0.18f, 0.22f, 0.9f);
            healthBarFill.type = Image.Type.Filled;
            healthBarFill.fillMethod = Image.FillMethod.Horizontal;
            healthBarFill.fillOrigin = (int)Image.OriginHorizontal.Left;
            healthBarFill.fillAmount = 1f;

            var healthText = CreateUiText(
                healthPanel,
                "Health_Text",
                "100 / 100",
                uiFont,
                22,
                TextAnchor.MiddleLeft,
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(88f, -24f),
                new Vector2(240f, 30f));

            // 1a-2. Stamina Bar under Health Bar
            var staminaBarFrame = CreateUiImage(
                healthPanel,
                "Stamina_Bar_Frame",
                FindSprite(hudSprites, "HUD_Bar_Ammo") ?? FindSprite(hudSprites, "HUD_Bar_Health"),
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(84f, -54f),
                new Vector2(280f, 24f),
                preserveAspect: false);

            var staminaBarFill = CreateUiImage(
                staminaBarFrame.transform,
                "Stamina_Bar_Fill",
                fillSprite,
                new Vector2(0f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(-8f, -8f),
                preserveAspect: false);
            staminaBarFill.color = new Color(0.95f, 0.62f, 0.12f, 0.92f);
            staminaBarFill.type = Image.Type.Filled;
            staminaBarFill.fillMethod = Image.FillMethod.Horizontal;
            staminaBarFill.fillOrigin = (int)Image.OriginHorizontal.Left;
            staminaBarFill.fillAmount = 1f;

            var staminaText = CreateUiText(
                healthPanel,
                "Stamina_Text",
                "STAMINA: 100 / 100",
                uiFont,
                16,
                TextAnchor.MiddleLeft,
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(92f, -54f),
                new Vector2(240f, 22f));

            // 1b. Outpost_ResourcePanel (Phase 4 Scrap & Medkit HUD)
            var outpostResourcePanel = CreatePanel(
                canvasObj.transform,
                "Outpost_ResourcePanel",
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(32f, -152f),
                new Vector2(420f, 56f));

            var scrapIconImage = CreateUiImage(
                outpostResourcePanel,
                "Scrap_Icon",
                FindSprite(outpostSprites, "Outpost_Scrap_Metal") ?? FindSprite(hudSprites, "HUD_Icon_Interact"),
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0f),
                new Vector2(40f, 40f));

            var scrapText = CreateUiText(
                outpostResourcePanel,
                "Scrap_Text",
                "SCRAP: 16",
                uiFont,
                20,
                TextAnchor.MiddleLeft,
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(48f, 0f),
                new Vector2(140f, 32f));

            var medkitIconImage = CreateUiImage(
                outpostResourcePanel,
                "Medkit_Icon",
                FindSprite(outpostSprites, "Outpost_Medkit_Small") ?? FindSprite(hudSprites, "HUD_Icon_Health"),
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(198f, 0f),
                new Vector2(40f, 40f));

            var medkitText = CreateUiText(
                outpostResourcePanel,
                "Medkit_Text",
                "MEDKIT: 1 [H]",
                uiFont,
                20,
                TextAnchor.MiddleLeft,
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(246f, 0f),
                new Vector2(170f, 32f));

            // 2. TopRight_RadarPanel
            var radarPanel = CreatePanel(
                canvasObj.transform,
                "TopRight_RadarPanel",
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(-32f, -28f),
                new Vector2(180f, 180f));

            CreateUiImage(
                radarPanel,
                "Radar_Frame",
                FindSprite(hudSprites, "HUD_Radar_Frame"),
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                Vector2.zero,
                new Vector2(148f, 148f));

            CreateUiImage(
                radarPanel,
                "Biohazard_Warning",
                FindSprite(hudSprites, "HUD_Warning_Biohazard"),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, -8f),
                new Vector2(48f, 48f));

            // 3. BottomLeft_CombatPanel
            var combatPanel = CreatePanel(
                canvasObj.transform,
                "BottomLeft_CombatPanel",
                new Vector2(0f, 0f),
                new Vector2(0f, 0f),
                new Vector2(0f, 0f),
                new Vector2(32f, 28f),
                new Vector2(460f, 130f));

            var equippedWeaponIcon = CreateUiImage(
                combatPanel,
                "Equipped_Weapon_Icon",
                FindSprite(weaponSprites, "Weapon_Pistol"),
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(0f, 18f),
                new Vector2(96f, 96f));

            CreateUiImage(
                combatPanel,
                "Ammo_Icon",
                FindSprite(hudSprites, "HUD_Icon_Ammo"),
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(108f, 24f),
                new Vector2(48f, 48f));

            CreateUiImage(
                combatPanel,
                "Ammo_Bar_Frame",
                FindSprite(hudSprites, "HUD_Bar_Ammo"),
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(164f, 24f),
                new Vector2(210f, 40f),
                preserveAspect: false);

            var ammoText = CreateUiText(
                combatPanel,
                "Ammo_Text",
                "12 / 060",
                uiFont,
                24,
                TextAnchor.MiddleLeft,
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(164f, -14f),
                new Vector2(200f, 32f));

            var reloadIndicator = CreateUiImage(
                combatPanel,
                "Reload_Indicator",
                FindSprite(hudSprites, "HUD_Icon_Reload"),
                new Vector2(0f, 0f),
                new Vector2(0f, 0f),
                new Vector2(0f, 0f),
                new Vector2(8f, 0f),
                new Vector2(44f, 44f));

            var dodgeIndicator = CreateUiImage(
                combatPanel,
                "Dodge_Indicator",
                FindSprite(hudSprites, "HUD_Icon_Dodge"),
                new Vector2(0f, 0f),
                new Vector2(0f, 0f),
                new Vector2(0f, 0f),
                new Vector2(62f, 0f),
                new Vector2(44f, 44f));

            var weaponTierText = CreateUiText(
                combatPanel,
                "Weapon_Tier_Text",
                "TIER 1 (0/4) [C]Craft [E]Upgrade",
                uiFont,
                18,
                TextAnchor.MiddleLeft,
                new Vector2(0f, 0f),
                new Vector2(0f, 0f),
                new Vector2(0f, 0f),
                new Vector2(116f, 6f),
                new Vector2(336f, 28f));

            // 4. BottomCenter_QuickSlots
            var quickSlotsPanel = CreatePanel(
                canvasObj.transform,
                "BottomCenter_QuickSlots",
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 28f),
                new Vector2(360f, 92f));

            var pistolSprite = FindSprite(weaponSprites, "Weapon_Pistol");
            var shotgunSprite = FindSprite(weaponSprites, "Weapon_Shotgun");
            var smgSprite = FindSprite(weaponSprites, "Weapon_SMG");

            var quickSlot1Image = CreateQuickSlot(quickSlotsPanel, "QuickSlot_1", "Slot1_Weapon", -110f,
                FindSprite(hudSprites, "HUD_QuickSlot_1"), pistolSprite);
            var quickSlot2Image = CreateQuickSlot(quickSlotsPanel, "QuickSlot_2", "Slot2_Weapon", 0f,
                FindSprite(hudSprites, "HUD_QuickSlot_2"), shotgunSprite);
            var quickSlot3Image = CreateQuickSlot(quickSlotsPanel, "QuickSlot_3", "Slot3_Weapon", 110f,
                FindSprite(hudSprites, "HUD_QuickSlot_3"), smgSprite);

            // 5. HUD_Crosshair
            var crosshairDefault = FindSprite(hudSprites, "HUD_Crosshair_Default");
            var crosshairImage = CreateUiImage(
                canvasObj.transform,
                "HUD_Crosshair",
                crosshairDefault,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(48f, 48f));
            crosshairImage.raycastTarget = false;

            // 6. TopCenter_BossHealthPanel (Phase 3 Giant Boss Health Bar UI)
            var bossHealthPanel = CreatePanel(
                canvasObj.transform,
                "TopCenter_BossHealthPanel",
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -24f),
                new Vector2(600f, 84f));

            var bossHealthFrame = CreateUiImage(
                bossHealthPanel,
                "Boss_Health_Frame",
                FindSprite(bossTelegraphSprites, "Boss_HUD_Frame") ?? FindSprite(hudSprites, "HUD_Bar_Health"),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0f, -8f),
                new Vector2(460f, 36f),
                preserveAspect: false);

            var bossHealthFill = CreateUiImage(
                bossHealthFrame.transform,
                "Boss_Health_Fill",
                fillSprite,
                new Vector2(0f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(-12f, -12f),
                preserveAspect: false);
            bossHealthFill.color = new Color(0.85f, 0.16f, 0.22f, 0.95f);
            bossHealthFill.type = Image.Type.Filled;
            bossHealthFill.fillMethod = Image.FillMethod.Horizontal;
            bossHealthFill.fillOrigin = (int)Image.OriginHorizontal.Left;
            bossHealthFill.fillAmount = 1f;

            var bossTitleText = CreateUiText(
                bossHealthPanel,
                "Boss_Title_Text",
                "THE BIO-TITAN [PHASE 1]",
                uiFont,
                20,
                TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -2f),
                new Vector2(520f, 28f));

            var bossHealthText = CreateUiText(
                bossHealthPanel,
                "Boss_Health_Text",
                "1200 / 1200",
                uiFont,
                18,
                TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0f, -8f),
                new Vector2(240f, 26f));

            var bossPhase2Badge = CreateUiImage(
                bossHealthPanel,
                "Boss_Phase2_Badge",
                FindSprite(bossTelegraphSprites, "Boss_HUD_Phase2_Badge") ?? FindSprite(hudSprites, "HUD_Warning_Biohazard"),
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(12f, -8f),
                new Vector2(44f, 44f));

            var bossWeakPointBadge = CreateUiImage(
                bossHealthPanel,
                "Boss_WeakPoint_Badge",
                FindSprite(bossTelegraphSprites, "Boss_HUD_WeakPoint_Icon")
                    ?? FindSprite(bossTelegraphSprites, "Telegraph_WeakPoint_Marker")
                    ?? FindSprite(hudSprites, "HUD_Crosshair_Hit"),
                new Vector2(1f, 0.5f),
                new Vector2(1f, 0.5f),
                new Vector2(1f, 0.5f),
                new Vector2(-12f, -8f),
                new Vector2(44f, 44f));

            var objectiveStatusText = CreateUiText(
                canvasObj.transform,
                "Objective_Status_Text",
                "WAVE 1/3: OUTBREAK PERIMETER",
                uiFont,
                16,
                TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -114f),
                new Vector2(680f, 26f));

            // 7. Center_SessionOutcomeOverlay (Stage 3 Win/Loss End Screen)
            var sessionOutcomeOverlay = CreatePanel(
                canvasObj.transform,
                "Center_SessionOutcomeOverlay",
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(760f, 240f));

            var outcomeBannerFrame = CreateUiImage(
                sessionOutcomeOverlay,
                "Outcome_Banner_Frame",
                FindSprite(gateSprites, "Objective_Banner_Frame") ?? FindSprite(hudSprites, "HUD_Bar_Health"),
                new Vector2(0f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                Vector2.zero,
                preserveAspect: false);
            outcomeBannerFrame.color = new Color(0.08f, 0.09f, 0.12f, 0.94f);

            var victoryBadgeSprite = FindSprite(gateSprites, "Badge_Victory_Extraction") ?? FindSprite(hudSprites, "HUD_Warning_Biohazard");
            var defeatBadgeSprite = FindSprite(gateSprites, "Badge_Defeat_Skull") ?? FindSprite(hudSprites, "HUD_Warning_Biohazard");

            var outcomeBadgeIcon = CreateUiImage(
                sessionOutcomeOverlay,
                "Outcome_Badge_Icon",
                victoryBadgeSprite,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -18f),
                new Vector2(72f, 72f));

            var outcomeTitleText = CreateUiText(
                sessionOutcomeOverlay,
                "Outcome_Title_Text",
                "VICTORY — EXTRACTION COMPLETE",
                uiFont,
                28,
                TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0f, -12f),
                new Vector2(700f, 44f));

            var outcomeSubtitleText = CreateUiText(
                sessionOutcomeOverlay,
                "Outcome_Subtitle_Text",
                "STAGE 3 CLEARED | PRESS [R] TO PLAY AGAIN",
                uiFont,
                20,
                TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 24f),
                new Vector2(680f, 34f));

            sessionOutcomeOverlay.gameObject.SetActive(false);

            // 8. Start Menu Overlay (Shown at Play Mode entry, pauses time until Start clicked or Enter pressed)
            var startMenuPanel = CreatePanel(
                canvasObj.transform,
                "StartMenu_Panel",
                Vector2.zero,
                Vector2.one,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                Vector2.zero);

            var startBg = startMenuPanel.gameObject.AddComponent<Image>();
            startBg.color = new Color(0.04f, 0.05f, 0.08f, 0.90f);

            var startTitle = CreateUiText(
                startMenuPanel,
                "Start_Title_Text",
                "DARK ANIME PIXEL SURVIVAL",
                uiFont,
                42,
                TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0f, 120f),
                new Vector2(900f, 64f));
            startTitle.color = new Color(0.96f, 0.25f, 0.35f, 1f);

            var startSubtitle = CreateUiText(
                startMenuPanel,
                "Start_Subtitle_Text",
                "WAVE 1: SHAMBLERS  |  WAVE 2: MUTANTS & CLEANUP FORCE  |  WAVE 3: THE BIO-TITAN",
                uiFont,
                18,
                TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0f, 66f),
                new Vector2(960f, 34f));
            startSubtitle.color = new Color(0.82f, 0.86f, 0.94f, 1f);

            var startControls = CreateUiText(
                startMenuPanel,
                "Start_Controls_Text",
                "[WASD] Move   |   [LMB] Shoot   |   [1/2/3] Weapons   |   [Space] Dodge\n[R] Reload   |   [H] Medkit   |   [C] Craft Ammo   |   [E] Escape Gate",
                uiFont,
                17,
                TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0f, -4f),
                new Vector2(900f, 64f));
            startControls.color = new Color(0.62f, 0.72f, 0.88f, 1f);

            var startBtnRect = CreatePanel(
                startMenuPanel,
                "Start_Button",
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0f, -100f),
                new Vector2(300f, 60f));
            var startBtnImg = startBtnRect.gameObject.AddComponent<Image>();
            startBtnImg.color = new Color(0.86f, 0.18f, 0.28f, 1f);
            var startButton = startBtnRect.gameObject.AddComponent<Button>();
            startButton.targetGraphic = startBtnImg;

            var startBtnText = CreateUiText(
                startBtnRect,
                "Start_Button_Text",
                "BẮT ĐẦU CHƠI [ENTER]",
                uiFont,
                22,
                TextAnchor.MiddleCenter,
                Vector2.zero,
                Vector2.one,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                Vector2.zero);
            startBtnText.color = Color.white;

            var startMenuPresenter = canvasObj.AddComponent<StartMenuPresenter>();
            startMenuPresenter.Configure(startMenuPanel.gameObject, startButton, startSubtitle);
            startMenuPanel.gameObject.SetActive(false); // Hidden in EditMode; StartMenuPresenter enables it on Play

            // 8b. Tactical 3-Card Buff/Debuff Draft Overlay (between 3x3 campaign stages)
            var buffDraftPanel = CreatePanel(
                canvasObj.transform,
                "BuffDraft_Overlay",
                Vector2.zero,
                Vector2.one,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                Vector2.zero);
            var buffDraftBg = buffDraftPanel.gameObject.AddComponent<Image>();
            buffDraftBg.color = new Color(0.03f, 0.04f, 0.08f, 0.92f);

            var draftHeaderText = CreateUiText(
                buffDraftPanel,
                "BuffDraft_Header",
                "CHON THE DOT BIEN CHIEN THUAT",
                uiFont,
                34,
                TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0f, 320f),
                new Vector2(1200f, 54f));
            draftHeaderText.color = new Color(0.98f, 0.80f, 0.15f, 1f);

            var draftMutatorText = CreateUiText(
                buffDraftPanel,
                "BuffDraft_Mutator",
                "DEBUFF MAN HIEN TAI",
                uiFont,
                22,
                TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0f, 260f),
                new Vector2(1200f, 40f));
            draftMutatorText.color = new Color(0.98f, 0.44f, 0.52f, 1f);

            Button[] cardButtons = new Button[3];
            Text[] cardTitles = new Text[3];
            Text[] cardBuffs = new Text[3];
            Text[] cardDebuffs = new Text[3];

            for (int cIdx = 0; cIdx < 3; cIdx++)
            {
                float xPos = (cIdx - 1) * 440f;
                var cardRect = CreatePanel(
                    buffDraftPanel,
                    $"BuffCard_{cIdx + 1}",
                    new Vector2(0.5f, 0.5f),
                    new Vector2(0.5f, 0.5f),
                    new Vector2(0.5f, 0.5f),
                    new Vector2(xPos, -20f),
                    new Vector2(400f, 420f));
                var cardImg = cardRect.gameObject.AddComponent<Image>();
                cardImg.color = new Color(0.09f, 0.12f, 0.20f, 0.96f);
                var cardBtn = cardRect.gameObject.AddComponent<Button>();
                cardBtn.targetGraphic = cardImg;
                cardButtons[cIdx] = cardBtn;

                cardTitles[cIdx] = CreateUiText(
                    cardRect,
                    $"BuffCard_{cIdx + 1}_Title",
                    $"[{cIdx + 1}] THE DOT BIEN",
                    uiFont,
                    22,
                    TextAnchor.MiddleCenter,
                    new Vector2(0.5f, 0.5f),
                    new Vector2(0.5f, 0.5f),
                    new Vector2(0.5f, 0.5f),
                    new Vector2(0f, 145f),
                    new Vector2(360f, 60f));
                cardTitles[cIdx].color = Color.white;

                cardBuffs[cIdx] = CreateUiText(
                    cardRect,
                    $"BuffCard_{cIdx + 1}_Buff",
                    "BUFF: +Sat thuong",
                    uiFont,
                    20,
                    TextAnchor.MiddleCenter,
                    new Vector2(0.5f, 0.5f),
                    new Vector2(0.5f, 0.5f),
                    new Vector2(0.5f, 0.5f),
                    new Vector2(0f, 25f),
                    new Vector2(350f, 110f));
                cardBuffs[cIdx].color = new Color(0.29f, 0.87f, 0.50f, 1f);

                cardDebuffs[cIdx] = CreateUiText(
                    cardRect,
                    $"BuffCard_{cIdx + 1}_Debuff",
                    "DEBUFF: -Mau toi da",
                    uiFont,
                    20,
                    TextAnchor.MiddleCenter,
                    new Vector2(0.5f, 0.5f),
                    new Vector2(0.5f, 0.5f),
                    new Vector2(0.5f, 0.5f),
                    new Vector2(0f, -105f),
                    new Vector2(350f, 110f));
                cardDebuffs[cIdx].color = new Color(0.98f, 0.44f, 0.52f, 1f);
            }

            var buffDraftPresenter = canvasObj.AddComponent<TacticalBuffDraftPresenter>();
            buffDraftPresenter.Configure(
                buffDraftPanel.gameObject,
                draftHeaderText,
                draftMutatorText,
                cardButtons,
                cardTitles,
                cardBuffs,
                cardDebuffs);
            buffDraftPanel.gameObject.SetActive(false);

            // Attach & wire HudPresenter via SerializedObject without strict compile-order coupling
            AttachAndWireHudPresenter(
                canvasObj,
                healthBarFill,
                healthText,
                ammoText,
                equippedWeaponIcon,
                reloadIndicator,
                dodgeIndicator,
                crosshairImage,
                crosshairDefault,
                FindSprite(hudSprites, "HUD_Crosshair_Aim"),
                FindSprite(hudSprites, "HUD_Crosshair_Hit"),
                quickSlot1Image,
                quickSlot2Image,
                quickSlot3Image,
                pistolSprite,
                shotgunSprite,
                smgSprite,
                scrapText,
                medkitText,
                weaponTierText,
                scrapIconImage,
                medkitIconImage,
                bossHealthPanel.gameObject,
                bossHealthFill,
                bossTitleText,
                bossHealthText,
                bossPhase2Badge,
                bossWeakPointBadge,
                objectiveStatusText,
                sessionOutcomeOverlay.gameObject,
                outcomeTitleText,
                outcomeSubtitleText,
                outcomeBadgeIcon,
                victoryBadgeSprite,
                defeatBadgeSprite);

            var hudComp = canvasObj.GetComponent<HudPresenter>();
            if (hudComp != null)
            {
                hudComp.ConfigureStaminaBindings(staminaBarFill, staminaText);
            }

            string hudPrefabPath = $"{UiPrefabsDir}/HUD_Canvas.prefab";
            PrefabUtility.SaveAsPrefabAsset(canvasObj, hudPrefabPath);
            Debug.Log($"[CombatPrototypeSceneBuilder] HUD Canvas built and saved to: {hudPrefabPath}");
        }

        private static RectTransform CreatePanel(
            Transform parent,
            string name,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 sizeDelta)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = sizeDelta;
            return rect;
        }

        private static Image CreateUiImage(
            Transform parent,
            string name,
            Sprite sprite,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 sizeDelta,
            bool preserveAspect = true)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            var rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = sizeDelta;

            var image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.preserveAspect = preserveAspect;
            return image;
        }

        private static Text CreateUiText(
            Transform parent,
            string name,
            string content,
            Font font,
            int fontSize,
            TextAnchor alignment,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 sizeDelta)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            var rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = sizeDelta;

            var text = go.GetComponent<Text>();
            text.text = content;
            text.font = font;
            text.fontSize = fontSize;
            text.fontStyle = FontStyle.Bold;
            text.alignment = alignment;
            text.color = new Color(0.95f, 0.96f, 0.98f, 1f);
            text.raycastTarget = false;
            return text;
        }

        private static Image CreateQuickSlot(
            Transform parent,
            string slotName,
            string weaponChildName,
            float xOffset,
            Sprite slotSprite,
            Sprite weaponSprite)
        {
            var slotImage = CreateUiImage(
                parent,
                slotName,
                slotSprite,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(xOffset, 0f),
                new Vector2(96f, 84f));

            var weaponImage = CreateUiImage(
                slotImage.transform,
                weaponChildName,
                weaponSprite,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(68f, 68f));
            weaponImage.raycastTarget = false;

            return slotImage;
        }

        private static void AttachAndWireHudPresenter(
            GameObject canvasObj,
            Image healthFillImage,
            Text healthText,
            Text ammoText,
            Image weaponIconImage,
            Image reloadIconImage,
            Image dodgeIconImage,
            Image crosshairImage,
            Sprite crosshairDefaultSprite,
            Sprite crosshairAimSprite,
            Sprite crosshairHitSprite,
            Image quickSlot1Image,
            Image quickSlot2Image,
            Image quickSlot3Image,
            Sprite pistolSprite,
            Sprite shotgunSprite,
            Sprite smgSprite,
            Text scrapText,
            Text medkitText,
            Text weaponTierText,
            Image scrapIconImage,
            Image medkitIconImage,
            GameObject bossHudPanel,
            Image bossHealthFillImage,
            Text bossNameAndPhaseText,
            Text bossHealthText,
            Image bossPhase2BadgeImage,
            Image bossWeakPointBadgeImage,
            Text objectiveStatusText,
            GameObject sessionOutcomeOverlayPanel,
            Text sessionOutcomeTitleText,
            Text sessionOutcomeSubtitleText,
            Image sessionOutcomeBadgeImage,
            Sprite victoryBadgeSprite,
            Sprite defeatBadgeSprite)
        {
            var presenterType = FindPresentationComponentType("HudPresenter");
            if (presenterType == null)
            {
                Debug.LogWarning("[CombatPrototypeSceneBuilder] HudPresenter type not found yet; HUD_Canvas created without HudPresenter attached.");
                return;
            }

            var presenter = canvasObj.GetComponent(presenterType) ?? canvasObj.AddComponent(presenterType);
            var so = new SerializedObject(presenter);
            SetSerializedObjectRef(so, "_healthFillImage", healthFillImage);
            SetSerializedObjectRef(so, "_healthText", healthText);
            SetSerializedObjectRef(so, "_ammoText", ammoText);
            SetSerializedObjectRef(so, "_weaponIconImage", weaponIconImage);
            SetSerializedObjectRef(so, "_reloadIconImage", reloadIconImage);
            SetSerializedObjectRef(so, "_dodgeIconImage", dodgeIconImage);
            SetSerializedObjectRef(so, "_crosshairImage", crosshairImage);
            SetSerializedObjectRef(so, "_crosshairDefaultSprite", crosshairDefaultSprite);
            SetSerializedObjectRef(so, "_crosshairAimSprite", crosshairAimSprite);
            SetSerializedObjectRef(so, "_crosshairHitSprite", crosshairHitSprite);
            SetSerializedObjectRef(so, "_quickSlot1Image", quickSlot1Image);
            SetSerializedObjectRef(so, "_quickSlot2Image", quickSlot2Image);
            SetSerializedObjectRef(so, "_quickSlot3Image", quickSlot3Image);
            SetSerializedObjectRef(so, "_pistolSprite", pistolSprite);
            SetSerializedObjectRef(so, "_shotgunSprite", shotgunSprite);
            SetSerializedObjectRef(so, "_smgSprite", smgSprite);
            SetSerializedObjectRef(so, "_scrapText", scrapText);
            SetSerializedObjectRef(so, "_medkitText", medkitText);
            SetSerializedObjectRef(so, "_weaponTierText", weaponTierText);
            SetSerializedObjectRef(so, "_scrapIconImage", scrapIconImage);
            SetSerializedObjectRef(so, "_medkitIconImage", medkitIconImage);
            SetSerializedObjectRef(so, "_bossHudPanel", bossHudPanel);
            SetSerializedObjectRef(so, "_bossHealthFillImage", bossHealthFillImage);
            SetSerializedObjectRef(so, "_bossNameAndPhaseText", bossNameAndPhaseText);
            SetSerializedObjectRef(so, "_bossHealthText", bossHealthText);
            SetSerializedObjectRef(so, "_bossPhase2BadgeImage", bossPhase2BadgeImage);
            SetSerializedObjectRef(so, "_bossWeakPointBadgeImage", bossWeakPointBadgeImage);
            SetSerializedObjectRef(so, "_objectiveStatusText", objectiveStatusText);
            SetSerializedObjectRef(so, "_sessionOutcomeOverlayPanel", sessionOutcomeOverlayPanel);
            SetSerializedObjectRef(so, "_sessionOutcomeTitleText", sessionOutcomeTitleText);
            SetSerializedObjectRef(so, "_sessionOutcomeSubtitleText", sessionOutcomeSubtitleText);
            SetSerializedObjectRef(so, "_sessionOutcomeBadgeImage", sessionOutcomeBadgeImage);
            SetSerializedObjectRef(so, "_victoryBadgeSprite", victoryBadgeSprite);
            SetSerializedObjectRef(so, "_defeatBadgeSprite", defeatBadgeSprite);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(presenter);
        }

        private static void SetSerializedObjectRef(SerializedObject so, string propertyName, UnityEngine.Object value)
        {
            var prop = so.FindProperty(propertyName);
            if (prop != null)
            {
                prop.objectReferenceValue = value;
            }
            else
            {
                Debug.LogWarning($"[CombatPrototypeSceneBuilder] Serialized property '{propertyName}' not found on {so.targetObject.GetType().Name}.");
            }
        }

        private static Type FindPresentationComponentType(string typeName)
        {
            var direct = Type.GetType($"GameZombie.Presentation.{typeName}, GameZombie.Presentation");
            if (direct != null) return direct;

            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                var found = asm.GetTypes().FirstOrDefault(t => t.Name == typeName && typeof(Component).IsAssignableFrom(t));
                if (found != null) return found;
            }

            return null;
        }

        private static void CreateWall(GameObject root, string name, Vector2 pos, Vector2 size)
        {
            var wall = new GameObject(name);
            wall.transform.SetParent(root.transform);
            wall.transform.position = new Vector3(pos.x, pos.y, 0f);
            var col = wall.AddComponent<BoxCollider2D>();
            col.size = size;
        }

        private static Sprite FindSprite(Dictionary<string, Sprite> dict, string key)
        {
            return dict != null && dict.TryGetValue(key, out var s) ? s : null;
        }
    }
}
