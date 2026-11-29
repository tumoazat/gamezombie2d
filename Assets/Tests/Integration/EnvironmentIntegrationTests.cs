using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace GameZombie.Tests.Integration
{
    [TestFixture]
    public sealed class EnvironmentIntegrationTests
    {
        private const string TilesPngPath = "Assets/Art/Environment/Tiles/environment_tiles_sheet.png";
        private const string TilesJsonPath = "Assets/Art/Environment/Tiles/environment_tiles_sheet.json";
        private const string PropsPngPath = "Assets/Art/Environment/Props/environment_props_sheet.png";
        private const string PropsJsonPath = "Assets/Art/Environment/Props/environment_props_sheet.json";
        private const string EnvironmentPrefabsDir = "Assets/Prefabs/Environment";
        private const string CombatPrototypeScenePath = "Assets/Scenes/CombatPrototype.unity";

        private static readonly string[] AllowedPropSortingLayers = { "Environment", "Actors" };

        [Serializable]
        private sealed class EnvironmentSpriteEntry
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
        }

        [Serializable]
        private sealed class EnvironmentSheetMetadata
        {
            public string texture;
            public int ppu;
            public int cellWidth;
            public int cellHeight;
            public List<EnvironmentSpriteEntry> sprites;
        }

        [Test]
        public void TilesSpritesheet_ExistsAndIsSlicedInto16Sprites()
        {
            AssertSpritesheetSliced(
                TilesPngPath,
                TilesJsonPath,
                expectedCount: 16,
                expectedPpu: 16);
        }

        [Test]
        public void PropsSpritesheet_ExistsAndIsSlicedInto8Sprites()
        {
            AssertSpritesheetSliced(
                PropsPngPath,
                PropsJsonPath,
                expectedCount: 8,
                expectedPpu: 16);
        }

        [Test]
        public void EnvironmentPrefabs_HaveValidCollidersSortingLayersAndPropScripts()
        {
            Assert.That(
                Directory.Exists(EnvironmentPrefabsDir),
                Is.True,
                $"Environment prefab directory '{EnvironmentPrefabsDir}' must exist.");

            string[] prefabPaths = Directory
                .GetFiles(EnvironmentPrefabsDir, "*.prefab", SearchOption.AllDirectories)
                .Select(p => p.Replace("\\", "/"))
                .OrderBy(p => p, StringComparer.Ordinal)
                .ToArray();

            Assert.That(
                prefabPaths.Length,
                Is.GreaterThanOrEqualTo(3),
                $"Expected at least 3 environment prop prefabs in '{EnvironmentPrefabsDir}'.");

            // Verify key required prop prefabs exist
            AssertPrefabGroupExists(prefabPaths, "Prop_WoodenCrate");
            AssertPrefabGroupExists(prefabPaths, "Prop_Toxic_Barrel");
            AssertPrefabGroupExists(prefabPaths, "Prop_Sandbag_Barricade");

            bool foundDestructiblePropScript = false;
            bool foundLootCratePropScript = false;

            foreach (string prefabPath in prefabPaths)
            {
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                Assert.That(prefab, Is.Not.Null, $"Failed to load prefab at '{prefabPath}'.");

                Component[] allComponents = prefab.GetComponentsInChildren<Component>(true);
                Assert.That(
                    allComponents.All(c => c != null),
                    Is.True,
                    $"Prefab '{prefabPath}' contains missing (null) script references.");

                Collider2D collider = prefab.GetComponentInChildren<Collider2D>(true);
                Assert.That(collider, Is.Not.Null, $"Prefab '{prefabPath}' must have a Collider2D.");
                Assert.That(collider.enabled, Is.True, $"Collider2D on '{prefabPath}' must be enabled.");

                SpriteRenderer renderer = prefab.GetComponentInChildren<SpriteRenderer>(true);
                Assert.That(renderer, Is.Not.Null, $"Prefab '{prefabPath}' must have a SpriteRenderer.");
                Assert.That(renderer.sprite, Is.Not.Null, $"SpriteRenderer on '{prefabPath}' must have a Sprite assigned.");
                Assert.That(
                    AllowedPropSortingLayers,
                    Contains.Item(renderer.sortingLayerName),
                    $"Prefab '{prefabPath}' SpriteRenderer sortingLayerName was '{renderer.sortingLayerName}', expected 'Environment' or 'Actors'.");

                bool hasDestructible = HasMonoBehaviourNamed(prefab, "DestructibleProp");
                bool hasLootCrate = HasMonoBehaviourNamed(prefab, "LootCrateProp");

                if (hasDestructible)
                {
                    foundDestructiblePropScript = true;
                }

                if (hasLootCrate)
                {
                    foundLootCratePropScript = true;
                }

                string fileName = Path.GetFileNameWithoutExtension(prefabPath);
                if (fileName.StartsWith("Prop_WoodenCrate", StringComparison.OrdinalIgnoreCase) ||
                    fileName.StartsWith("Prop_Toxic_Barrel", StringComparison.OrdinalIgnoreCase))
                {
                    Assert.That(
                        hasDestructible,
                        Is.True,
                        $"Destructible prefab '{prefabPath}' must have DestructibleProp component attached.");
                }

                if (fileName.IndexOf("SupplyCrate", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    fileName.IndexOf("LootCrate", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    fileName.IndexOf("Ammo_Canister", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    Assert.That(
                        hasLootCrate,
                        Is.True,
                        $"Loot container prefab '{prefabPath}' must have LootCrateProp component attached.");
                }
            }

            Assert.That(
                foundDestructiblePropScript,
                Is.True,
                "At least one environment prefab must attach DestructibleProp.");
            Assert.That(
                foundLootCratePropScript,
                Is.True,
                "At least one environment prefab must attach LootCrateProp.");
        }

        [Test]
        public void CombatPrototypeScene_ContainsTilemapFloorWallsAndPropObstacles()
        {
            var scene = EditorSceneManager.OpenScene(CombatPrototypeScenePath, OpenSceneMode.Single);
            Assert.That(scene.IsValid(), Is.True, $"Scene '{CombatPrototypeScenePath}' must be valid.");

            // 1. Verify Tilemap Grid, Floor, and Walls
            Grid grid = UnityEngine.Object.FindAnyObjectByType<Grid>();
            Assert.That(grid, Is.Not.Null, "CombatPrototype scene must contain a Grid for Tilemaps.");

            Tilemap[] tilemaps = UnityEngine.Object.FindObjectsByType<Tilemap>();
            Assert.That(
                tilemaps.Length,
                Is.GreaterThanOrEqualTo(2),
                "CombatPrototype scene must contain at least Floor and Wall Tilemaps.");

            Tilemap floorTilemap = tilemaps.FirstOrDefault(tm =>
                tm.name.IndexOf("Floor", StringComparison.OrdinalIgnoreCase) >= 0 ||
                tm.name.IndexOf("Ground", StringComparison.OrdinalIgnoreCase) >= 0);
            Assert.That(floorTilemap, Is.Not.Null, "Scene must contain a Floor/Ground Tilemap.");
            Assert.That(
                floorTilemap.GetUsedTilesCount(),
                Is.GreaterThan(0),
                "Floor Tilemap must contain painted tiles.");

            TilemapRenderer floorRenderer = floorTilemap.GetComponent<TilemapRenderer>();
            Assert.That(floorRenderer, Is.Not.Null, "Floor Tilemap must have a TilemapRenderer.");
            Assert.That(
                floorRenderer.sortingLayerName,
                Is.EqualTo("Environment"),
                "Floor TilemapRenderer must render on 'Environment' sorting layer.");

            Tilemap wallTilemap = tilemaps.FirstOrDefault(tm =>
                tm.name.IndexOf("Wall", StringComparison.OrdinalIgnoreCase) >= 0);
            Assert.That(wallTilemap, Is.Not.Null, "Scene must contain a Wall Tilemap.");
            Assert.That(
                wallTilemap.GetUsedTilesCount(),
                Is.GreaterThan(0),
                "Wall Tilemap must contain painted wall tiles.");

            TilemapRenderer wallRenderer = wallTilemap.GetComponent<TilemapRenderer>();
            Assert.That(wallRenderer, Is.Not.Null, "Wall Tilemap must have a TilemapRenderer.");
            Assert.That(
                wallRenderer.sortingLayerName,
                Is.EqualTo("Environment"),
                "Wall TilemapRenderer must render on 'Environment' sorting layer.");

            Collider2D wallCollider = wallTilemap.GetComponent<Collider2D>();
            Assert.That(
                wallCollider,
                Is.Not.Null,
                "Wall Tilemap must have a Collider2D (TilemapCollider2D or CompositeCollider2D).");
            Assert.That(wallCollider.enabled, Is.True, "Wall Tilemap Collider2D must be enabled.");

            // 2. Verify environment prop obstacles in scene
            SpriteRenderer[] allSceneRenderers = UnityEngine.Object.FindObjectsByType<SpriteRenderer>();
            List<GameObject> sceneProps = new List<GameObject>();

            foreach (SpriteRenderer sr in allSceneRenderers)
            {
                GameObject root = PrefabUtility.GetNearestPrefabInstanceRoot(sr.gameObject);
                string assetPath = root != null
                    ? PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(root)
                    : null;

                bool isEnvPrefabInstance = !string.IsNullOrEmpty(assetPath) &&
                    assetPath.Replace("\\", "/").StartsWith(EnvironmentPrefabsDir + "/", StringComparison.OrdinalIgnoreCase);

                bool hasPropScript = HasMonoBehaviourNamed(sr.gameObject, "DestructibleProp") ||
                                     HasMonoBehaviourNamed(sr.gameObject, "LootCrateProp");

                if (isEnvPrefabInstance || hasPropScript)
                {
                    GameObject propObj = root != null ? root : sr.gameObject;
                    if (!sceneProps.Contains(propObj))
                    {
                        sceneProps.Add(propObj);
                    }
                }
            }

            Assert.That(
                sceneProps.Count,
                Is.GreaterThanOrEqualTo(3),
                "CombatPrototype scene must contain placed environment prop obstacles from Assets/Prefabs/Environment/.");

            foreach (GameObject propObj in sceneProps)
            {
                Collider2D propCol = propObj.GetComponentInChildren<Collider2D>(true);
                Assert.That(propCol, Is.Not.Null, $"Scene prop '{propObj.name}' must have an active Collider2D.");
                Assert.That(propCol.enabled, Is.True, $"Scene prop '{propObj.name}' Collider2D must be enabled.");

                SpriteRenderer propSr = propObj.GetComponentInChildren<SpriteRenderer>(true);
                Assert.That(propSr, Is.Not.Null, $"Scene prop '{propObj.name}' must have a SpriteRenderer.");
                Assert.That(
                    AllowedPropSortingLayers,
                    Contains.Item(propSr.sortingLayerName),
                    $"Scene prop '{propObj.name}' must render on 'Environment' or 'Actors' sorting layer.");
            }
        }

        private static void AssertSpritesheetSliced(
            string pngPath,
            string jsonPath,
            int expectedCount,
            int expectedPpu)
        {
            Assert.That(File.Exists(pngPath), Is.True, $"Spritesheet PNG missing: '{pngPath}'.");
            Assert.That(File.Exists(jsonPath), Is.True, $"Metadata JSON missing: '{jsonPath}'.");
            Assert.That(File.Exists(pngPath + ".meta"), Is.True, $"Unity .meta file missing: '{pngPath}.meta'.");

            string jsonText = File.ReadAllText(jsonPath);
            EnvironmentSheetMetadata metadata = JsonUtility.FromJson<EnvironmentSheetMetadata>(jsonText);
            Assert.That(metadata, Is.Not.Null, $"Failed to deserialize '{jsonPath}'.");
            Assert.That(metadata.sprites, Is.Not.Null, $"'{jsonPath}' has null sprites array.");
            Assert.That(
                metadata.sprites.Count,
                Is.EqualTo(expectedCount),
                $"Expected {expectedCount} sprite definitions in '{jsonPath}'.");
            Assert.That(
                metadata.ppu,
                Is.EqualTo(expectedPpu),
                $"Expected PPU={expectedPpu} in '{jsonPath}'.");

            TextureImporter importer = AssetImporter.GetAtPath(pngPath) as TextureImporter;
            Assert.That(importer, Is.Not.Null, $"TextureImporter not found for '{pngPath}'.");
            Assert.That(
                importer.textureType,
                Is.EqualTo(TextureImporterType.Sprite),
                $"'{pngPath}' must be imported as Sprite (2D and UI).");
            Assert.That(
                importer.spriteImportMode,
                Is.EqualTo(SpriteImportMode.Multiple),
                $"'{pngPath}' must have SpriteImportMode.Multiple.");
            Assert.That(
                importer.filterMode,
                Is.EqualTo(FilterMode.Point),
                $"'{pngPath}' must use FilterMode.Point per ADR-0006.");
            Assert.That(
                importer.spritePixelsPerUnit,
                Is.EqualTo((float)expectedPpu),
                $"'{pngPath}' must use PPU={expectedPpu} per ADR-0006.");
            Assert.That(
                importer.mipmapEnabled,
                Is.False,
                $"'{pngPath}' must disable mipmaps per ADR-0006.");

            Sprite[] slicedSprites = AssetDatabase
                .LoadAllAssetsAtPath(pngPath)
                .OfType<Sprite>()
                .ToArray();

            Assert.That(
                slicedSprites.Length,
                Is.EqualTo(expectedCount),
                $"Expected {expectedCount} sliced Sprite sub-assets in '{pngPath}', but found {slicedSprites.Length}.");

            HashSet<string> actualNames = new HashSet<string>(
                slicedSprites.Select(s => s.name),
                StringComparer.Ordinal);

            foreach (EnvironmentSpriteEntry entry in metadata.sprites)
            {
                Assert.That(
                    actualNames.Contains(entry.name),
                    Is.True,
                    $"Sliced sprite '{entry.name}' from '{jsonPath}' was not found in '{pngPath}'.");
            }
        }

        private static void AssertPrefabGroupExists(string[] prefabPaths, string prefix)
        {
            bool exists = prefabPaths.Any(p =>
                Path.GetFileNameWithoutExtension(p).StartsWith(prefix, StringComparison.OrdinalIgnoreCase));

            Assert.That(
                exists,
                Is.True,
                $"Expected environment prefab matching '{prefix}*.prefab' in '{EnvironmentPrefabsDir}'.");
        }

        private static bool HasMonoBehaviourNamed(GameObject go, string scriptTypeName)
        {
            MonoBehaviour[] components = go.GetComponentsInChildren<MonoBehaviour>(true);
            for (int i = 0; i < components.Length; i++)
            {
                MonoBehaviour mb = components[i];
                if (mb != null && string.Equals(mb.GetType().Name, scriptTypeName, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
