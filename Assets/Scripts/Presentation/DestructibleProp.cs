using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using GameZombie.Domain.Events;
using GameZombie.Domain.Environment;
using GameZombie.Domain.Health;
using GameZombie.Domain.Input;
using DomainEntityId = GameZombie.Domain.Health.EntityId;

namespace GameZombie.Presentation
{
    /// <summary>
    /// Presentation adapter for destructible and explosive environment props (e.g. Prop_WoodenCrate, Prop_Toxic_Barrel).
    /// Strictly adheres to ADR-0001, ADR-0002, ADR-0007, and ADR-0008:
    /// - Registers entity in HealthService via GameBootstrap (or injected dependencies).
    /// - Reacts to DamageApplied with hit flash, audio, and impact VFX.
    /// - On EntityDied, delegates explosive area damage requests to HealthService and publishes PropExplodedEvent.
    /// </summary>
    public sealed class DestructibleProp : MonoBehaviour
    {
        [Header("Health & Explosion")]
        [SerializeField] private int _maxHealth = 30;
        [SerializeField] private bool _isExplosive = false;
        [SerializeField] private float _explosionRadius = 3.0f;
        [SerializeField] private int _explosionDamage = 60;
        [SerializeField] private LayerMask _actorLayerMask;

        [Header("Visuals & Destruction")]
        [SerializeField] private SpriteRenderer _spriteRenderer;
        [SerializeField] private Collider2D _collider2D;
        [SerializeField] private Sprite _rubbleSprite;
        [SerializeField] private bool _destroyOnDeath = true;
        [SerializeField] private Color _flashColor = Color.white;
        [SerializeField] private float _flashDuration = 0.06f;

        [Header("Feedback")]
        [SerializeField] private VfxPresenter _vfxPresenter;
        [SerializeField] private CombatPresenter _combatPresenter;
        [SerializeField] private AudioSource _audioSource;
        [SerializeField] private AudioClip _impactClip;
        [SerializeField] private AudioClip _destroyClip;
        [SerializeField] private AudioClip _explosionClip;

        private readonly List<Collider2D> _overlapBuffer = new List<Collider2D>(16);
        private readonly List<DomainEntityId> _targetBuffer = new List<DomainEntityId>(16);

        private DomainEntityId _id;
        private IHealthService _healthService;
        private IEventBus _eventBus;
        private DestructiblePropLogic _logic;
        private Color _baseColor = Color.white;
        private Coroutine _flashRoutine;
        private bool _isBound;

        public DomainEntityId EntityId => _id;
        public bool IsExplosive => _isExplosive;
        public float ExplosionRadius => _explosionRadius;
        public int ExplosionDamage => _explosionDamage;
        public bool IsDestroyed => _logic != null && _logic.IsDestroyed;

        private void Awake()
        {
            CacheComponents();
        }

        private void CacheComponents()
        {
            if (_spriteRenderer == null)
            {
                _spriteRenderer = GetComponentInChildren<SpriteRenderer>();
                if (_spriteRenderer != null)
                {
                    _baseColor = _spriteRenderer.color;
                }
            }

            if (_collider2D == null)
            {
                _collider2D = GetComponent<Collider2D>();
            }

            if (_audioSource == null)
            {
                _audioSource = GetComponent<AudioSource>();
            }
        }

        private void Start()
        {
            if (_isBound)
            {
                return;
            }

            GameBootstrap bootstrap = GameBootstrap.Instance;
            if (bootstrap == null || bootstrap.HealthService == null)
            {
                return;
            }

            Bind(bootstrap.HealthService, bootstrap.EventBus, _vfxPresenter);
        }

        private void OnDisable()
        {
            StopFlashAndRestoreColor();
        }

        private void OnDestroy()
        {
            Unbind();
        }

        /// <summary>
        /// Explicitly binds this prop to domain services (called by Start via GameBootstrap or by tests).
        /// </summary>
        public void Bind(
            IHealthService healthService,
            IEventBus eventBus = null,
            VfxPresenter vfxPresenter = null,
            CombatPresenter combatPresenter = null)
        {
            if (healthService == null)
            {
                return;
            }

            Unbind();
            CacheComponents();

            if (vfxPresenter != null)
            {
                _vfxPresenter = vfxPresenter;
            }

            if (combatPresenter != null)
            {
                _combatPresenter = combatPresenter;
            }

            _id = new DomainEntityId("prop." + gameObject.name + "." + GetHashCode());
            _healthService = healthService;
            _eventBus = eventBus;

            _logic = new DestructiblePropLogic(
                _id,
                _maxHealth,
                _isExplosive,
                _explosionRadius,
                _explosionDamage,
                _healthService,
                _eventBus);

            _logic.Register();
            _healthService.DamageApplied += HandleDamage;
            _healthService.EntityDied += HandleDied;
            _isBound = true;
        }

        public void Configure(int maxHealth, bool isExplosive, float explosionRadius = 3.0f, int explosionDamage = 60, LayerMask actorLayerMask = default)
        {
            _maxHealth = Mathf.Max(1, maxHealth);
            _isExplosive = isExplosive;
            _explosionRadius = Mathf.Max(0f, explosionRadius);
            _explosionDamage = Mathf.Max(0, explosionDamage);
            _actorLayerMask = actorLayerMask;
        }

        public void SetDestructionPresentation(Sprite rubbleSprite, bool destroyOnDeath)
        {
            _rubbleSprite = rubbleSprite;
            _destroyOnDeath = destroyOnDeath;
        }

        public void Unbind()
        {
            if (_healthService != null)
            {
                _healthService.DamageApplied -= HandleDamage;
                _healthService.EntityDied -= HandleDied;
                _healthService = null;
            }

            _logic?.Dispose();
            _logic = null;
            _eventBus = null;
            _isBound = false;
        }

        private void HandleDamage(DamageAppliedEvent evt)
        {
            if (_logic == null || !_logic.ShouldHandleDamage(evt))
            {
                return;
            }

            PlayHitFlash();
            PlayClip(_impactClip, allowPointFallback: false);
            TriggerImpactVfx(evt.Request.Source);
        }

        private void HandleDied(EntityDiedEvent evt)
        {
            if (_logic == null)
            {
                return;
            }

            Vector3 origin = GetEffectOrigin();
            Vector2D origin2D = new Vector2D(origin.x, origin.y);

            if (!_logic.TryProcessDeath(evt, origin2D, CollectExplosionTargets, out _))
            {
                return;
            }

            if (_isExplosive)
            {
                // If EventBus is absent in an isolated test scene, fall back to direct VfxPresenter call.
                if (_eventBus == null)
                {
                    VfxPresenter vfx = ResolveVfxPresenter();
                    if (vfx != null)
                    {
                        vfx.SpawnExplosion(origin, _explosionRadius);
                    }
                }

                PlayClip(_explosionClip != null ? _explosionClip : _destroyClip, allowPointFallback: true);
            }
            else
            {
                PlayClip(_destroyClip, allowPointFallback: true);
            }

            CompleteDestructionVisuals();
        }

        private IReadOnlyList<DomainEntityId> CollectExplosionTargets()
        {
            _targetBuffer.Clear();
            _overlapBuffer.Clear();

            Physics2D.SyncTransforms();

            Vector2 origin = GetEffectOrigin();
            ContactFilter2D filter = new ContactFilter2D
            {
                useTriggers = false
            };
            filter.SetLayerMask(ResolveActorLayerMask());

            Physics2D.OverlapCircle(origin, _explosionRadius, filter, _overlapBuffer);

            for (int i = 0; i < _overlapBuffer.Count; i++)
            {
                Collider2D hit = _overlapBuffer[i];
                if (hit == null)
                {
                    continue;
                }

                if (TryResolveEntityId(hit, out DomainEntityId targetId) && targetId != _id)
                {
                    _targetBuffer.Add(targetId);
                }
            }

            return _targetBuffer;
        }

        private static bool TryResolveEntityId(Collider2D hit, out DomainEntityId entityId)
        {
            ZombiePresenter zombie = hit.GetComponentInParent<ZombiePresenter>();
            if (zombie != null && zombie.EntityId.IsValid)
            {
                entityId = zombie.EntityId;
                return true;
            }

            PlayerPresenter player = hit.GetComponentInParent<PlayerPresenter>();
            if (player != null && player.EntityId.IsValid)
            {
                entityId = player.EntityId;
                return true;
            }

            DestructibleProp prop = hit.GetComponentInParent<DestructibleProp>();
            if (prop != null && prop.EntityId.IsValid && !prop.IsDestroyed)
            {
                entityId = prop.EntityId;
                return true;
            }

            entityId = default(DomainEntityId);
            return false;
        }

        private LayerMask ResolveActorLayerMask()
        {
            if (_actorLayerMask.value != 0)
            {
                return _actorLayerMask;
            }

            int actorsLayer = LayerMask.NameToLayer("Actors");
            if (actorsLayer >= 0)
            {
                return 1 << actorsLayer;
            }

            return Physics2D.AllLayers;
        }

        private Vector3 GetEffectOrigin()
        {
            if (_collider2D != null)
            {
                return _collider2D.bounds.center;
            }

            if (_spriteRenderer != null)
            {
                return _spriteRenderer.bounds.center;
            }

            return transform.position;
        }

        private void PlayHitFlash()
        {
            if (_spriteRenderer == null || !isActiveAndEnabled || !gameObject.activeInHierarchy)
            {
                return;
            }

            if (_flashRoutine != null)
            {
                StopCoroutine(_flashRoutine);
                _spriteRenderer.color = _baseColor;
            }

            _flashRoutine = StartCoroutine(HitFlashRoutine());
        }

        private IEnumerator HitFlashRoutine()
        {
            _spriteRenderer.color = _flashColor;
            yield return new WaitForSeconds(_flashDuration);

            if (_spriteRenderer != null)
            {
                _spriteRenderer.color = _baseColor;
            }

            _flashRoutine = null;
        }

        private void StopFlashAndRestoreColor()
        {
            if (_flashRoutine != null)
            {
                StopCoroutine(_flashRoutine);
                _flashRoutine = null;
            }

            if (_spriteRenderer != null)
            {
                _spriteRenderer.color = _baseColor;
            }
        }

        private void TriggerImpactVfx(DomainEntityId sourceId)
        {
            VfxPresenter vfx = ResolveVfxPresenter();
            if (vfx == null)
            {
                return;
            }

            Vector3 hitPos = GetEffectOrigin();
            Vector2 hitDir = Vector2.right;

            if (_combatPresenter == null)
            {
                _combatPresenter = FindAnyObjectByType<CombatPresenter>();
            }

            if (_combatPresenter != null &&
                sourceId.IsValid &&
                _combatPresenter.TryGetActor(sourceId, out CombatActorVisual sourceVisual) &&
                sourceVisual.Root != null)
            {
                Vector2 delta = (Vector2)(hitPos - sourceVisual.Root.position);
                if (delta.sqrMagnitude > 0.0001f)
                {
                    hitDir = delta.normalized;
                }
            }

            vfx.SpawnHitImpact(hitPos, hitDir, isBlocked: false);
        }

        private VfxPresenter ResolveVfxPresenter()
        {
            if (_vfxPresenter == null)
            {
                _vfxPresenter = FindAnyObjectByType<VfxPresenter>();
            }

            return _vfxPresenter;
        }

        private void PlayClip(AudioClip clip, bool allowPointFallback)
        {
            if (clip == null)
            {
                return;
            }

            bool keepsAliveOnDeath = !_destroyOnDeath && _rubbleSprite != null;
            if (_audioSource != null && (!allowPointFallback || keepsAliveOnDeath))
            {
                _audioSource.PlayOneShot(clip);
                return;
            }

            if (allowPointFallback && Application.isPlaying)
            {
                AudioSource.PlayClipAtPoint(clip, transform.position);
            }
        }

        private void CompleteDestructionVisuals()
        {
            CacheComponents();
            StopFlashAndRestoreColor();

            Collider2D[] colliders = GetComponentsInChildren<Collider2D>();
            for (int i = 0; i < colliders.Length; i++)
            {
                colliders[i].enabled = false;
            }

            if (!_destroyOnDeath)
            {
                if (_rubbleSprite != null && _spriteRenderer != null)
                {
                    _spriteRenderer.sprite = _rubbleSprite;
                }
                return;
            }

            Unbind();
            if (Application.isPlaying)
            {
                Destroy(gameObject);
            }
            else
            {
                DestroyImmediate(gameObject);
            }
        }
    }
}
