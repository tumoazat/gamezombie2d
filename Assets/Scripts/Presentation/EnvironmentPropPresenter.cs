using UnityEngine;
using GameZombie.Domain.Health;
using DomainEntityId = GameZombie.Domain.Health.EntityId;

namespace GameZombie.Presentation
{
    /// <summary>
    /// Presentation component for tactical environment props & combat cover
    /// (wooden/military crates, hazard/fuel barrels, sandbag/concrete barricades, rubble).
    /// Destructible props register with HealthService and swap to debris visuals upon destruction;
    /// indestructible cover blocks shots and surfaces Blocked feedback via CombatPresenter / VfxPresenter.
    /// </summary>
    public sealed class EnvironmentPropPresenter : MonoBehaviour
    {
        [Header("Prop Identity & Health")]
        [SerializeField] private string _propId = "prop.crate.01";
        [SerializeField] private int _maxHealth = 50;
        [SerializeField] private bool _isDestructible = true;

        [Header("Visuals & Physics")]
        [SerializeField] private SpriteRenderer _spriteRenderer;
        [SerializeField] private Collider2D _collider2D;
        [SerializeField] private Sprite _destroyedSprite;

        private DomainEntityId _id;
        private IHealthService _healthService;
        private CombatPresenter _combatPresenter;
        private bool _registeredInHealth;

        public DomainEntityId EntityId => _id;
        public bool IsDestructible => _isDestructible;

        public void Configure(string propId, int maxHealth, bool isDestructible, Sprite destroyedSprite = null)
        {
            _propId = string.IsNullOrWhiteSpace(propId) ? _propId : propId.Trim();
            _maxHealth = Mathf.Max(1, maxHealth);
            _isDestructible = isDestructible;
            _destroyedSprite = destroyedSprite;
            _id = new DomainEntityId(_propId);
        }

        private void Awake()
        {
            _id = new DomainEntityId(_propId);

            if (_spriteRenderer == null)
            {
                _spriteRenderer = GetComponent<SpriteRenderer>() ?? GetComponentInChildren<SpriteRenderer>();
            }

            if (_collider2D == null)
            {
                _collider2D = GetComponent<Collider2D>() ?? GetComponentInChildren<Collider2D>();
            }
        }

        private void Start()
        {
            if (!_id.IsValid && !string.IsNullOrWhiteSpace(_propId))
            {
                _id = new DomainEntityId(_propId);
            }

            GameBootstrap bootstrap = GameBootstrap.Instance;
            if (bootstrap != null && bootstrap.HealthService != null)
            {
                _healthService = bootstrap.HealthService;
                if (_isDestructible && _id.IsValid)
                {
                    _registeredInHealth = _healthService.Register(_id, Mathf.Max(1, _maxHealth));
                    _healthService.EntityDied += HandleEntityDied;
                }
            }

            _combatPresenter = FindAnyObjectByType<CombatPresenter>();
            if (_combatPresenter != null && _id.IsValid)
            {
                _combatPresenter.RegisterActor(_id, transform, _spriteRenderer);
            }
        }

        private void OnDestroy()
        {
            if (_healthService != null)
            {
                _healthService.EntityDied -= HandleEntityDied;
                if (_registeredInHealth && _id.IsValid)
                {
                    _healthService.Unregister(_id);
                    _registeredInHealth = false;
                }
            }

            if (_combatPresenter != null && _id.IsValid)
            {
                _combatPresenter.UnregisterActor(_id);
            }
        }

        private void HandleEntityDied(EntityDiedEvent evt)
        {
            if (evt.Entity != _id)
            {
                return;
            }

            if (_collider2D != null)
            {
                _collider2D.enabled = false;
            }

            if (_spriteRenderer != null)
            {
                if (_destroyedSprite != null)
                {
                    _spriteRenderer.sprite = _destroyedSprite;
                }
                else
                {
                    _spriteRenderer.color = new Color(0.35f, 0.35f, 0.35f, 0.6f);
                }

                _spriteRenderer.sortingLayerName = "GroundDecals";
            }
        }
    }
}
