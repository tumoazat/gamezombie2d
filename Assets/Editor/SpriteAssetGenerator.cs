using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace GameZombie.Editor
{
    public static class SpriteAssetGenerator
    {
        [Serializable]
        public class SpriteJsonEntry
        {
            public string name;
            public int col;
            public int row;
            public float x;
            public float y;
            public float width;
            public float height;
            public float pivotX;
            public float pivotY;
            public string category;
            public string animTag;
            public bool loop;
        }

        [Serializable]
        public class SheetMetadataJson
        {
            public string texture;
            public int ppu;
            public int cellWidth;
            public int cellHeight;
            public List<SpriteJsonEntry> sprites;
        }

        [MenuItem("Tools/Process Phase Sprites and Animations")]
        public static void SliceAndCreateAnimations()
        {
            Debug.Log("[SpriteAssetGenerator] Starting sprite slicing and animation generation...");

            string[] sheetConfigs = new string[]
            {
                "Assets/Art/Characters/Player/player_spritesheet.json",
                "Assets/Art/Characters/Zombies/zombies_spritesheet.json",
                "Assets/Art/Characters/Zombies/phase4_mutated_zombies_spritesheet.json",
                "Assets/Art/Characters/Boss/boss_giant_spritesheet.json",
                "Assets/Art/Characters/CleanupForce/cleanup_soldier_spritesheet.json",
                "Assets/Art/VFX/combat_vfx_spritesheet.json",
                "Assets/Art/VFX/boss_telegraph_hud_spritesheet.json",
                "Assets/Art/VFX/phase4_hazards_spritesheet.json",
                "Assets/Art/Environment/environment_tiles_spritesheet.json",
                "Assets/Art/Environment/environment_props_spritesheet.json",
                "Assets/Art/Environment/final_escape_gate_ui_spritesheet.json",
                "Assets/Art/Environment/Tiles/environment_tiles_sheet.json",
                "Assets/Art/Environment/Props/environment_props_sheet.json",
                "Assets/Art/UI/hud_ui_spritesheet.json",
                "Assets/Art/Weapons/weapons_spritesheet.json",
                "Assets/Art/Outpost/phase4_outpost_loot_spritesheet.json"
            };

            foreach (var jsonPath in sheetConfigs)
            {
                SliceFromMetadataJson(jsonPath);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            // Create Animation Clips and Animator Controllers
            CreatePlayerAnimations();
            CreateZombieAnimations();
            CreateBossAnimations();
            CreateCleanupSoldierAnimations();
            CreateEnvironmentTileAssets();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[SpriteAssetGenerator] ALL SPRITES, ANIMATIONS, AND CONTROLLERS SUCCESSFULLY GENERATED!");
        }

        public static bool EnsureSlicedFromMetadataJson(string jsonPath)
        {
            if (!TryLoadMetadata(jsonPath, out var meta, out string texturePath))
            {
                return false;
            }

            if (IsTextureSlicedWithExpectedSettings(texturePath, meta))
            {
                return false;
            }

            return SliceTexture(texturePath, meta);
        }

        public static bool SliceFromMetadataJson(string jsonPath)
        {
            if (!TryLoadMetadata(jsonPath, out var meta, out string texturePath))
            {
                return false;
            }

            return SliceTexture(texturePath, meta);
        }

        private static bool TryLoadMetadata(string jsonPath, out SheetMetadataJson meta, out string texturePath)
        {
            meta = null;
            texturePath = null;

            if (string.IsNullOrEmpty(jsonPath) || !File.Exists(jsonPath))
            {
                Debug.LogWarning($"[SpriteAssetGenerator] Metadata file not found: {jsonPath}");
                return false;
            }

            meta = JsonUtility.FromJson<SheetMetadataJson>(File.ReadAllText(jsonPath));
            if (meta == null || meta.sprites == null || string.IsNullOrEmpty(meta.texture))
            {
                Debug.LogWarning($"[SpriteAssetGenerator] Invalid metadata JSON: {jsonPath}");
                return false;
            }

            string dir = Path.GetDirectoryName(jsonPath)?.Replace("\\", "/") ?? "Assets";
            texturePath = $"{dir}/{meta.texture}";
            return true;
        }

        private static bool IsTextureSlicedWithExpectedSettings(string textureAssetPath, SheetMetadataJson meta)
        {
            var importer = AssetImporter.GetAtPath(textureAssetPath) as TextureImporter;
            if (importer == null)
            {
                return false;
            }

            int expectedPpu = meta.ppu > 0 ? meta.ppu : 16;
            if (importer.textureType != TextureImporterType.Sprite ||
                importer.spriteImportMode != SpriteImportMode.Multiple ||
                !Mathf.Approximately(importer.spritePixelsPerUnit, expectedPpu) ||
                importer.filterMode != FilterMode.Point ||
                importer.textureCompression != TextureImporterCompression.Uncompressed ||
                importer.mipmapEnabled ||
                importer.wrapMode != TextureWrapMode.Clamp)
            {
                return false;
            }

            var expectedNames = new HashSet<string>(
                meta.sprites
                    .Where(s => s != null && !string.IsNullOrEmpty(s.name) && !s.name.Contains("Empty"))
                    .Select(s => s.name));

            var actualSprites = AssetDatabase.LoadAllAssetsAtPath(textureAssetPath).OfType<Sprite>().ToArray();
            if (actualSprites.Length < expectedNames.Count)
            {
                return false;
            }

            var actualNames = new HashSet<string>(actualSprites.Select(s => s.name));
            return expectedNames.All(actualNames.Contains);
        }

        private static bool SliceTexture(string textureAssetPath, SheetMetadataJson meta)
        {
            var importer = AssetImporter.GetAtPath(textureAssetPath) as TextureImporter;
            if (importer == null && File.Exists(textureAssetPath))
            {
                AssetDatabase.ImportAsset(textureAssetPath, ImportAssetOptions.ForceUpdate);
                importer = AssetImporter.GetAtPath(textureAssetPath) as TextureImporter;
            }

            if (importer == null)
            {
                Debug.LogError($"[SpriteAssetGenerator] Failed to find TextureImporter at: {textureAssetPath}");
                return false;
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = meta.ppu > 0 ? meta.ppu : 16;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.alphaIsTransparency = true;

            var metas = new List<SpriteMetaData>();
            foreach (var sp in meta.sprites)
            {
                if (sp == null || string.IsNullOrEmpty(sp.name) || sp.name.Contains("Empty")) continue;

                var sm = new SpriteMetaData
                {
                    name = sp.name,
                    rect = new Rect(sp.x, sp.y, sp.width, sp.height),
                    alignment = (int)SpriteAlignment.Custom,
                    pivot = new Vector2(sp.pivotX, sp.pivotY)
                };
                metas.Add(sm);
            }

#pragma warning disable CS0618
            importer.spritesheet = metas.ToArray();
#pragma warning restore CS0618

            EditorUtility.SetDirty(importer);
            importer.SaveAndReimport();
            Debug.Log($"[SpriteAssetGenerator] Sliced {metas.Count} sprites in {textureAssetPath}");
            return true;
        }

        private static void CreatePlayerAnimations()
        {
            string animDir = "Assets/Animations/Player";
            Directory.CreateDirectory(animDir);

            string texturePath = "Assets/Art/Characters/Player/player_spritesheet.png";
            var sprites = AssetDatabase.LoadAllAssetsAtPath(texturePath).OfType<Sprite>().ToDictionary(s => s.name);

            // 1. Idle clips
            var idleDownClip = CreateClip(animDir, "Player_Idle_Down", GetSprites(sprites, "Player_Idle_Down"), 6, true);
            var idleSideClip = CreateClip(animDir, "Player_Idle_Side", GetSprites(sprites, "Player_Idle_Side"), 6, true);
            var idleUpClip = CreateClip(animDir, "Player_Idle_Up", GetSprites(sprites, "Player_Idle_Up"), 6, true);
            CreateClip(animDir, "Player_Idle_ThreeQuarter", GetSprites(sprites, "Player_Idle_ThreeQuarter"), 6, true);

            // 2. Run clips
            var runDownClip = CreateClip(animDir, "Player_Run_Down", GetSprites(sprites, "Player_Run_Down_0", "Player_Run_Down_1", "Player_Run_Down_2", "Player_Run_Down_3"), 8, true);
            var runSideClip = CreateClip(animDir, "Player_Run_Side", GetSprites(sprites, "Player_Run_Side_0", "Player_Run_Side_1", "Player_Run_Side_2", "Player_Run_Side_3"), 8, true);
            var runUpClip = CreateClip(animDir, "Player_Run_Up", GetSprites(sprites, "Player_Run_Up_0", "Player_Run_Up_1", "Player_Run_Up_2", "Player_Run_Up_3"), 8, true);

            // 3. Combat clips
            var shootClip = CreateClip(animDir, "Player_Shoot_Side", GetSprites(sprites, "Player_Shoot_Side_0", "Player_Shoot_Side_1", "Player_Shoot_Side_2", "Player_Shoot_Side_3"), 12, false);
            var dodgeClip = CreateClip(animDir, "Player_Dodge", GetSprites(sprites, "Player_Dodge_0", "Player_Dodge_1", "Player_Dodge_2", "Player_Dodge_3", "Player_Dodge_4"), 12, false);

            // 4. Controller (PlayerActionState: Exploring=0, Aiming=1, Shooting=2, Dodging=3, Interacting=4, Hurt=5, Dead=6)
            string controllerPath = $"{animDir}/PlayerAnimator.controller";
            var controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            controller.AddParameter("ActionState", AnimatorControllerParameterType.Int);
            controller.AddParameter("DodgeTrigger", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("IsMoving", AnimatorControllerParameterType.Bool);
            controller.AddParameter(new AnimatorControllerParameter
            {
                name = "FacingX",
                type = AnimatorControllerParameterType.Float,
                defaultFloat = 0f
            });
            controller.AddParameter(new AnimatorControllerParameter
            {
                name = "FacingY",
                type = AnimatorControllerParameterType.Float,
                defaultFloat = -1f
            });

            var rootStateMachine = controller.layers[0].stateMachine;

            var idleTree = CreateDirectionalBlendTree("IdleTree", controller, idleDownClip, idleSideClip, idleUpClip);
            var runTree = CreateDirectionalBlendTree("RunTree", controller, runDownClip, runSideClip, runUpClip);

            var idleState = rootStateMachine.AddState("Idle", new Vector3(200, 0, 0));
            idleState.motion = idleTree;
            rootStateMachine.defaultState = idleState;

            var runState = rootStateMachine.AddState("Run", new Vector3(200, 100, 0));
            runState.motion = runTree;

            var shootState = rootStateMachine.AddState("Shoot", new Vector3(450, 0, 0));
            shootState.motion = shootClip;

            var dodgeState = rootStateMachine.AddState("Dodge", new Vector3(200, -100, 0));
            dodgeState.motion = dodgeClip;

            // Idle <-> Run driven by IsMoving (valid in Exploring=0 and Aiming=1)
            var tRun = idleState.AddTransition(runState);
            tRun.hasExitTime = false;
            tRun.duration = 0f;
            tRun.AddCondition(AnimatorConditionMode.If, 0, "IsMoving");

            var tIdle = runState.AddTransition(idleState);
            tIdle.hasExitTime = false;
            tIdle.duration = 0f;
            tIdle.AddCondition(AnimatorConditionMode.IfNot, 0, "IsMoving");

            // Any -> Dodge via DodgeTrigger
            var anyToDodge = rootStateMachine.AddAnyStateTransition(dodgeState);
            anyToDodge.hasExitTime = false;
            anyToDodge.duration = 0f;
            anyToDodge.canTransitionToSelf = false;
            anyToDodge.AddCondition(AnimatorConditionMode.If, 0, "DodgeTrigger");

            var dodgeToIdle = dodgeState.AddTransition(idleState);
            dodgeToIdle.hasExitTime = true;
            dodgeToIdle.exitTime = 1f;
            dodgeToIdle.duration = 0f;
            dodgeToIdle.AddCondition(AnimatorConditionMode.IfNot, 0, "IsMoving");

            var dodgeToRun = dodgeState.AddTransition(runState);
            dodgeToRun.hasExitTime = true;
            dodgeToRun.exitTime = 1f;
            dodgeToRun.duration = 0f;
            dodgeToRun.AddCondition(AnimatorConditionMode.If, 0, "IsMoving");

            // Any -> Shoot (ActionState == 2: Shooting)
            var anyToShoot = rootStateMachine.AddAnyStateTransition(shootState);
            anyToShoot.hasExitTime = false;
            anyToShoot.duration = 0f;
            anyToShoot.canTransitionToSelf = false;
            anyToShoot.AddCondition(AnimatorConditionMode.Equals, 2, "ActionState");

            var shootToIdle = shootState.AddTransition(idleState);
            shootToIdle.hasExitTime = true;
            shootToIdle.exitTime = 0.8f;
            shootToIdle.duration = 0f;
            shootToIdle.AddCondition(AnimatorConditionMode.NotEqual, 2, "ActionState");
            shootToIdle.AddCondition(AnimatorConditionMode.IfNot, 0, "IsMoving");

            var shootToRun = shootState.AddTransition(runState);
            shootToRun.hasExitTime = true;
            shootToRun.exitTime = 0.8f;
            shootToRun.duration = 0f;
            shootToRun.AddCondition(AnimatorConditionMode.NotEqual, 2, "ActionState");
            shootToRun.AddCondition(AnimatorConditionMode.If, 0, "IsMoving");

            EditorUtility.SetDirty(controller);
            Debug.Log($"[SpriteAssetGenerator] Player Animator Controller created at: {controllerPath}");
        }

        private static BlendTree CreateDirectionalBlendTree(
            string treeName,
            AnimatorController controller,
            AnimationClip downClip,
            AnimationClip sideClip,
            AnimationClip upClip)
        {
            var tree = new BlendTree
            {
                name = treeName,
                blendType = BlendTreeType.SimpleDirectional2D,
                blendParameter = "FacingX",
                blendParameterY = "FacingY",
                useAutomaticThresholds = false
            };

            if (downClip != null) tree.AddChild(downClip, new Vector2(0f, -1f));
            if (sideClip != null) tree.AddChild(sideClip, new Vector2(1f, 0f));
            if (upClip != null) tree.AddChild(upClip, new Vector2(0f, 1f));

            tree.hideFlags = HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(tree, controller);
            return tree;
        }

        private struct StateClipEntry
        {
            public string StateName;
            public int StateValue;
            public AnimationClip Clip;
            public Vector3 Position;
            public bool UseAttackSpeedParameter;
        }

        private static void CreateZombieAnimations()
        {
            string animDir = "Assets/Animations/Zombies";
            Directory.CreateDirectory(animDir);

            string texturePath = "Assets/Art/Characters/Zombies/zombies_spritesheet.png";
            var sprites = AssetDatabase.LoadAllAssetsAtPath(texturePath).OfType<Sprite>().ToDictionary(s => s.name);

            string mutatedTexturePath = "Assets/Art/Characters/Zombies/phase4_mutated_zombies_spritesheet.png";
            foreach (var sp in AssetDatabase.LoadAllAssetsAtPath(mutatedTexturePath).OfType<Sprite>())
            {
                sprites[sp.name] = sp;
            }

            // Shambler (Telegraph: 0.60s, Active: 0.20s, Recovery: 0.80s, Stagger: 0.50s)
            // Note: zombies_spritesheet lacks dedicated Shambler Attack sprites; Telegraph/Active/Recovery use Walk_0..1 fallback until art is added.
            var shamblerWalk = CreateClip(animDir, "Zombie_Shambler_Walk", GetSprites(sprites,
                "Zombie_Shambler_Walk_0", "Zombie_Shambler_Walk_1", "Zombie_Shambler_Walk_2",
                "Zombie_Shambler_Walk_3", "Zombie_Shambler_Walk_4", "Zombie_Shambler_Walk_5"), 6, true);
            var shamblerTelegraph = CreateTimedClip(animDir, "Zombie_Shambler_Telegraph",
                GetSprites(sprites, "Zombie_Shambler_Walk_0"), new[] { 0f }, 0.60f, false);
            var shamblerActive = CreateTimedClip(animDir, "Zombie_Shambler_Active",
                GetSprites(sprites, "Zombie_Shambler_Walk_1"), new[] { 0f }, 0.20f, false);
            var shamblerRecovery = CreateTimedClip(animDir, "Zombie_Shambler_Recovery",
                GetSprites(sprites, "Zombie_Shambler_Walk_0"), new[] { 0f }, 0.80f, false);
            var shamblerHurt = CreateClip(animDir, "Zombie_Shambler_Hurt", GetSprites(sprites, "Zombie_Shambler_Hurt_0", "Zombie_Shambler_Hurt_1"), 4, false);
            var shamblerDeath = CreateClip(animDir, "Zombie_Shambler_Death", GetSprites(sprites, "Zombie_Shambler_Death_0", "Zombie_Shambler_Death_1"), 4, false);

            // Runner (Telegraph: 0.35s, Active: 0.15s, Recovery: 1.20s, Stagger: 0.50s)
            // Note: zombies_spritesheet lacks dedicated Runner Hurt sprites; Stagger uses Walk_0 fallback alongside hit-flash VFX.
            var runnerWalk = CreateClip(animDir, "Zombie_Runner_Walk", GetSprites(sprites,
                "Zombie_Runner_Walk_0", "Zombie_Runner_Walk_1", "Zombie_Runner_Walk_2",
                "Zombie_Runner_Walk_3", "Zombie_Runner_Walk_4", "Zombie_Runner_Walk_5"), 10, true);
            var runnerTelegraph = CreateTimedClip(animDir, "Zombie_Runner_Telegraph",
                GetSprites(sprites, "Zombie_Runner_Attack_0"), new[] { 0f }, 0.35f, false);
            var runnerActive = CreateTimedClip(animDir, "Zombie_Runner_Active",
                GetSprites(sprites, "Zombie_Runner_Attack_1"), new[] { 0f }, 0.15f, false);
            CreateTimedClip(animDir, "Zombie_Runner_Attack",
                GetSprites(sprites, "Zombie_Runner_Attack_0", "Zombie_Runner_Attack_1"), new[] { 0f, 0.35f }, 0.50f, false);
            var runnerRecovery = CreateTimedClip(animDir, "Zombie_Runner_Recovery",
                GetSprites(sprites, "Zombie_Runner_Walk_0"), new[] { 0f }, 1.20f, false);
            var runnerStagger = CreateTimedClip(animDir, "Zombie_Runner_Stagger",
                GetSprites(sprites, "Zombie_Runner_Walk_0"), new[] { 0f }, 0.50f, false);
            var runnerDeath = CreateClip(animDir, "Zombie_Runner_Death", GetSprites(sprites, "Zombie_Runner_Death_0", "Zombie_Runner_Death_1"), 6, false);

            // Tank (Telegraph: 0.90s, Active: 0.30s, Recovery: 1.50s, Stagger: 0.50s)
            // Note: zombies_spritesheet lacks dedicated Tank Hurt sprites; Stagger uses Walk_0 fallback alongside hit-flash VFX.
            var tankWalk = CreateClip(animDir, "Zombie_Tank_Walk", GetSprites(sprites,
                "Zombie_Tank_Walk_0", "Zombie_Tank_Walk_1", "Zombie_Tank_Walk_2",
                "Zombie_Tank_Walk_3", "Zombie_Tank_Walk_4", "Zombie_Tank_Walk_5"), 5, true);
            var tankTelegraph = CreateTimedClip(animDir, "Zombie_Tank_Telegraph",
                GetSprites(sprites, "Zombie_Tank_Attack_0"), new[] { 0f }, 0.90f, false);
            var tankActive = CreateTimedClip(animDir, "Zombie_Tank_Active",
                GetSprites(sprites, "Zombie_Tank_Attack_1"), new[] { 0f }, 0.30f, false);
            CreateTimedClip(animDir, "Zombie_Tank_Attack",
                GetSprites(sprites, "Zombie_Tank_Attack_0", "Zombie_Tank_Attack_1"), new[] { 0f, 0.90f }, 1.20f, false);
            var tankRecovery = CreateTimedClip(animDir, "Zombie_Tank_Recovery",
                GetSprites(sprites, "Zombie_Tank_Walk_0"), new[] { 0f }, 1.50f, false);
            var tankStagger = CreateTimedClip(animDir, "Zombie_Tank_Stagger",
                GetSprites(sprites, "Zombie_Tank_Walk_0"), new[] { 0f }, 0.50f, false);
            var tankDeath = CreateClip(animDir, "Zombie_Tank_Death", GetSprites(sprites, "Zombie_Tank_Death_0", "Zombie_Tank_Death_1"), 4, false);

            // Base Controller (Shambler default, strictly driven by Domain ZombieBehaviorState int)
            // ZombieBehaviorState: Idle=0, Alert=1, Chase=2, Approach=3, Telegraph=4, Active=5, Recovery=6, Stagger=7, Dead=8
            string controllerPath = $"{animDir}/ZombieAnimator.controller";
            var baseController = CreateStateDrivenController(
                controllerPath,
                "BehaviorState",
                new[]
                {
                    new StateClipEntry { StateName = "Locomotion", StateValue = 0, Clip = shamblerWalk, Position = new Vector3(200, 0, 0) },
                    new StateClipEntry { StateName = "Telegraph", StateValue = 4, Clip = shamblerTelegraph, Position = new Vector3(450, -60, 0) },
                    new StateClipEntry { StateName = "Active", StateValue = 5, Clip = shamblerActive, Position = new Vector3(450, 20, 0) },
                    new StateClipEntry { StateName = "Recovery", StateValue = 6, Clip = shamblerRecovery, Position = new Vector3(450, 100, 0) },
                    new StateClipEntry { StateName = "Stagger", StateValue = 7, Clip = shamblerHurt, Position = new Vector3(200, 120, 0) },
                    new StateClipEntry { StateName = "Death", StateValue = 8, Clip = shamblerDeath, Position = new Vector3(200, 220, 0) }
                },
                includeAttackSpeedParam: false,
                extraLocomotionStates: new[] { 1, 2, 3 });

            // Role-specific Override Controllers so Runner & Tank use their own clips and timings
            CreateZombieOverrideController($"{animDir}/ZombieRunnerAnimator.overrideController", baseController,
                (shamblerWalk, runnerWalk),
                (shamblerTelegraph, runnerTelegraph),
                (shamblerActive, runnerActive),
                (shamblerRecovery, runnerRecovery),
                (shamblerHurt, runnerStagger),
                (shamblerDeath, runnerDeath));

            CreateZombieOverrideController($"{animDir}/ZombieTankAnimator.overrideController", baseController,
                (shamblerWalk, tankWalk),
                (shamblerTelegraph, tankTelegraph),
                (shamblerActive, tankActive),
                (shamblerRecovery, tankRecovery),
                (shamblerHurt, tankStagger),
                (shamblerDeath, tankDeath));

            if (sprites.ContainsKey("Zombie_AcidSpitter_Walk_0"))
            {
                var spitterWalk = CreateClip(animDir, "Zombie_AcidSpitter_Walk", GetSprites(sprites,
                    "Zombie_AcidSpitter_Walk_0", "Zombie_AcidSpitter_Walk_1", "Zombie_AcidSpitter_Walk_2"), 6, true);
                var spitterTelegraph = CreateTimedClip(animDir, "Zombie_AcidSpitter_Telegraph",
                    GetSprites(sprites, "Zombie_AcidSpitter_Attack_0"), new[] { 0f }, 0.55f, false);
                var spitterActive = CreateTimedClip(animDir, "Zombie_AcidSpitter_Active",
                    GetSprites(sprites, "Zombie_AcidSpitter_Attack_1"), new[] { 0f }, 0.25f, false);
                CreateTimedClip(animDir, "Zombie_AcidSpitter_Attack",
                    GetSprites(sprites, "Zombie_AcidSpitter_Attack_0", "Zombie_AcidSpitter_Attack_1"), new[] { 0f, 0.55f }, 0.80f, false);
                var spitterRecovery = CreateTimedClip(animDir, "Zombie_AcidSpitter_Recovery",
                    GetSprites(sprites, "Zombie_AcidSpitter_Walk_0"), new[] { 0f }, 1.10f, false);
                var spitterStagger = CreateTimedClip(animDir, "Zombie_AcidSpitter_Stagger",
                    GetSprites(sprites, "Zombie_AcidSpitter_Walk_0"), new[] { 0f }, 0.50f, false);
                var spitterDeath = CreateClip(animDir, "Zombie_AcidSpitter_Death", GetSprites(sprites, "Zombie_AcidSpitter_Death_0"), 4, false);

                CreateZombieOverrideController($"{animDir}/ZombieAcidSpitterAnimator.overrideController", baseController,
                    (shamblerWalk, spitterWalk),
                    (shamblerTelegraph, spitterTelegraph),
                    (shamblerActive, spitterActive),
                    (shamblerRecovery, spitterRecovery),
                    (shamblerHurt, spitterStagger),
                    (shamblerDeath, spitterDeath));
            }

            if (sprites.ContainsKey("Zombie_ArmoredJuggernaut_Walk_0"))
            {
                var juggernautWalk = CreateClip(animDir, "Zombie_ArmoredJuggernaut_Walk", GetSprites(sprites,
                    "Zombie_ArmoredJuggernaut_Walk_0", "Zombie_ArmoredJuggernaut_Walk_1", "Zombie_ArmoredJuggernaut_Walk_2"), 5, true);
                var juggernautTelegraph = CreateTimedClip(animDir, "Zombie_ArmoredJuggernaut_Telegraph",
                    GetSprites(sprites, "Zombie_ArmoredJuggernaut_Attack_0"), new[] { 0f }, 0.95f, false);
                var juggernautActive = CreateTimedClip(animDir, "Zombie_ArmoredJuggernaut_Active",
                    GetSprites(sprites, "Zombie_ArmoredJuggernaut_Attack_1"), new[] { 0f }, 0.35f, false);
                CreateTimedClip(animDir, "Zombie_ArmoredJuggernaut_Attack",
                    GetSprites(sprites, "Zombie_ArmoredJuggernaut_Attack_0", "Zombie_ArmoredJuggernaut_Attack_1"), new[] { 0f, 0.95f }, 1.30f, false);
                var juggernautRecovery = CreateTimedClip(animDir, "Zombie_ArmoredJuggernaut_Recovery",
                    GetSprites(sprites, "Zombie_ArmoredJuggernaut_Walk_0"), new[] { 0f }, 1.50f, false);
                var juggernautStagger = CreateTimedClip(animDir, "Zombie_ArmoredJuggernaut_Stagger",
                    GetSprites(sprites, "Zombie_ArmoredJuggernaut_Walk_0"), new[] { 0f }, 0.50f, false);
                var juggernautDeath = CreateClip(animDir, "Zombie_ArmoredJuggernaut_Death", GetSprites(sprites, "Zombie_ArmoredJuggernaut_Death_0"), 4, false);

                CreateZombieOverrideController($"{animDir}/ZombieArmoredJuggernautAnimator.overrideController", baseController,
                    (shamblerWalk, juggernautWalk),
                    (shamblerTelegraph, juggernautTelegraph),
                    (shamblerActive, juggernautActive),
                    (shamblerRecovery, juggernautRecovery),
                    (shamblerHurt, juggernautStagger),
                    (shamblerDeath, juggernautDeath));
            }

            Debug.Log($"[SpriteAssetGenerator] Zombie Animator Controller and role overrides created at: {animDir}");
        }

        private static void CreateBossAnimations()
        {
            string animDir = "Assets/Animations/Boss";
            Directory.CreateDirectory(animDir);

            string texturePath = "Assets/Art/Characters/Boss/boss_giant_spritesheet.png";
            var sprites = AssetDatabase.LoadAllAssetsAtPath(texturePath).OfType<Sprite>().ToDictionary(s => s.name);

            var idleClip = CreateClip(animDir, "Boss_Idle", GetSprites(sprites, "Boss_Idle_0", "Boss_Idle_1"), 4, true);
            // Ground Slam: 1.2s telegraph (Boss_Slam_0) followed by slam impact (Boss_Slam_1) per giant-boss-encounter.md
            var slamClip = CreateTimedClip(animDir, "Boss_Slam", GetSprites(sprites, "Boss_Slam_0", "Boss_Slam_1"), new[] { 0f, 1.2f }, 1.6f, false);
            var sweepClip = CreateClip(animDir, "Boss_Sweep", GetSprites(sprites, "Boss_Sweep_0", "Boss_Sweep_1"), 4, false);
            var enragedClip = CreateClip(animDir, "Boss_Enraged", GetSprites(sprites, "Boss_Enraged"), 4, true);
            var deathClip = CreateClip(animDir, "Boss_Death", GetSprites(sprites, "Boss_Death"), 2, false);

            // Boss BehaviorState contract: 0=Idle, 1=Slam, 2=Sweep, 3=Enraged, 4=Death; AttackSpeed=1.0 (Phase 1) or 1.25 (Phase 2 Enraged)
            string controllerPath = $"{animDir}/BossAnimator.controller";
            CreateStateDrivenController(
                controllerPath,
                "BehaviorState",
                new[]
                {
                    new StateClipEntry { StateName = "Boss_Idle", StateValue = 0, Clip = idleClip, Position = new Vector3(200, 0, 0) },
                    new StateClipEntry { StateName = "Boss_Slam", StateValue = 1, Clip = slamClip, Position = new Vector3(450, -60, 0), UseAttackSpeedParameter = true },
                    new StateClipEntry { StateName = "Boss_Sweep", StateValue = 2, Clip = sweepClip, Position = new Vector3(450, 40, 0), UseAttackSpeedParameter = true },
                    new StateClipEntry { StateName = "Boss_Enraged", StateValue = 3, Clip = enragedClip, Position = new Vector3(200, 120, 0) },
                    new StateClipEntry { StateName = "Boss_Death", StateValue = 4, Clip = deathClip, Position = new Vector3(200, 220, 0) }
                },
                includeAttackSpeedParam: true);

            Debug.Log($"[SpriteAssetGenerator] Boss Animator Controller created at: {controllerPath}");
        }

        private static void CreateCleanupSoldierAnimations()
        {
            string animDir = "Assets/Animations/CleanupForce";
            Directory.CreateDirectory(animDir);

            string texturePath = "Assets/Art/Characters/CleanupForce/cleanup_soldier_spritesheet.png";
            var sprites = AssetDatabase.LoadAllAssetsAtPath(texturePath).OfType<Sprite>().ToDictionary(s => s.name);

            var walkClip = CreateClip(animDir, "Soldier_Walk", GetSprites(sprites, "Soldier_Walk_0", "Soldier_Walk_1", "Soldier_Walk_2", "Soldier_Walk_3"), 8, true);
            var aimClip = CreateClip(animDir, "Soldier_Aim", GetSprites(sprites, "Soldier_Aim_0", "Soldier_Aim_1"), 4, true);
            var fireClip = CreateClip(animDir, "Soldier_Fire", GetSprites(sprites, "Soldier_Fire_0", "Soldier_Fire_1"), 8, false);
            var hurtClip = CreateClip(animDir, "Soldier_Hurt", GetSprites(sprites, "Soldier_Hurt_0", "Soldier_Hurt_1"), 6, false);
            var deathClip = CreateClip(animDir, "Soldier_Death", GetSprites(sprites, "Soldier_Death_0", "Soldier_Death_1"), 4, false);

            // Cleanup Soldier BehaviorState contract: 0=Walk, 1=Aim, 2=Fire, 3=Hurt, 4=Death
            string controllerPath = $"{animDir}/CleanupSoldierAnimator.controller";
            CreateStateDrivenController(
                controllerPath,
                "BehaviorState",
                new[]
                {
                    new StateClipEntry { StateName = "Soldier_Walk", StateValue = 0, Clip = walkClip, Position = new Vector3(200, 0, 0) },
                    new StateClipEntry { StateName = "Soldier_Aim", StateValue = 1, Clip = aimClip, Position = new Vector3(450, -40, 0) },
                    new StateClipEntry { StateName = "Soldier_Fire", StateValue = 2, Clip = fireClip, Position = new Vector3(450, 60, 0) },
                    new StateClipEntry { StateName = "Soldier_Hurt", StateValue = 3, Clip = hurtClip, Position = new Vector3(200, 120, 0) },
                    new StateClipEntry { StateName = "Soldier_Death", StateValue = 4, Clip = deathClip, Position = new Vector3(200, 220, 0) }
                },
                includeAttackSpeedParam: false);

            Debug.Log($"[SpriteAssetGenerator] Cleanup Soldier Animator Controller created at: {controllerPath}");
        }

        public static void CreateEnvironmentTileAssets()
        {
            CreateTilesFromTexture("Assets/Art/Environment/environment_tiles_spritesheet.png", "Assets/Tilemaps/Tiles");
            CreateTilesFromTexture("Assets/Art/Environment/Tiles/environment_tiles_sheet.png", "Assets/Tilemaps/EnvironmentTiles");
        }

        private static void CreateTilesFromTexture(string texturePath, string tileDir)
        {
            Directory.CreateDirectory(tileDir);

            var sprites = AssetDatabase.LoadAllAssetsAtPath(texturePath).OfType<Sprite>().ToArray();
            if (sprites.Length == 0)
            {
                Debug.LogWarning($"[SpriteAssetGenerator] No sprites found at: {texturePath}");
                return;
            }

            foreach (var sprite in sprites)
            {
                string tilePath = $"{tileDir}/{sprite.name}.asset";
                var tile = AssetDatabase.LoadAssetAtPath<Tile>(tilePath);
                bool isNew = tile == null;
                if (isNew)
                {
                    tile = ScriptableObject.CreateInstance<Tile>();
                }

                tile.sprite = sprite;
                tile.color = Color.white;
                tile.colliderType = (sprite.name.Contains("Wall") || sprite.name.Contains("Door_Closed") || sprite.name.Contains("Fence"))
                    ? Tile.ColliderType.Grid
                    : Tile.ColliderType.None;

                if (isNew)
                {
                    AssetDatabase.CreateAsset(tile, tilePath);
                }

                EditorUtility.SetDirty(tile);
            }

            Debug.Log($"[SpriteAssetGenerator] Created/updated {sprites.Length} environment Tile assets in {tileDir}");
        }

        private static AnimatorController CreateStateDrivenController(
            string controllerPath,
            string stateParameterName,
            StateClipEntry[] entries,
            bool includeAttackSpeedParam,
            int[] extraLocomotionStates = null)
        {
            var controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            controller.AddParameter(stateParameterName, AnimatorControllerParameterType.Int);
            if (includeAttackSpeedParam)
            {
                controller.AddParameter(new AnimatorControllerParameter
                {
                    name = "AttackSpeed",
                    type = AnimatorControllerParameterType.Float,
                    defaultFloat = 1f
                });
            }

            var rootStateMachine = controller.layers[0].stateMachine;
            AnimatorState defaultState = null;

            foreach (var entry in entries)
            {
                var state = rootStateMachine.AddState(entry.StateName, entry.Position);
                state.motion = entry.Clip;
                if (entry.UseAttackSpeedParameter)
                {
                    state.speedParameterActive = true;
                    state.speedParameter = "AttackSpeed";
                }

                if (defaultState == null)
                {
                    defaultState = state;
                    rootStateMachine.defaultState = state;
                }

                AddStateTransition(rootStateMachine, state, stateParameterName, entry.StateValue);
                if (entry.StateValue == 0 && extraLocomotionStates != null)
                {
                    foreach (int extraVal in extraLocomotionStates)
                    {
                        AddStateTransition(rootStateMachine, state, stateParameterName, extraVal);
                    }
                }
            }

            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static void AddStateTransition(AnimatorStateMachine stateMachine, AnimatorState targetState, string paramName, int value)
        {
            // Presentation only observes Domain state: zero blend duration, no exit-time auto-transitions, no self-reentry.
            var transition = stateMachine.AddAnyStateTransition(targetState);
            transition.hasExitTime = false;
            transition.duration = 0f;
            transition.canTransitionToSelf = false;
            transition.AddCondition(AnimatorConditionMode.Equals, value, paramName);
        }

        private static void CreateZombieOverrideController(
            string assetPath,
            RuntimeAnimatorController baseController,
            params (AnimationClip original, AnimationClip replacement)[] overrides)
        {
            var overrideController = new AnimatorOverrideController(baseController);
            var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>();
            overrideController.GetOverrides(pairs);

            var map = overrides
                .Where(o => o.original != null && o.replacement != null)
                .ToDictionary(o => o.original, o => o.replacement);

            for (int i = 0; i < pairs.Count; i++)
            {
                if (pairs[i].Key != null && map.TryGetValue(pairs[i].Key, out var replacement))
                {
                    pairs[i] = new KeyValuePair<AnimationClip, AnimationClip>(pairs[i].Key, replacement);
                }
            }

            overrideController.ApplyOverrides(pairs);
            AssetDatabase.CreateAsset(overrideController, assetPath);
            EditorUtility.SetDirty(overrideController);
        }

        private static Sprite[] GetSprites(Dictionary<string, Sprite> dict, params string[] names)
        {
            var list = new List<Sprite>();
            foreach (var n in names)
            {
                if (dict.TryGetValue(n, out var sp))
                {
                    list.Add(sp);
                }
                else
                {
                    Debug.LogWarning($"[SpriteAssetGenerator] Missing sprite: {n}");
                }
            }
            return list.ToArray();
        }

        private static AnimationClip CreateClip(string folder, string clipName, Sprite[] frames, float fps, bool loop)
        {
            if (frames == null || frames.Length == 0) return null;

            var times = new float[frames.Length];
            for (int i = 0; i < frames.Length; i++)
            {
                times[i] = i / fps;
            }

            return CreateTimedClip(folder, clipName, frames, times, frames.Length / fps, loop, fps);
        }

        private static AnimationClip CreateTimedClip(
            string folder,
            string clipName,
            Sprite[] frames,
            float[] keyTimes,
            float totalDuration,
            bool loop,
            float fps = 20f)
        {
            if (frames == null || frames.Length == 0 || keyTimes == null || keyTimes.Length != frames.Length) return null;

            string clipPath = $"{folder}/{clipName}.anim";
            var clip = new AnimationClip { frameRate = fps };

            var binding = new EditorCurveBinding
            {
                type = typeof(SpriteRenderer),
                path = "",
                propertyName = "m_Sprite"
            };

            bool appendHoldFrame = totalDuration > keyTimes[frames.Length - 1] + 0.001f;
            var keyframes = new ObjectReferenceKeyframe[appendHoldFrame ? frames.Length + 1 : frames.Length];
            for (int i = 0; i < frames.Length; i++)
            {
                keyframes[i] = new ObjectReferenceKeyframe
                {
                    time = keyTimes[i],
                    value = frames[i]
                };
            }

            if (appendHoldFrame)
            {
                keyframes[frames.Length] = new ObjectReferenceKeyframe
                {
                    time = totalDuration,
                    value = frames[frames.Length - 1]
                };
            }

            AnimationUtility.SetObjectReferenceCurve(clip, binding, keyframes);

            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            AssetDatabase.CreateAsset(clip, clipPath);
            EditorUtility.SetDirty(clip);
            return clip;
        }
    }
}
