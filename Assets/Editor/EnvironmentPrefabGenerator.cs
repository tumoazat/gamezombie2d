using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using GameZombie.Presentation;

namespace GameZombie.Editor
{
    /// <summary>
    /// Slices environment tiles/props sheets if needed and builds standardized prefabs
    /// in Assets/Prefabs/Environment/ from environment_props_sheet.png.
    /// </summary>
    public static class EnvironmentPrefabGenerator
    {
        public const string TilesSheetJsonPath = "Assets/Art/Environment/Tiles/environment_tiles_sheet.json";
        public const string TilesSheetPngPath = "Assets/Art/Environment/Tiles/environment_tiles_sheet.png";
        public const string PropsSheetJsonPath = "Assets/Art/Environment/Props/environment_props_sheet.json";
        public const string PropsSheetPngPath = "Assets/Art/Environment/Props/environment_props_sheet.png";
        public const string EnvironmentPrefabsDir = "Assets/Prefabs/Environment";

        private enum ColliderShapeKind
        {
            Box,
            Circle
        }

        private enum PropBehaviorKind
        {
            DestructibleProp,
            LootCrateProp,
            StaticOrCoverPresenter
        }

        private readonly struct PropPrefabSpec
        {
            public readonly string PrefabName;
            public readonly string PrimarySpriteName;
            public readonly string FallbackSpriteName;
            public readonly ColliderShapeKind ColliderKind;
            public readonly Vector2 BoxSize;
            public readonly float CircleRadius;
            public readonly Vector2 ColliderOffset;
            public readonly bool IsTrigger;
            public readonly string SortingLayer;
            public readonly int SortingOrder;
            public readonly PropBehaviorKind BehaviorKind;
            public readonly string DefaultPropId;
            public readonly int MaxHealth;
            public readonly bool IsDestructible;
            public readonly bool IsExplosive;
            public readonly float ExplosionRadius;
            public readonly int ExplosionDamage;
            public readonly bool CollectOnTriggerEnter;
            public readonly bool DestroyOnOutcome;

            public PropPrefabSpec(
                string prefabName,
                string primarySpriteName,
                string fallbackSpriteName,
                ColliderShapeKind colliderKind,
                Vector2 boxSize,
                float circleRadius,
                Vector2 colliderOffset,
                bool isTrigger,
                string sortingLayer,
                int sortingOrder,
                PropBehaviorKind behaviorKind,
                string defaultPropId,
                int maxHealth,
                bool isDestructible,
                bool isExplosive = false,
                float explosionRadius = 3.0f,
                int explosionDamage = 60,
                bool collectOnTriggerEnter = false,
                bool destroyOnOutcome = false)
            {
                PrefabName = prefabName;
                PrimarySpriteName = primarySpriteName;
                FallbackSpriteName = fallbackSpriteName;
                ColliderKind = colliderKind;
                BoxSize = boxSize;
                CircleRadius = circleRadius;
                ColliderOffset = colliderOffset;
                IsTrigger = isTrigger;
                SortingLayer = sortingLayer;
                SortingOrder = sortingOrder;
                BehaviorKind = behaviorKind;
                DefaultPropId = defaultPropId;
                MaxHealth = maxHealth;
                IsDestructible = isDestructible;
                IsExplosive = isExplosive;
                ExplosionRadius = explosionRadius;
                ExplosionDamage = explosionDamage;
                CollectOnTriggerEnter = collectOnTriggerEnter;
                DestroyOnOutcome = destroyOnOutcome;
            }
        }

        private static readonly PropPrefabSpec[] PropSpecs =
        {
            new PropPrefabSpec(
                prefabName: "Prop_WoodenCrate",
                primarySpriteName: "Prop_WoodenCrate_Stack",
                fallbackSpriteName: "Prop_WoodenCrate",
                colliderKind: ColliderShapeKind.Box,
                boxSize: new Vector2(1.4f, 1.0f),
                circleRadius: 0f,
                colliderOffset: new Vector2(0f, 0.5f),
                isTrigger: false,
                sortingLayer: "Actors",
                sortingOrder: 1,
                behaviorKind: PropBehaviorKind.DestructibleProp,
                defaultPropId: "prop.wooden_crate.template",
                maxHealth: 35,
                isDestructible: true,
                isExplosive: false,
                destroyOnOutcome: false),

            new PropPrefabSpec(
                prefabName: "Prop_Toxic_Barrel",
                primarySpriteName: "Prop_Toxic_Barrel",
                fallbackSpriteName: null,
                colliderKind: ColliderShapeKind.Circle,
                boxSize: Vector2.zero,
                circleRadius: 0.55f,
                colliderOffset: new Vector2(0f, 0.55f),
                isTrigger: false,
                sortingLayer: "Actors",
                sortingOrder: 1,
                behaviorKind: PropBehaviorKind.DestructibleProp,
                defaultPropId: "prop.toxic_barrel.template",
                maxHealth: 25,
                isDestructible: true,
                isExplosive: true,
                explosionRadius: 3.0f,
                explosionDamage: 60,
                destroyOnOutcome: true),

            new PropPrefabSpec(
                prefabName: "Prop_Concrete_Rubble",
                primarySpriteName: "Prop_Concrete_Rubble",
                fallbackSpriteName: null,
                colliderKind: ColliderShapeKind.Box,
                boxSize: new Vector2(1.5f, 0.9f),
                circleRadius: 0f,
                colliderOffset: new Vector2(0f, 0.45f),
                isTrigger: false,
                sortingLayer: "Environment",
                sortingOrder: 1,
                behaviorKind: PropBehaviorKind.StaticOrCoverPresenter,
                defaultPropId: "prop.concrete_rubble.template",
                maxHealth: 150,
                isDestructible: false),

            new PropPrefabSpec(
                prefabName: "Prop_Military_SupplyCrate",
                primarySpriteName: "Prop_Military_SupplyCrate",
                fallbackSpriteName: null,
                colliderKind: ColliderShapeKind.Box,
                boxSize: new Vector2(1.6f, 1.0f),
                circleRadius: 0f,
                colliderOffset: new Vector2(0f, 0.5f),
                isTrigger: false,
                sortingLayer: "Actors",
                sortingOrder: 1,
                behaviorKind: PropBehaviorKind.LootCrateProp,
                defaultPropId: "ammo.handgun",
                maxHealth: 24,
                isDestructible: false,
                collectOnTriggerEnter: false,
                destroyOnOutcome: false),

            new PropPrefabSpec(
                prefabName: "Prop_Ammo_Canister",
                primarySpriteName: "Prop_Ammo_Canister",
                fallbackSpriteName: null,
                colliderKind: ColliderShapeKind.Box,
                boxSize: new Vector2(1.0f, 0.8f),
                circleRadius: 0f,
                colliderOffset: new Vector2(0f, 0.4f),
                isTrigger: true,
                sortingLayer: "Actors",
                sortingOrder: 1,
                behaviorKind: PropBehaviorKind.LootCrateProp,
                defaultPropId: "ammo.handgun",
                maxHealth: 24,
                isDestructible: false,
                collectOnTriggerEnter: true,
                destroyOnOutcome: true),

            new PropPrefabSpec(
                prefabName: "Prop_Sandbag_Barricade",
                primarySpriteName: "Prop_Sandbag_Barricade",
                fallbackSpriteName: null,
                colliderKind: ColliderShapeKind.Box,
                boxSize: new Vector2(2.2f, 0.8f),
                circleRadius: 0f,
                colliderOffset: new Vector2(0f, 0.4f),
                isTrigger: false,
                sortingLayer: "Actors",
                sortingOrder: 1,
                behaviorKind: PropBehaviorKind.StaticOrCoverPresenter,
                defaultPropId: "prop.sandbag_barricade.template",
                maxHealth: 80,
                isDestructible: true),

            new PropPrefabSpec(
                prefabName: "Prop_Concrete_Jersey_Barrier",
                primarySpriteName: "Prop_Concrete_Jersey_Barrier",
                fallbackSpriteName: null,
                colliderKind: ColliderShapeKind.Box,
                boxSize: new Vector2(2.2f, 0.85f),
                circleRadius: 0f,
                colliderOffset: new Vector2(0f, 0.45f),
                isTrigger: false,
                sortingLayer: "Actors",
                sortingOrder: 1,
                behaviorKind: PropBehaviorKind.StaticOrCoverPresenter,
                defaultPropId: "prop.concrete_jersey_barrier.template",
                maxHealth: 200,
                isDestructible: false),

            new PropPrefabSpec(
                prefabName: "Prop_Diesel_Generator",
                primarySpriteName: "Prop_Diesel_Generator",
                fallbackSpriteName: null,
                colliderKind: ColliderShapeKind.Box,
                boxSize: new Vector2(1.8f, 1.2f),
                circleRadius: 0f,
                colliderOffset: new Vector2(0f, 0.6f),
                isTrigger: false,
                sortingLayer: "Actors",
                sortingOrder: 1,
                behaviorKind: PropBehaviorKind.StaticOrCoverPresenter,
                defaultPropId: "prop.diesel_generator.template",
                maxHealth: 150,
                isDestructible: false)
        };

        [MenuItem("Tools/Generate Environment Prefabs")]
        public static void GenerateAll()
        {
            Debug.Log("[EnvironmentPrefabGenerator] Ensuring environment sheets are sliced and generating prefabs...");

            bool reslicedTiles = SpriteAssetGenerator.EnsureSlicedFromMetadataJson(TilesSheetJsonPath);
            bool reslicedProps = SpriteAssetGenerator.EnsureSlicedFromMetadataJson(PropsSheetJsonPath);
            if (reslicedTiles || reslicedProps)
            {
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
            }

            SpriteAssetGenerator.CreateEnvironmentTileAssets();
            Directory.CreateDirectory(EnvironmentPrefabsDir);

            var propSprites = AssetDatabase.LoadAllAssetsAtPath(PropsSheetPngPath)
                .OfType<Sprite>()
                .GroupBy(s => s.name)
                .ToDictionary(g => g.Key, g => g.First());

            if (propSprites.Count == 0)
            {
                Debug.LogError($"[EnvironmentPrefabGenerator] No sliced sprites found in '{PropsSheetPngPath}'.");
                return;
            }

            propSprites.TryGetValue("Prop_Concrete_Rubble", out var rubbleSprite);

            int createdCount = 0;
            foreach (var spec in PropSpecs)
            {
                Sprite sprite = ResolveSprite(propSprites, spec.PrimarySpriteName, spec.FallbackSpriteName);
                if (sprite == null)
                {
                    Debug.LogWarning($"[EnvironmentPrefabGenerator] Sprite '{spec.PrimarySpriteName}' missing in '{PropsSheetPngPath}' for prefab '{spec.PrefabName}'.");
                }

                CreateOrUpdatePrefab(spec, sprite, rubbleSprite);
                createdCount++;
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[EnvironmentPrefabGenerator] Successfully generated {createdCount} prefabs in '{EnvironmentPrefabsDir}'.");
        }

        public static GameObject LoadEnvironmentPrefab(string prefabName)
        {
            string prefabPath = $"{EnvironmentPrefabsDir}/{prefabName}.prefab";
            return AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        }

        public static void ConfigurePropInstance(
            GameObject target,
            string propId,
            int maxHealth,
            bool isDestructible,
            Sprite destroyedSprite = null)
        {
            if (target == null) return;

            var presenter = target.GetComponent<EnvironmentPropPresenter>() ?? target.AddComponent<EnvironmentPropPresenter>();
            var sr = target.GetComponent<SpriteRenderer>();
            var col = target.GetComponent<Collider2D>();

            var so = new SerializedObject(presenter);
            if (!string.IsNullOrWhiteSpace(propId))
            {
                so.FindProperty("_propId").stringValue = propId.Trim();
            }
            so.FindProperty("_maxHealth").intValue = Mathf.Max(1, maxHealth);
            so.FindProperty("_isDestructible").boolValue = isDestructible;
            so.FindProperty("_spriteRenderer").objectReferenceValue = sr;
            so.FindProperty("_collider2D").objectReferenceValue = col;
            if (destroyedSprite != null)
            {
                so.FindProperty("_destroyedSprite").objectReferenceValue = destroyedSprite;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(presenter);
        }

        private static Sprite ResolveSprite(Dictionary<string, Sprite> sprites, string primary, string fallback)
        {
            if (!string.IsNullOrEmpty(primary) && sprites.TryGetValue(primary, out var s)) return s;
            if (!string.IsNullOrEmpty(fallback) && sprites.TryGetValue(fallback, out s)) return s;
            return null;
        }

        private static void CreateOrUpdatePrefab(PropPrefabSpec spec, Sprite sprite, Sprite rubbleSprite)
        {
            var go = new GameObject(spec.PrefabName);
            try
            {
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = sprite;
                sr.sortingLayerName = spec.SortingLayer;
                sr.sortingOrder = spec.SortingOrder;

                Collider2D createdCollider;
                if (spec.ColliderKind == ColliderShapeKind.Circle)
                {
                    var circle = go.AddComponent<CircleCollider2D>();
                    circle.radius = spec.CircleRadius;
                    circle.offset = spec.ColliderOffset;
                    circle.isTrigger = spec.IsTrigger;
                    createdCollider = circle;
                }
                else
                {
                    var box = go.AddComponent<BoxCollider2D>();
                    box.size = spec.BoxSize;
                    box.offset = spec.ColliderOffset;
                    box.isTrigger = spec.IsTrigger;
                    createdCollider = box;
                }

                switch (spec.BehaviorKind)
                {
                    case PropBehaviorKind.DestructibleProp:
                    {
                        var destructible = go.AddComponent<DestructibleProp>();
                        destructible.Configure(
                            spec.MaxHealth,
                            spec.IsExplosive,
                            spec.ExplosionRadius,
                            spec.ExplosionDamage);
                        destructible.SetDestructionPresentation(rubbleSprite, spec.DestroyOnOutcome);
                        var so = new SerializedObject(destructible);
                        so.FindProperty("_spriteRenderer").objectReferenceValue = sr;
                        so.FindProperty("_collider2D").objectReferenceValue = createdCollider;
                        so.ApplyModifiedPropertiesWithoutUndo();
                        EditorUtility.SetDirty(destructible);
                        break;
                    }

                    case PropBehaviorKind.LootCrateProp:
                    {
                        var lootCrate = go.AddComponent<LootCrateProp>();
                        lootCrate.Configure(
                            string.IsNullOrEmpty(spec.DefaultPropId) ? "ammo.handgun" : spec.DefaultPropId,
                            spec.MaxHealth,
                            spec.CollectOnTriggerEnter,
                            spec.DestroyOnOutcome);
                        var so = new SerializedObject(lootCrate);
                        so.FindProperty("_spriteRenderer").objectReferenceValue = sr;
                        if (rubbleSprite != null)
                        {
                            so.FindProperty("_openedSprite").objectReferenceValue = rubbleSprite;
                        }
                        so.ApplyModifiedPropertiesWithoutUndo();
                        EditorUtility.SetDirty(lootCrate);
                        break;
                    }

                    case PropBehaviorKind.StaticOrCoverPresenter:
                    {
                        ConfigurePropInstance(go, spec.DefaultPropId, spec.MaxHealth, spec.IsDestructible, rubbleSprite);
                        break;
                    }
                }

                string prefabPath = $"{EnvironmentPrefabsDir}/{spec.PrefabName}.prefab";
                PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }
    }
}
