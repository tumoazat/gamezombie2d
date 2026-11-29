using System;
using System.Collections.Generic;
using UnityEngine;
using GameZombie.Domain.Combat;
using GameZombie.Domain.Environment;
using GameZombie.Domain.Events;
using GameZombie.Domain.Health;
using DomainEntityId = GameZombie.Domain.Health.EntityId;
using EntityId = GameZombie.Domain.Health.EntityId;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace GameZombie.Presentation
{
    /// <summary>
    /// Presentation component rendering pooled Combat VFX (muzzle flash, hit impact, blood splatter)
    /// in response to committed CombatService / EventBus events.
    /// Strictly adheres to ADR-0002, ADR-0006, and ADR-0008:
    /// - Never mutates gameplay state.
    /// - Renders on the "VFX" sorting layer (above Actors, below Telegraph warning zones).
    /// - Bounds active VFX count and lifetimes for 60 FPS readability.
    /// </summary>
    public sealed class VfxPresenter : MonoBehaviour
    {
        private const string VfxSheetAssetPath = "Assets/Art/VFX/combat_vfx_spritesheet.png";

        [Header("Dependencies")]
        [SerializeField] private CombatPresenter _combatPresenter;

        [Header("Sorting (Actors < VFX < Telegraph)")]
        [SerializeField] private string _vfxSortingLayerName = "VFX";
        [SerializeField] private int _bloodSortingOrder = 0;
        [SerializeField] private int _impactSortingOrder = 1;
        [SerializeField] private int _muzzleSortingOrder = 2;
        [SerializeField] private int _explosionSortingOrder = 3;

        [Header("Muzzle Flash Sprites")]
        [SerializeField] private Sprite _muzzleSmall;
        [SerializeField] private Sprite _muzzleMedium;
        [SerializeField] private Sprite _muzzleLarge;

        [Header("Hit Impact & Blood Sprites")]
        [SerializeField] private Sprite[] _impactSprites = Array.Empty<Sprite>();
        [SerializeField] private Sprite[] _bloodSprites = Array.Empty<Sprite>();
        [SerializeField] private Sprite _bloodLargeSprite;

        [Header("Explosion Sprites")]
        [SerializeField] private Sprite[] _explosionSprites = Array.Empty<Sprite>();

        [Header("Pooling & Readability Budget")]
        [SerializeField] private int _initialPoolSize = 24;
        [SerializeField] private int _maxActiveVfx = 64;
        [SerializeField] private float _defaultActorCenterYOffset = 1.5f;

        [Header("Muzzle Flash Tuning")]
        [SerializeField] private float _muzzleDuration = 0.06f;
        [SerializeField] private float _muzzleForwardOffset = 0.65f;
        [SerializeField] private float _muzzleScale = 1.0f;

        [Header("Impact & Blood Tuning")]
        [SerializeField] private float _impactDuration = 0.10f;
        [SerializeField] private float _impactScale = 1.0f;
        [SerializeField] private float _bloodDuration = 0.35f;
        [SerializeField] private float _bloodScale = 1.0f;
        [SerializeField] private float _bloodLargeScale = 1.2f;
        [SerializeField] private Color _blockedImpactColor = new Color(1f, 0.9f, 0.45f, 0.85f);

        [Header("Explosion Tuning")]
        [SerializeField] private float _explosionDuration = 0.28f;
        [SerializeField] private float _explosionBaseScale = 1.0f;

        private sealed class ActiveVfxInstance
        {
            public GameObject GameObject;
            public SpriteRenderer Renderer;
            public float SpawnTime;
            public float Duration;
            public Color BaseColor;
            public bool FadeOut;
        }

        private readonly Queue<ActiveVfxInstance> _pool = new Queue<ActiveVfxInstance>();
        private readonly List<ActiveVfxInstance> _active = new List<ActiveVfxInstance>();

        private IEventBus _eventBus;
        private CombatService _combatService;
        private IDisposable _weaponFiredSub;
        private IDisposable _hitResolvedSub;
        private IDisposable _propExplodedSub;
        private int _resolvedSortingLayerId;
        private Transform _poolRoot;

        public int ActiveVfxCount => _active.Count;
        public int PooledVfxCount => _pool.Count;

        private void Awake()
        {
            EnsureInitialized();
        }

        private void OnEnable()
        {
            EnsureInitialized();
            TryBindFromBootstrap();
        }

        private void Start()
        {
            TryBindFromBootstrap();
        }

        private void Update()
        {
            if (_active.Count == 0)
            {
                return;
            }

            float now = Time.time;
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                ActiveVfxInstance item = _active[i];
                float elapsed = now - item.SpawnTime;
                if (elapsed >= item.Duration)
                {
                    ReturnToPool(i);
                    continue;
                }

                if (item.FadeOut && item.Duration > 0.0001f)
                {
                    float alpha = 1f - Mathf.Clamp01(elapsed / item.Duration);
                    Color c = item.BaseColor;
                    c.a = item.BaseColor.a * alpha;
                    item.Renderer.color = c;
                }
            }
        }

        private void OnDisable()
        {
            Unbind();
            RecycleAllActive();
        }

        private void OnDestroy()
        {
            Unbind();
            RecycleAllActive();
        }

        public void Bind(IEventBus eventBus, CombatService combatService = null, CombatPresenter combatPresenter = null)
        {
            EnsureInitialized();

            if (combatPresenter != null)
            {
                _combatPresenter = combatPresenter;
            }

            Unbind();
            _eventBus = eventBus;
            _combatService = combatService;

            if (!isActiveAndEnabled)
            {
                return;
            }

            if (_eventBus != null)
            {
                _weaponFiredSub = _eventBus.Subscribe<WeaponFiredEvent>(HandleWeaponFired);
                _hitResolvedSub = _eventBus.Subscribe<CombatHitResolvedEvent>(HandleHitResolved);
                _propExplodedSub = _eventBus.Subscribe<PropExplodedEvent>(HandlePropExploded);
            }
            else if (_combatService != null)
            {
                _combatService.WeaponFired += HandleWeaponFired;
                _combatService.HitResolved += HandleHitResolved;
            }
        }

        public void SetSprites(
            Sprite muzzleSmall,
            Sprite muzzleMedium,
            Sprite muzzleLarge,
            Sprite[] impactSprites,
            Sprite[] bloodSprites,
            Sprite bloodLargeSprite)
        {
            _muzzleSmall = muzzleSmall;
            _muzzleMedium = muzzleMedium;
            _muzzleLarge = muzzleLarge;
            _impactSprites = impactSprites ?? Array.Empty<Sprite>();
            _bloodSprites = bloodSprites ?? Array.Empty<Sprite>();
            _bloodLargeSprite = bloodLargeSprite;
        }

        public void SetExplosionSprites(Sprite[] explosionSprites)
        {
            _explosionSprites = explosionSprites ?? Array.Empty<Sprite>();
        }

        public Sprite SelectMuzzleSprite(AmmoType ammoType, FireMode fireMode)
        {
            if (fireMode == FireMode.PelletSpread ||
                ammoType == AmmoType.ShotgunShell ||
                ammoType == AmmoType.HeavyAmmo)
            {
                return _muzzleLarge != null ? _muzzleLarge : (_muzzleMedium != null ? _muzzleMedium : _muzzleSmall);
            }

            if (ammoType == AmmoType.RifleRound || fireMode == FireMode.Burst)
            {
                return _muzzleMedium != null ? _muzzleMedium : _muzzleSmall;
            }

            return _muzzleSmall != null ? _muzzleSmall : _muzzleMedium;
        }

        public void SpawnMuzzleFlash(Vector3 origin, Vector2 aimDirection, AmmoType ammoType, FireMode fireMode)
        {
            Sprite sprite = SelectMuzzleSprite(ammoType, fireMode);
            if (sprite == null)
            {
                return;
            }

            Vector2 dir = aimDirection.sqrMagnitude > 0.0001f ? aimDirection.normalized : Vector2.right;
            float angleDeg = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            Vector3 spawnPos = origin + new Vector3(dir.x, dir.y, 0f) * _muzzleForwardOffset;
            float jitterScale = _muzzleScale * UnityEngine.Random.Range(0.95f, 1.05f);

            SpawnVfx(
                sprite,
                spawnPos,
                angleDeg,
                jitterScale,
                _muzzleDuration,
                _muzzleSortingOrder,
                Color.white,
                fadeOut: false);
        }

        public void SpawnHitImpact(Vector3 position, Vector2 hitDirection, bool isBlocked)
        {
            Sprite sprite = PickRandom(_impactSprites);
            if (sprite == null)
            {
                return;
            }

            float baseAngle = hitDirection.sqrMagnitude > 0.0001f
                ? Mathf.Atan2(hitDirection.y, hitDirection.x) * Mathf.Rad2Deg
                : 0f;
            float angleDeg = baseAngle + UnityEngine.Random.Range(-22f, 22f);
            float scale = isBlocked ? _impactScale * 0.85f : _impactScale;
            Color tint = isBlocked ? _blockedImpactColor : Color.white;

            SpawnVfx(
                sprite,
                position,
                angleDeg,
                scale,
                _impactDuration,
                _impactSortingOrder,
                tint,
                fadeOut: true);
        }

        public void SpawnBloodSplatter(Vector3 position, Vector2 hitDirection, bool useLargeSplatter)
        {
            Sprite sprite = useLargeSplatter && _bloodLargeSprite != null
                ? _bloodLargeSprite
                : PickRandom(_bloodSprites) ?? _bloodLargeSprite;

            if (sprite == null)
            {
                return;
            }

            Vector2 dir = hitDirection.sqrMagnitude > 0.0001f ? hitDirection.normalized : Vector2.right;
            float angleDeg = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg + UnityEngine.Random.Range(-18f, 18f);
            Vector3 spawnPos = position + new Vector3(dir.x, dir.y, 0f) * 0.35f;
            float scale = useLargeSplatter ? _bloodLargeScale : _bloodScale;

            SpawnVfx(
                sprite,
                spawnPos,
                angleDeg,
                scale,
                _bloodDuration,
                _bloodSortingOrder,
                Color.white,
                fadeOut: true);
        }

        public void SpawnExplosion(Vector3 position, float radius = 3.0f)
        {
            Sprite sprite = PickRandom(_explosionSprites);
            if (sprite == null)
            {
                return;
            }

            float spriteWidth = sprite.bounds.size.x;
            float radiusScale = radius > 0.01f
                ? Mathf.Clamp((radius * 2f) / Mathf.Max(0.5f, spriteWidth), 0.75f, 2.5f)
                : 1.0f;

            SpawnVfx(
                sprite,
                position,
                UnityEngine.Random.Range(-15f, 15f),
                _explosionBaseScale * radiusScale,
                _explosionDuration,
                _explosionSortingOrder,
                Color.white,
                fadeOut: true);
        }

        private void EnsureInitialized()
        {
            if (_combatPresenter == null)
            {
                _combatPresenter = GetComponent<CombatPresenter>() ?? FindAnyObjectByType<CombatPresenter>();
            }

            if (_poolRoot == null)
            {
                GameObject root = new GameObject("CombatVfxPool");
                root.transform.SetParent(transform, false);
                _poolRoot = root.transform;
            }

            _resolvedSortingLayerId = SortingLayer.NameToID(_vfxSortingLayerName);
            if (_resolvedSortingLayerId == 0 && !string.Equals(_vfxSortingLayerName, "Default", StringComparison.Ordinal))
            {
                Debug.LogWarning($"[VfxPresenter] Sorting layer '{_vfxSortingLayerName}' not found in TagManager; falling back to Default.");
            }

            while (_pool.Count + _active.Count < Math.Max(0, _initialPoolSize))
            {
                _pool.Enqueue(CreatePoolItem());
            }
        }

        private void TryBindFromBootstrap()
        {
            if (_weaponFiredSub != null || _hitResolvedSub != null || _propExplodedSub != null || _combatService != null)
            {
                return;
            }

            GameBootstrap bootstrap = GameBootstrap.Instance;
            if (bootstrap == null)
            {
                return;
            }

            if (bootstrap.EventBus != null)
            {
                Bind(bootstrap.EventBus, bootstrap.CombatService, _combatPresenter);
            }
            else if (bootstrap.CombatService != null)
            {
                Bind(null, bootstrap.CombatService, _combatPresenter);
            }
        }

        private void Unbind()
        {
            _weaponFiredSub?.Dispose();
            _weaponFiredSub = null;

            _hitResolvedSub?.Dispose();
            _hitResolvedSub = null;

            _propExplodedSub?.Dispose();
            _propExplodedSub = null;

            if (_combatService != null)
            {
                _combatService.WeaponFired -= HandleWeaponFired;
                _combatService.HitResolved -= HandleHitResolved;
                _combatService = null;
            }
        }

        private void HandlePropExploded(PropExplodedEvent evt)
        {
            SpawnExplosion(new Vector3(evt.Position.X, evt.Position.Y, 0f), evt.Radius);
        }

        private void HandleWeaponFired(WeaponFiredEvent evt)
        {
            if (!TryResolveMuzzlePose(evt.Shooter, out Vector3 origin, out Vector2 aimDir))
            {
                return;
            }

            SpawnMuzzleFlash(origin, aimDir, evt.AmmoType, evt.FireMode);
        }

        private void HandleHitResolved(CombatHitResolvedEvent evt)
        {
            HitResolution res = evt.Resolution;
            if (res.Status == HitResolutionStatus.InvalidTarget)
            {
                return;
            }

            if (!TryResolveTargetHitPose(res.Source, res.Target, out Vector3 hitPos, out Vector2 hitDir))
            {
                return;
            }

            if (res.Status == HitResolutionStatus.Blocked)
            {
                SpawnHitImpact(hitPos, hitDir, isBlocked: true);
                return;
            }

            if (res.Status == HitResolutionStatus.Accepted && evt.DamageAccepted)
            {
                SpawnHitImpact(hitPos, hitDir, isBlocked: false);

                bool useLargeBlood = evt.Killed ||
                                     res.IsCritical ||
                                     res.IsWeakPoint ||
                                     res.HitZone == HitZone.Head ||
                                     res.HitZone == HitZone.WeakPoint ||
                                     evt.AmmoType == AmmoType.ShotgunShell ||
                                     evt.AmmoType == AmmoType.HeavyAmmo;

                SpawnBloodSplatter(hitPos, hitDir, useLargeBlood);
            }
        }

        private bool TryResolveMuzzlePose(DomainEntityId shooter, out Vector3 origin, out Vector2 aimDir)
        {
            origin = Vector3.zero;
            aimDir = Vector2.right;

            if (_combatPresenter == null || !_combatPresenter.TryGetActor(shooter, out CombatActorVisual visual) || visual.Root == null)
            {
                return false;
            }

            if (visual.GetAimDirection != null)
            {
                Vector2 dir = visual.GetAimDirection();
                if (dir.sqrMagnitude > 0.0001f)
                {
                    aimDir = dir.normalized;
                }
            }
            else if (visual.SpriteRenderer != null && visual.SpriteRenderer.flipX)
            {
                aimDir = Vector2.left;
            }

            origin = visual.MuzzleAnchor != null
                ? visual.MuzzleAnchor.position
                : visual.Root.position + new Vector3(0f, _defaultActorCenterYOffset, 0f);

            return true;
        }

        private bool TryResolveTargetHitPose(DomainEntityId source, DomainEntityId target, out Vector3 hitPos, out Vector2 hitDir)
        {
            hitPos = Vector3.zero;
            hitDir = Vector2.right;

            if (_combatPresenter == null || !_combatPresenter.TryGetActor(target, out CombatActorVisual targetVisual) || targetVisual.Root == null)
            {
                return false;
            }

            hitPos = targetVisual.SpriteRenderer != null
                ? targetVisual.SpriteRenderer.bounds.center
                : targetVisual.Root.position + new Vector3(0f, _defaultActorCenterYOffset, 0f);

            if (_combatPresenter.TryGetActor(source, out CombatActorVisual sourceVisual) && sourceVisual.Root != null)
            {
                Vector2 delta = (Vector2)(targetVisual.Root.position - sourceVisual.Root.position);
                if (delta.sqrMagnitude > 0.0001f)
                {
                    hitDir = delta.normalized;
                }
            }

            return true;
        }

        private void SpawnVfx(
            Sprite sprite,
            Vector3 worldPos,
            float angleDeg,
            float scale,
            float duration,
            int sortingOrder,
            Color tint,
            bool fadeOut)
        {
            if (sprite == null || duration <= 0f)
            {
                return;
            }

            EnsureInitialized();

            if (_active.Count >= Math.Max(1, _maxActiveVfx))
            {
                // Cap active VFX budget (ADR-0006): recycle oldest instance before spawning a new one
                ReturnToPool(0);
            }

            ActiveVfxInstance item = _pool.Count > 0 ? _pool.Dequeue() : CreatePoolItem();
            item.Renderer.sprite = sprite;
            item.Renderer.sortingLayerID = _resolvedSortingLayerId;
            item.Renderer.sortingOrder = sortingOrder;
            item.Renderer.color = tint;

            Transform tr = item.GameObject.transform;
            tr.position = worldPos;
            tr.rotation = Quaternion.Euler(0f, 0f, angleDeg);
            tr.localScale = new Vector3(scale, scale, 1f);

            item.SpawnTime = Time.time;
            item.Duration = duration;
            item.BaseColor = tint;
            item.FadeOut = fadeOut;

            item.GameObject.SetActive(true);
            _active.Add(item);
        }

        private ActiveVfxInstance CreatePoolItem()
        {
            GameObject go = new GameObject("VfxInstance");
            go.transform.SetParent(_poolRoot, false);
            go.SetActive(false);

            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            return new ActiveVfxInstance
            {
                GameObject = go,
                Renderer = sr
            };
        }

        private void ReturnToPool(int activeIndex)
        {
            ActiveVfxInstance item = _active[activeIndex];
            _active.RemoveAt(activeIndex);

            if (item.GameObject != null)
            {
                item.GameObject.SetActive(false);
            }

            if (item.Renderer != null)
            {
                item.Renderer.sprite = null;
            }

            _pool.Enqueue(item);
        }

        private void RecycleAllActive()
        {
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                ReturnToPool(i);
            }
        }

        private static Sprite PickRandom(Sprite[] sprites)
        {
            if (sprites == null || sprites.Length == 0)
            {
                return null;
            }

            int index = UnityEngine.Random.Range(0, sprites.Length);
            return sprites[index];
        }

#if UNITY_EDITOR
        private void Reset()
        {
            LoadSpritesFromSheetInEditor();
        }

        [ContextMenu("Load VFX Sprites From Combat Sheet")]
        private void LoadSpritesFromSheetInEditor()
        {
            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(VfxSheetAssetPath);
            if (assets == null || assets.Length == 0)
            {
                return;
            }

            var lookup = new Dictionary<string, Sprite>(StringComparer.Ordinal);
            for (int i = 0; i < assets.Length; i++)
            {
                if (assets[i] is Sprite sprite)
                {
                    lookup[sprite.name] = sprite;
                }
            }

            if (lookup.Count == 0)
            {
                return;
            }

            lookup.TryGetValue("VFX_Muzzle_Small", out _muzzleSmall);
            lookup.TryGetValue("VFX_Muzzle_Medium", out _muzzleMedium);
            lookup.TryGetValue("VFX_Muzzle_Large", out _muzzleLarge);
            lookup.TryGetValue("VFX_Blood_Large", out _bloodLargeSprite);

            _impactSprites = CollectSprites(lookup, "VFX_Impact_0", "VFX_Impact_1", "VFX_Impact_2");
            _bloodSprites = CollectSprites(lookup, "VFX_Blood_0", "VFX_Blood_1", "VFX_Blood_2");
            _explosionSprites = CollectSprites(lookup, "VFX_Explosion_0", "VFX_Explosion_1");

            EditorUtility.SetDirty(this);
        }

        private static Sprite[] CollectSprites(Dictionary<string, Sprite> lookup, params string[] names)
        {
            List<Sprite> result = new List<Sprite>(names.Length);
            for (int i = 0; i < names.Length; i++)
            {
                if (lookup.TryGetValue(names[i], out Sprite sprite) && sprite != null)
                {
                    result.Add(sprite);
                }
            }

            return result.ToArray();
        }
#endif
    }
}
