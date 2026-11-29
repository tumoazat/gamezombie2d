using UnityEngine;
using GameZombie.Domain.AI;
using GameZombie.Domain.Combat;
using GameZombie.Domain.Health;
using GameZombie.Domain.Input;
using GameZombie.Domain.Inventory;
using DomainEntityId = GameZombie.Domain.Health.EntityId;

namespace GameZombie.Presentation
{
    /// <summary>
    /// Presentation component synchronizing domain <see cref="CleanupSoldierBrain"/> with Unity GameObject,
    /// Rigidbody2D, LineRenderer laser telegraph, Animator, HealthService, and InventoryService loot drops.
    /// Follows using-unity 2D physics guidelines and ADR-0001, ADR-0002, ADR-0007, ADR-0008, ADR-0009.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class CleanupSoldierPresenter : MonoBehaviour
    {
        [Header("Soldier Identity & Health")]
        [SerializeField] private string _entityId = "enemy.cleanup_soldier.01";
        [SerializeField] private int _maxHealth = 60;

        [Header("Visuals & Telegraph")]
        [SerializeField] private SpriteRenderer _spriteRenderer;
        [SerializeField] private Animator _animator;
        [SerializeField] private LineRenderer _laserSightRenderer;
        [SerializeField] private CombatPresenter _combatPresenter;

        private Rigidbody2D _rigidbody2D;
        private Collider2D _collider2D;
        private CleanupSoldierBrain _brain;
        private DomainEntityId _id;
        private DomainEntityId _playerId;
        private Transform _playerTransform;
        private IHealthService _healthService;
        private IInventoryService _inventoryService;
        private bool _isInitialized;

        public DomainEntityId EntityId => _id.IsValid ? _id : (_id = new DomainEntityId(_entityId));
        public CleanupSoldierBrain Brain => _brain;
        public SpriteRenderer SpriteRenderer => _spriteRenderer;
        public LineRenderer LaserSightRenderer => _laserSightRenderer;
        public bool IsLaserSightActive => _brain != null && _brain.IsLaserSightActive;
        public CleanupSoldierState CurrentState => _brain != null ? _brain.CurrentState : CleanupSoldierState.Walk;

        private void Awake()
        {
            CacheComponents();
            _id = new DomainEntityId(_entityId);
            _playerId = new DomainEntityId("entity.player");
        }

        private void Start()
        {
            if (!_isInitialized)
            {
                Initialize(GameBootstrap.Instance);
            }
        }

        public void Initialize(GameBootstrap bootstrap = null)
        {
            CacheComponents();
            if (_spriteRenderer == null)
            {
                _spriteRenderer = gameObject.AddComponent<SpriteRenderer>();
            }

            if (bootstrap == null)
            {
                bootstrap = GameBootstrap.Instance;
            }

            UnbindEvents();

            _id = new DomainEntityId(_entityId);
            _playerId = new DomainEntityId("entity.player");

            UnityPlayerClock clock = GetComponent<UnityPlayerClock>() ?? gameObject.AddComponent<UnityPlayerClock>();
            int validMaxHealth = Mathf.Max(1, _maxHealth);
            CleanupSoldierConfig config = new CleanupSoldierConfig
            {
                MaxHealth = validMaxHealth
            };

            _brain = new CleanupSoldierBrain(
                _id,
                config,
                clock,
                new Vector2D(transform.position.x, transform.position.y));

            ConfigureLaserSightRenderer();

            _brain.OnStateChanged += HandleStateChanged;
            _brain.OnBurstFired += HandleBurstFired;

            if (bootstrap != null)
            {
                _inventoryService = bootstrap.InventoryService;

                if (bootstrap.HealthService != null)
                {
                    _healthService = bootstrap.HealthService;
                    _healthService.Register(_id, validMaxHealth);
                    _healthService.DamageApplied += HandleDamageApplied;
                    _healthService.EntityDied += HandleEntityDied;
                }
            }

            GameObject playerObj = GameObject.FindWithTag("Player");
            if (playerObj != null)
            {
                _playerTransform = playerObj.transform;
            }
            else
            {
                PlayerPresenter playerPresenter = FindAnyObjectByType<PlayerPresenter>();
                if (playerPresenter != null)
                {
                    _playerTransform = playerPresenter.transform;
                }
            }

            if (_combatPresenter == null)
            {
                _combatPresenter = FindAnyObjectByType<CombatPresenter>();
            }

            if (_combatPresenter != null)
            {
                _combatPresenter.RegisterActor(_id, transform, _spriteRenderer);
            }

            HandleStateChanged(_brain.CurrentState);
            _isInitialized = true;
        }

        public void TickBrain(Vector2 playerPosition)
        {
            if (_brain == null)
            {
                return;
            }

            _brain.Tick(new Vector2D(playerPosition.x, playerPosition.y), true, _playerId);

            if (_laserSightRenderer != null)
            {
                _laserSightRenderer.enabled = _brain.IsLaserSightActive;
                if (_brain.IsLaserSightActive)
                {
                    Vector3 origin = new Vector3(_brain.Position.X, _brain.Position.Y, 0f);
                    Vector3 target = new Vector3(playerPosition.x, playerPosition.y, 0f);
                    _laserSightRenderer.SetPosition(0, origin);
                    _laserSightRenderer.SetPosition(1, target);
                }
            }

            if (_spriteRenderer != null)
            {
                if (Mathf.Abs(_brain.Velocity.X) > 0.05f)
                {
                    _spriteRenderer.flipX = _brain.Velocity.X < 0f;
                }
                else if (Mathf.Abs(_brain.AimDirection.X) > 0.05f)
                {
                    _spriteRenderer.flipX = _brain.AimDirection.X < 0f;
                }
            }
        }

        private void Update()
        {
            if (_brain == null)
            {
                return;
            }

            Vector2 playerPos = _playerTransform != null
                ? (Vector2)_playerTransform.position
                : Vector2.zero;

            TickBrain(playerPos);
        }

        private void FixedUpdate()
        {
            if (_brain != null && _rigidbody2D != null)
            {
                _rigidbody2D.linearVelocity = new Vector2(_brain.Velocity.X, _brain.Velocity.Y);
            }
        }

        private void OnDestroy()
        {
            UnbindEvents();

            if (_combatPresenter != null && _id.IsValid)
            {
                _combatPresenter.UnregisterActor(_id);
            }
        }

        private void CacheComponents()
        {
            if (_rigidbody2D == null)
            {
                _rigidbody2D = GetComponent<Rigidbody2D>();
            }

            if (_rigidbody2D != null)
            {
                _rigidbody2D.gravityScale = 0f;
                _rigidbody2D.freezeRotation = true;
            }

            if (_collider2D == null)
            {
                _collider2D = GetComponent<Collider2D>() ?? GetComponentInChildren<Collider2D>();
            }

            if (_spriteRenderer == null)
            {
                _spriteRenderer = GetComponent<SpriteRenderer>() ?? GetComponentInChildren<SpriteRenderer>();
            }

            if (_animator == null)
            {
                _animator = GetComponent<Animator>() ?? GetComponentInChildren<Animator>();
            }
        }

        private void ConfigureLaserSightRenderer()
        {
            if (_laserSightRenderer == null)
            {
                _laserSightRenderer = GetComponent<LineRenderer>() ?? GetComponentInChildren<LineRenderer>();
                if (_laserSightRenderer == null)
                {
                    _laserSightRenderer = gameObject.AddComponent<LineRenderer>();
                }
            }

            Color laserColor = new Color(1f, 0.15f, 0.15f, 0.85f);
            _laserSightRenderer.sortingLayerName = "Telegraph";
            _laserSightRenderer.startWidth = 0.05f;
            _laserSightRenderer.endWidth = 0.05f;
            _laserSightRenderer.positionCount = 2;
            _laserSightRenderer.useWorldSpace = true;
            _laserSightRenderer.startColor = laserColor;
            _laserSightRenderer.endColor = laserColor;
            _laserSightRenderer.enabled = false;
        }

        private void UnbindEvents()
        {
            if (_healthService != null)
            {
                _healthService.DamageApplied -= HandleDamageApplied;
                _healthService.EntityDied -= HandleEntityDied;
                _healthService = null;
            }

            if (_brain != null)
            {
                _brain.OnStateChanged -= HandleStateChanged;
                _brain.OnBurstFired -= HandleBurstFired;
            }
        }

        private void HandleDamageApplied(DamageAppliedEvent evt)
        {
            if (evt.Request.Target != _id || _brain == null || _brain.IsDead)
            {
                return;
            }

            float staggerAmount = evt.AmountApplied >= 18 ? 16f : 8f;
            _brain.ApplyStagger(staggerAmount);

            if (_laserSightRenderer != null)
            {
                _laserSightRenderer.enabled = _brain.IsLaserSightActive;
            }
        }

        private void HandleEntityDied(EntityDiedEvent evt)
        {
            if (evt.Entity != _id || _brain == null)
            {
                return;
            }

            _brain.NotifyDeath();

            if (_collider2D != null)
            {
                _collider2D.enabled = false;
            }

            Collider2D[] allColliders = GetComponentsInChildren<Collider2D>();
            for (int i = 0; i < allColliders.Length; i++)
            {
                allColliders[i].enabled = false;
            }

            if (_laserSightRenderer != null)
            {
                _laserSightRenderer.enabled = false;
            }

            if (_rigidbody2D != null)
            {
                _rigidbody2D.linearVelocity = Vector2.zero;
            }

            if (_animator != null)
            {
                _animator.SetInteger("BehaviorState", (int)CleanupSoldierState.Death);
            }

            IInventoryService inventory = _inventoryService ?? GameBootstrap.Instance?.InventoryService;
            if (inventory != null)
            {
                inventory.TryAdd(new ItemId("ammo.rifle"), 15);
                inventory.TryAdd(new ItemId("ammo.smg"), 20);
            }
        }

        private void HandleStateChanged(CleanupSoldierState state)
        {
            if (_animator != null)
            {
                _animator.SetInteger("BehaviorState", (int)state);
            }

            if (_laserSightRenderer != null)
            {
                _laserSightRenderer.enabled = _brain != null && _brain.IsLaserSightActive;
            }
        }

        private void HandleBurstFired(SoldierBurstFireEvent evt)
        {
            IHealthService healthService = _healthService ?? GameBootstrap.Instance?.HealthService;
            if (healthService == null || evt.Damage <= 0)
            {
                return;
            }

            DomainEntityId targetId = evt.TargetId.IsValid ? evt.TargetId : _playerId;
            if (!targetId.IsValid)
            {
                return;
            }

            DamageRequest request = new DamageRequest(
                HitResolver.GenerateHitId("soldier"),
                _id,
                targetId,
                evt.Damage,
                staggerAmount: 5f,
                cause: DamageCause.Bullet,
                canInterrupt: false);

            healthService.ApplyDamage(request);
        }
    }
}
