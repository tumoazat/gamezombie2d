using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;
using GameZombie.Presentation;

namespace GameZombie.Tests.Integration
{
    [TestFixture]
    public sealed class CombatSceneSmokeTest
    {
        [Test]
        public void CombatPrototypeScene_ContainsAllRequiredActorsAndServices()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/CombatPrototype.unity", OpenSceneMode.Single);
            Assert.That(scene.IsValid(), Is.True, "Scene should be valid.");

            // 1. Verify Camera
            var camObj = GameObject.FindWithTag("MainCamera");
            Assert.That(camObj, Is.Not.Null, "Main Camera must exist.");
            var cam = camObj.GetComponent<Camera>();
            Assert.That(cam.orthographic, Is.True, "Camera must be orthographic.");
            var pixelPerfect = camObj.GetComponent("PixelPerfectCamera");
            Assert.That(pixelPerfect, Is.Not.Null, "PixelPerfectCamera must be attached.");

            // 2. Verify GameBootstrap
            var bootstrap = Object.FindAnyObjectByType<GameBootstrap>();
            Assert.That(bootstrap, Is.Not.Null, "GameBootstrap must be present in scene.");
            var combatPresenter = Object.FindAnyObjectByType<CombatPresenter>();
            Assert.That(combatPresenter, Is.Not.Null, "CombatPresenter must be attached.");
            var vfxPresenter = Object.FindAnyObjectByType<VfxPresenter>();
            Assert.That(vfxPresenter, Is.Not.Null, "VfxPresenter must be attached.");
            var inputAdapter = Object.FindAnyObjectByType<UnityInputAdapter>();
            Assert.That(inputAdapter, Is.Not.Null, "UnityInputAdapter must be attached.");

            // 3. Verify Player
            var playerObj = GameObject.FindWithTag("Player");
            Assert.That(playerObj, Is.Not.Null, "Player must exist with tag 'Player'.");
            var playerPresenter = playerObj.GetComponent<PlayerPresenter>();
            Assert.That(playerPresenter, Is.Not.Null, "PlayerPresenter must be on Player.");
            var playerSr = playerObj.GetComponent<SpriteRenderer>();
            Assert.That(playerSr, Is.Not.Null, "SpriteRenderer must be on Player.");
            Assert.That(playerSr.sortingLayerName, Is.EqualTo("Actors"), "Player must render on Actors sorting layer.");
            var playerAnim = playerObj.GetComponent<Animator>();
            Assert.That(playerAnim.runtimeAnimatorController, Is.Not.Null, "Player must have PlayerAnimator assigned.");
            var playerRb = playerObj.GetComponent<Rigidbody2D>();
            Assert.That(playerRb.gravityScale, Is.EqualTo(0f), "Gravity must be 0 for top-down.");
            Assert.That(playerRb.freezeRotation, Is.True, "Rotation must be frozen.");

            // 4. Verify Zombies
            var zombies = Object.FindObjectsByType<ZombiePresenter>();
            Assert.That(zombies.Length, Is.GreaterThanOrEqualTo(3), "Scene should have at least 3 test zombies.");
            foreach (var z in zombies)
            {
                var zSr = z.GetComponent<SpriteRenderer>();
                Assert.That(zSr, Is.Not.Null, "Zombie must have SpriteRenderer.");
                Assert.That(zSr.sortingLayerName, Is.EqualTo("Actors"), "Zombie must render on Actors layer.");
                var zAnim = z.GetComponent<Animator>();
                Assert.That(zAnim.runtimeAnimatorController, Is.Not.Null, "Zombie must have AnimatorController.");
                var zRb = z.GetComponent<Rigidbody2D>();
                Assert.That(zRb.gravityScale, Is.EqualTo(0f), "Zombie gravity must be 0.");
            }

            // 5. Verify Arena Boundary Colliders & Tilemap Grid
            var arena = GameObject.Find("Arena");
            Assert.That(arena, Is.Not.Null, "Arena root must exist.");
            var wallColliders = arena.GetComponentsInChildren<BoxCollider2D>();
            Assert.That(wallColliders.Length, Is.EqualTo(4), "Arena must have 4 boundary walls.");

            var grid = arena.GetComponentInChildren<Grid>();
            Assert.That(grid, Is.Not.Null, "Arena must have a Grid component.");
            var tilemap = arena.GetComponentInChildren<Tilemap>();
            Assert.That(tilemap, Is.Not.Null, "Arena must have a Tilemap component.");
            var tilemapRenderer = arena.GetComponentInChildren<TilemapRenderer>();
            Assert.That(tilemapRenderer, Is.Not.Null, "Arena must have a TilemapRenderer component.");
            Assert.That(tilemapRenderer.sortingLayerName, Is.EqualTo("Environment"), "TilemapRenderer must render on Environment sorting layer.");

            // 6. Verify Environment Props
            var allGameObjects = Object.FindObjectsByType<GameObject>();
            var propObjects = allGameObjects
                .Where(go => go.GetComponent("EnvironmentPropPresenter") != null || go.name.StartsWith("Prop_"))
                .ToArray();
            Assert.That(propObjects.Length, Is.GreaterThan(0), "Scene must contain at least one environment prop (EnvironmentPropPresenter or Prop_*).");
            foreach (var prop in propObjects)
            {
                var propSr = prop.GetComponent<SpriteRenderer>();
                Assert.That(propSr, Is.Not.Null, $"Environment prop '{prop.name}' must have a SpriteRenderer.");
                var propCol = prop.GetComponent<Collider2D>();
                Assert.That(propCol, Is.Not.Null, $"Environment prop '{prop.name}' must have a Collider2D.");
            }

            // 7. Verify HUD Canvas & UI Elements
            var hudCanvasObj = GameObject.Find("HUD_Canvas");
            Assert.That(hudCanvasObj, Is.Not.Null, "HUD_Canvas must exist in scene.");
            var hudCanvas = hudCanvasObj.GetComponent<Canvas>();
            Assert.That(hudCanvas, Is.Not.Null, "HUD_Canvas must have a Canvas component.");
            var hudPresenter = hudCanvasObj.GetComponent("HudPresenter");
            Assert.That(hudPresenter, Is.Not.Null, "HUD_Canvas must have HudPresenter attached.");

            var hudDescendants = hudCanvasObj.GetComponentsInChildren<Transform>(true);
            string[] requiredHudElements =
            {
                "Health_Bar_Fill",
                "Health_Text",
                "Ammo_Text",
                "QuickSlot_1",
                "HUD_Crosshair"
            };
            foreach (var elementName in requiredHudElements)
            {
                var found = hudDescendants.Any(t => t.name == elementName);
                Assert.That(found, Is.True, $"HUD_Canvas must contain UI element '{elementName}'.");
            }
        }

        [Test]
        public void EnvironmentAssets_AreSlicedWith16PpuAndValidSprites()
        {
            VerifySlicedSpritesheet("Assets/Art/Environment/environment_tiles_spritesheet.png", minSpriteCount: 12);
            VerifySlicedSpritesheet("Assets/Art/Environment/environment_props_spritesheet.png", minSpriteCount: 10);
        }

        [Test]
        public void HudAndWeaponAssets_AreSlicedWith16PpuAndValidSprites()
        {
            VerifySlicedSpritesheet("Assets/Art/UI/hud_ui_spritesheet.png", minSpriteCount: 16);
            VerifySlicedSpritesheet("Assets/Art/Weapons/weapons_spritesheet.png", minSpriteCount: 10);
        }

        private static void VerifySlicedSpritesheet(string assetPath, int minSpriteCount)
        {
            var sprites = AssetDatabase.LoadAllAssetsAtPath(assetPath).OfType<Sprite>().ToArray();
            Assert.That(sprites.Length, Is.GreaterThanOrEqualTo(minSpriteCount),
                $"Spritesheet '{assetPath}' must have at least {minSpriteCount} sliced sub-sprites.");

            foreach (var sprite in sprites)
            {
                Assert.That(sprite, Is.Not.Null, $"Sub-sprite in '{assetPath}' must not be null.");
                Assert.That(sprite.pixelsPerUnit, Is.EqualTo(16f),
                    $"Sprite '{sprite.name}' in '{assetPath}' must have pixelsPerUnit == 16.");
            }
        }
    }
}
