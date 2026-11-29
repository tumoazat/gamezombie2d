using UnityEngine;
using GameZombie.Domain.AI;
using GameZombie.Domain.Health;
using GameZombie.Domain.Input;
using DomainEntityId = GameZombie.Domain.Health.EntityId;

namespace GameZombie.Presentation
{
    /// <summary>
    /// Presentation component synchronizing domain <see cref="ZombieBrain"/> with Unity GameObject and Rigidbody2D.
    /// Supports Phase 1-4 zombie archetypes (Shambler, Runner, Tank, AcidSpitter, ArmoredJuggernaut).
    /// Follows using-unity 2D physics guidelines and ADR-0001, ADR-0002, ADR-0007, ADR-0009.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class ZombiePresenter : MonoBehaviour
    {
        [Header("Role Settings")]
        [SerializeField] private ZombieType _type = ZombieType.Shambler;
        [SerializeField] private string _entityId = "zombie.shambler.01";

        [Header("Visuals")]
        [SerializeField] private SpriteRenderer _spriteRenderer;
        [SerializeField] private Animator _animator;
        [SerializeField] private CombatPresenter _combatPresenter;

        private Rigidbody2D _rigidbody2D;
        private ZombieBrain _brain;
        private DomainEntityId _id;
        private Transform _playerTransform;
        private DomainEntityId _playerId;
        private IHealthService _healthService;
        private bool _isInitialized;

        public ZombieType Type => _type;
        public ZombieRoleConfig RoleConfig => GetRoleConfig(_type);
        public ZombieBrain Brain => _brain;
        public DomainEntityId EntityId => _id.IsValid ? _id : (_id = new DomainEntityId(_entityId));
        public SpriteRenderer SpriteRenderer => _spriteRenderer;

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

        public void Initialize(
            GameBootstrap bootstrap = null,
            ZombieType? overrideType = null,
            string overrideEntityId = null)
        {
            CacheComponents();

            if (overrideType.HasValue)
            {
                _type = overrideType.Value;
            }

            if (!string.IsNullOrWhiteSpace(overrideEntityId))
            {
                _entityId = overrideEntityId.Trim();
            }

            if (bootstrap == null)
            {
                bootstrap = GameBootstrap.Instance;
            }

            UnbindEvents();

            _id = new DomainEntityId(_entityId);
            _playerId = new DomainEntityId("entity.player");

            ZombieRoleConfig config = GetRoleConfig(_type);
            UnityPlayerClock clock = GetComponent<UnityPlayerClock>() ?? gameObject.AddComponent<UnityPlayerClock>();
            IAttackTokenBucket tokenBucket = bootstrap?.AttackTokenBucket ?? new AttackTokenBucket();

            _brain = new ZombieBrain(
                _id,
                config,
                tokenBucket,
                clock,
                new Vector2D(transform.position.x, transform.position.y));

            _brain.OnStateChanged += HandleStateChanged;
            _brain.OnAttackLanded += HandleAttackLanded;
            HandleStateChanged(_brain.CurrentState);

            if (bootstrap != null && bootstrap.HealthService != null)
            {
                _healthService = bootstrap.HealthService;
                _healthService.Register(_id, config.MaxHealth);
                _healthService.DamageApplied += HandleDamageApplied;
                _healthService.EntityDied += HandleEntityDied;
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

            _isInitialized = true;
        }

        public void TickBrain(Vector2 playerPosition, bool playerVisible = true)
        {
            if (_brain == null)
            {
                return;
            }

            _brain.Tick(new Vector2D(playerPosition.x, playerPosition.y), playerVisible, _playerId);

            // Sprite facing direction
            if (_spriteRenderer != null && Mathf.Abs(_brain.Velocity.X) > 0.05f)
            {
                _spriteRenderer.flipX = _brain.Velocity.X < 0f;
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

            if (_spriteRenderer == null)
            {
                _spriteRenderer = GetComponent<SpriteRenderer>() ?? GetComponentInChildren<SpriteRenderer>();
            }

            if (_animator == null)
            {
                _animator = GetComponent<Animator>() ?? GetComponentInChildren<Animator>();
            }
        }

        private void UnbindEvents()
        {
            if (_healthService != null)
            {
                _healthService.DamageApplied -= HandleDamageApplied;
                _healthService.EntityDied -= HandleEntityDied;
                _healthService = null;
            }
            else if (GameBootstrap.Instance != null && GameBootstrap.Instance.HealthService != null)
            {
                GameBootstrap.Instance.HealthService.DamageApplied -= HandleDamageApplied;
                GameBootstrap.Instance.HealthService.EntityDied -= HandleEntityDied;
            }

            if (_brain != null)
            {
                _brain.OnStateChanged -= HandleStateChanged;
                _brain.OnAttackLanded -= HandleAttackLanded;
            }
        }

        private void HandleAttackLanded(AttackIntent intent)
        {
            IHealthService healthService = _healthService ?? GameBootstrap.Instance?.HealthService;
            if (healthService == null || !intent.TargetId.IsValid)
            {
                return;
            }

            DamageCause cause = _type == ZombieType.AcidSpitter ? DamageCause.Projectile : DamageCause.Melee;
            DamageRequest request = new DamageRequest(
                GameZombie.Domain.Combat.HitResolver.GenerateHitId("zombie"),
                _id,
                intent.TargetId,
                Mathf.Max(1, Mathf.RoundToInt(intent.Damage)),
                0f,
                cause,
                false);
            healthService.ApplyDamage(request);
        }

        private void HandleDamageApplied(DamageAppliedEvent evt)
        {
            if (evt.Request.Target == _id && _brain != null && _brain.CurrentState != ZombieBehaviorState.Dead)
            {
                _brain.ApplyStagger(0.5f);
            }
        }

        private void HandleEntityDied(EntityDiedEvent evt)
        {
            if (evt.Entity == _id && _brain != null)
            {
                _brain.NotifyDeath();
                if (_rigidbody2D != null)
                {
                    _rigidbody2D.linearVelocity = Vector2.zero;
                }

                Collider2D col = GetComponent<Collider2D>();
                if (col != null)
                {
                    col.enabled = false;
                }
            }
        }

        private void Update()
        {
            if (_brain == null)
            {
                return;
            }

            bool playerVisible = _playerTransform != null;
            Vector2 playerPos = playerVisible
                ? (Vector2)_playerTransform.position
                : Vector2.zero;

            TickBrain(playerPos, playerVisible);
        }

        private void FixedUpdate()
        {
            if (_brain != null && _rigidbody2D != null)
            {
                _rigidbody2D.linearVelocity = new Vector2(_brain.Velocity.X, _brain.Velocity.Y);
            }
        }

        private void HandleStateChanged(ZombieBehaviorState state)
        {
            if (_animator != null)
            {
                _animator.SetInteger("BehaviorState", (int)state);
            }
        }

        private static ZombieRoleConfig GetRoleConfig(ZombieType type)
        {
            return ZombieRoleConfig.ForType(type);
        }
    }
}
