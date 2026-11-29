using System.Collections.Generic;
using UnityEngine;
using GameZombie.Domain.Environment;
using GameZombie.Domain.Health;
using DomainEntityId = GameZombie.Domain.Health.EntityId;

namespace GameZombie.Presentation
{
    /// <summary>
    /// Presentation component for Phase 4 environmental floor hazards
    /// (Prop_Hazard_AcidPool.prefab and Prop_Hazard_FirePool.prefab).
    /// Synchronizes Unity 2D trigger / overlap queries with domain <see cref="HazardZoneLogic"/>.
    /// Follows using-unity 2D physics guidelines and ADR-0001, ADR-0002, ADR-0007.
    /// </summary>
    public sealed class HazardZonePresenter : MonoBehaviour
    {
        [Header("Hazard Configuration")]
        [SerializeField] private string _hazardId = "hazard.acid_pool.01";
        [SerializeField] private HazardZoneType _hazardType = HazardZoneType.AcidPool;
        [SerializeField] private int _damagePerTick = 12;
        [SerializeField] private float _tickInterval = 0.75f;
        [SerializeField] private float _radius = 1.4f;

        [Header("Visuals & Trigger Collider")]
        [SerializeField] private SpriteRenderer _spriteRenderer;
        [SerializeField] private CircleCollider2D _triggerCollider;

        private HazardZoneLogic _logic;
        private bool _isInitialized;

        public string HazardId => _hazardId;
        public HazardZoneType HazardType => _hazardType;
        public int DamagePerTick => _damagePerTick;
        public float TickInterval => _tickInterval;
        public float Radius => _radius;
        public SpriteRenderer SpriteRenderer => _spriteRenderer;
        public CircleCollider2D TriggerCollider => _triggerCollider;
        public HazardZoneLogic Logic => EnsureLogic();

        public void Configure(
            string hazardId,
            HazardZoneType hazardType,
            int damagePerTick = 12,
            float tickInterval = 0.75f,
            float radius = 1.4f)
        {
            _hazardId = string.IsNullOrWhiteSpace(hazardId) ? "hazard.acid_pool.01" : hazardId.Trim();
            _hazardType = hazardType;
            _damagePerTick = Mathf.Max(1, damagePerTick);
            _tickInterval = Mathf.Max(0.05f, tickInterval);
            _radius = Mathf.Max(0.1f, radius);

            if (_triggerCollider == null)
            {
                _triggerCollider = GetComponent<CircleCollider2D>();
            }

            if (_triggerCollider != null)
            {
                _triggerCollider.isTrigger = true;
                _triggerCollider.radius = _radius;
                _triggerCollider.enabled = true;
            }

            _logic = new HazardZoneLogic(
                _hazardId,
                _hazardType,
                _damagePerTick,
                _tickInterval,
                _radius,
                GameBootstrap.Instance?.EventBus);
        }

        private void Awake()
        {
            if (_spriteRenderer == null)
            {
                _spriteRenderer = GetComponent<SpriteRenderer>() ?? GetComponentInChildren<SpriteRenderer>();
            }

            if (_triggerCollider == null)
            {
                _triggerCollider = GetComponent<CircleCollider2D>() ?? GetComponentInChildren<CircleCollider2D>();
            }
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
            if (bootstrap == null)
            {
                bootstrap = GameBootstrap.Instance;
            }

            if (_spriteRenderer == null)
            {
                _spriteRenderer = GetComponent<SpriteRenderer>() ?? GetComponentInChildren<SpriteRenderer>();
            }

            if (_triggerCollider == null)
            {
                _triggerCollider = GetComponent<CircleCollider2D>();
                if (_triggerCollider == null)
                {
                    _triggerCollider = gameObject.AddComponent<CircleCollider2D>();
                }
            }

            _triggerCollider.isTrigger = true;
            _triggerCollider.radius = _radius;
            _triggerCollider.enabled = true;

            _logic = new HazardZoneLogic(
                _hazardId,
                _hazardType,
                _damagePerTick,
                _tickInterval,
                _radius,
                bootstrap?.EventBus);

            _isInitialized = true;
        }

        public DamageResult StepHazardOnTarget(DomainEntityId targetId, float currentTime = -1f)
        {
            IHealthService healthService = GameBootstrap.Instance?.HealthService;
            return EnsureLogic().TryApplyHazardTick(targetId, healthService, currentTime);
        }

        public int StepHazardOverlap(float currentTime = -1f)
        {
            Physics2D.SyncTransforms();

            HashSet<DomainEntityId> processedTargets = new HashSet<DomainEntityId>();
            int damagedCount = 0;

            Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, _radius);
            for (int i = 0; i < hits.Length; i++)
            {
                Collider2D hit = hits[i];
                if (hit == null || hit == _triggerCollider || hit.gameObject == gameObject)
                {
                    continue;
                }

                DomainEntityId actorId = ResolveActorEntityId(hit);
                if (actorId.IsValid && processedTargets.Add(actorId))
                {
                    if (StepHazardOnTarget(actorId, currentTime).Accepted)
                    {
                        damagedCount++;
                    }
                }
            }

            PlayerPresenter[] players = FindObjectsByType<PlayerPresenter>();
            for (int i = 0; i < players.Length; i++)
            {
                PlayerPresenter player = players[i];
                if (player != null &&
                    player.isActiveAndEnabled &&
                    player.EntityId.IsValid &&
                    Vector2.Distance(transform.position, player.transform.position) <= _radius &&
                    processedTargets.Add(player.EntityId))
                {
                    if (StepHazardOnTarget(player.EntityId, currentTime).Accepted)
                    {
                        damagedCount++;
                    }
                }
            }

            ZombiePresenter[] zombies = FindObjectsByType<ZombiePresenter>();
            for (int i = 0; i < zombies.Length; i++)
            {
                ZombiePresenter zombie = zombies[i];
                if (zombie != null &&
                    zombie.isActiveAndEnabled &&
                    zombie.EntityId.IsValid &&
                    Vector2.Distance(transform.position, zombie.transform.position) <= _radius &&
                    processedTargets.Add(zombie.EntityId))
                {
                    if (StepHazardOnTarget(zombie.EntityId, currentTime).Accepted)
                    {
                        damagedCount++;
                    }
                }
            }

            return damagedCount;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            TryTickTriggerTarget(other, Time.time);
        }

        private void OnTriggerStay2D(Collider2D other)
        {
            TryTickTriggerTarget(other, Time.time);
        }

        private void TryTickTriggerTarget(Collider2D other, float currentTime)
        {
            if (other == null || other == _triggerCollider || other.gameObject == gameObject)
            {
                return;
            }

            PlayerPresenter player = other.GetComponentInParent<PlayerPresenter>();
            if (player != null && player.EntityId.IsValid)
            {
                StepHazardOnTarget(player.EntityId, currentTime);
            }
        }

        private static DomainEntityId ResolveActorEntityId(Collider2D collider)
        {
            PlayerPresenter player = collider.GetComponentInParent<PlayerPresenter>();
            if (player != null && player.EntityId.IsValid)
            {
                return player.EntityId;
            }

            ZombiePresenter zombie = collider.GetComponentInParent<ZombiePresenter>();
            if (zombie != null && zombie.EntityId.IsValid)
            {
                return zombie.EntityId;
            }

            return default;
        }

        private HazardZoneLogic EnsureLogic()
        {
            if (_logic == null)
            {
                _logic = new HazardZoneLogic(
                    _hazardId,
                    _hazardType,
                    _damagePerTick,
                    _tickInterval,
                    _radius,
                    GameBootstrap.Instance?.EventBus);
            }

            return _logic;
        }
    }
}
