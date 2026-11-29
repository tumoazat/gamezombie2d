using UnityEngine;
using GameZombie.Domain.AI;
using GameZombie.Domain.Combat;
using GameZombie.Domain.Health;
using GameZombie.Domain.Input;
using DomainEntityId = GameZombie.Domain.Health.EntityId;

namespace GameZombie.Presentation
{
    /// <summary>
    /// Presentation component synchronizing domain <see cref="BioTitanBossBrain"/> with Unity GameObject,
    /// Rigidbody2D, SpriteRenderer, Animator, and HealthService.
    /// Follows using-unity 2D physics guidelines and ADR-0001, ADR-0002, ADR-0007, ADR-0008, ADR-0009.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class BossPresenter : MonoBehaviour
    {
        [Header("Boss Identity & Health")]
        [SerializeField] private string _entityId = "boss.biotitan.01";
        [SerializeField] private int _maxHealth = 1200;

        [Header("Visuals & Dependencies")]
        [SerializeField] private SpriteRenderer _spriteRenderer;
        [SerializeField] private Animator _animator;
        [SerializeField] private CombatPresenter _combatPresenter;
        [SerializeField] private Color _phase1Color = Color.white;
        [SerializeField] private Color _phase2EnragedColor = new Color(1f, 0.55f, 0.55f, 1f);

        [Header("Ground Telegraph Indicator (Sorting Layer: Telegraph)")]
        [SerializeField] private SpriteRenderer _telegraphRenderer;
        [SerializeField] private Sprite _groundSlamTelegraphSprite;
        [SerializeField] private Sprite _armSweepTelegraphSprite;
        [SerializeField] private Color _groundSlamTelegraphColor = new Color(1f, 0.18f, 0.18f, 0.75f);
        [SerializeField] private Color _armSweepTelegraphColor = new Color(1f, 0.35f, 0.12f, 0.78f);

        [Header("Audio & Camera Feedback")]
        [SerializeField] private CameraFeedbackPresenter _cameraFeedback;
        [SerializeField] private ProceduralAudioPresenter _audioPresenter;

        private Rigidbody2D _rigidbody2D;
        private Collider2D _collider2D;
        private BioTitanBossBrain _brain;
        private DomainEntityId _id;
        private DomainEntityId _playerId;
        private Transform _playerTransform;
        private IHealthService _healthService;
        private VfxPresenter _vfxPresenter;
        private bool _isInitialized;

        public DomainEntityId EntityId => _id.IsValid ? _id : (_id = new DomainEntityId(_entityId));
        public BioTitanBossBrain Brain => _brain;
        public SpriteRenderer SpriteRenderer => _spriteRenderer;
        public SpriteRenderer TelegraphRenderer => _telegraphRenderer;
        public Sprite GroundSlamTelegraphSprite => _groundSlamTelegraphSprite;
        public Sprite ArmSweepTelegraphSprite => _armSweepTelegraphSprite;
        public int CurrentPhase => _brain != null ? (int)_brain.CurrentPhase : 1;
        public float AttackSpeedMultiplier => _brain != null ? _brain.AttackSpeedMultiplier : 1.0f;
        public bool IsWeakPointExposed => _brain != null && _brain.IsWeakPointExposed;
        public bool IsDowned => _brain != null && _brain.IsDowned;
        public bool IsTelegraphing => _brain != null && _brain.IsTelegraphing;
        public BossAttackType CurrentAttack => _brain != null ? _brain.CurrentAttack : BossAttackType.None;
        public float TelegraphRadius => _brain != null ? _brain.TelegraphRadius : 0f;
        public float TelegraphProgress => _brain != null ? _brain.TelegraphProgress : 0f;

        public void SetFeedbackPresenters(CameraFeedbackPresenter cameraFeedback, ProceduralAudioPresenter audioPresenter)
        {
            _cameraFeedback = cameraFeedback;
            _audioPresenter = audioPresenter;
        }

        public void SetWeakPointExposed(bool exposed) => _brain?.SetWeakPointExposed(exposed);

        public void ConfigureTelegraphSprites(Sprite groundSlamSprite, Sprite armSweepSprite)
        {
            _groundSlamTelegraphSprite = groundSlamSprite;
            _armSweepTelegraphSprite = armSweepSprite;
            UpdateTelegraphVisual();
        }

        public void ForceStartTelegraph(BossAttackType attackType)
        {
            _brain?.ForceStartTelegraph(attackType);
            UpdateTelegraphVisual();
        }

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
            BioTitanBossConfig config = new BioTitanBossConfig
            {
                MaxHealth = validMaxHealth
            };

            _brain = new BioTitanBossBrain(
                _id,
                config,
                clock,
                new Vector2D(transform.position.x, transform.position.y));

            _brain.OnStateChanged += HandleStateChanged;
            _brain.OnPhaseChanged += HandlePhaseChanged;
            _brain.OnAttackExecuted += HandleAttackExecuted;

            if (_spriteRenderer != null)
            {
                _spriteRenderer.color = _phase1Color;
            }

            if (bootstrap != null && bootstrap.HealthService != null)
            {
                _healthService = bootstrap.HealthService;
                _healthService.Register(_id, validMaxHealth);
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

            if (_animator != null)
            {
                _animator.SetInteger("BehaviorState", (int)_brain.AnimatorState);
                _animator.SetFloat("AttackSpeed", _brain.AttackSpeedMultiplier);
            }

            EnsureTelegraphRenderer();
            UpdateTelegraphVisual();

            _isInitialized = true;
        }

        public void TickBrain(Vector2 playerPosition)
        {
            if (_brain == null)
            {
                return;
            }

            _brain.Tick(new Vector2D(playerPosition.x, playerPosition.y), _playerId);

            if (_brain.IsAirborneLeap)
            {
                if (_collider2D != null) _collider2D.enabled = false;
                transform.position = new Vector3(
                    _brain.Position.X,
                    _brain.Position.Y + (_brain.JumpArcHeight * 0.45f),
                    transform.position.z);
            }
            else if (!_brain.IsDead && _collider2D != null && !_collider2D.enabled)
            {
                _collider2D.enabled = true;
                transform.position = new Vector3(_brain.Position.X, _brain.Position.Y, transform.position.z);
            }

            if (_spriteRenderer != null && Mathf.Abs(_brain.Velocity.X) > 0.05f)
            {
                _spriteRenderer.flipX = _brain.Velocity.X < 0f;
            }

            UpdateTelegraphVisual();
        }

        public void UpdateTelegraphVisual()
        {
            EnsureTelegraphRenderer();

            if (_brain == null || (!_brain.IsTelegraphing && !_brain.IsAirborneLeap) || _brain.IsDead)
            {
                _telegraphRenderer.enabled = false;
                return;
            }

            _telegraphRenderer.enabled = true;
            _telegraphRenderer.sortingLayerName = "Telegraph";
            _telegraphRenderer.sortingOrder = 5;

            BossAttackType atk = _brain.CurrentAttack;
            bool isConeOrCorridor = atk == BossAttackType.ArmSweep || atk == BossAttackType.BulldozerCharge;
            _telegraphRenderer.sprite = isConeOrCorridor
                ? (_armSweepTelegraphSprite != null ? _armSweepTelegraphSprite : _groundSlamTelegraphSprite)
                : (_groundSlamTelegraphSprite != null ? _groundSlamTelegraphSprite : _armSweepTelegraphSprite);

            Color baseColor = isConeOrCorridor ? _armSweepTelegraphColor : _groundSlamTelegraphColor;
            float progress = _brain.IsAirborneLeap ? 1.0f : Mathf.Clamp01(_brain.TelegraphProgress);
            baseColor.a = Mathf.Lerp(0.45f, 0.92f, progress);
            _telegraphRenderer.color = baseColor;

            float radiusScale = Mathf.Max(0.85f, (_brain.TelegraphRadius / 3.0f) * Mathf.Lerp(0.8f, 1.08f, progress));
            if (atk == BossAttackType.BulldozerCharge)
            {
                _telegraphRenderer.transform.localScale = new Vector3(radiusScale * 1.95f, radiusScale * 0.65f, 1f);
            }
            else
            {
                _telegraphRenderer.transform.localScale = new Vector3(radiusScale, radiusScale, 1f);
            }

            if (atk == BossAttackType.LeapSlam || atk == BossAttackType.ToxicMortar)
            {
                // Place warning circle directly under the locked player landing zone!
                _telegraphRenderer.transform.position = new Vector3(
                    _brain.TargetLandingPosition.X,
                    _brain.TargetLandingPosition.Y,
                    0f);
                _telegraphRenderer.transform.localRotation = Quaternion.identity;
            }
            else
            {
                _telegraphRenderer.transform.localPosition = Vector3.zero;
                if (isConeOrCorridor)
                {
                    Vector2 aim = new Vector2(_brain.AimDirection.X, _brain.AimDirection.Y);
                    float angle = aim.sqrMagnitude > 0.001f ? Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg : 0f;
                    _telegraphRenderer.transform.localRotation = Quaternion.Euler(0f, 0f, angle);
                }
                else
                {
                    _telegraphRenderer.transform.localRotation = Quaternion.identity;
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
                _brain.OnPhaseChanged -= HandlePhaseChanged;
                _brain.OnAttackExecuted -= HandleAttackExecuted;
            }
        }

        private void HandleDamageApplied(DamageAppliedEvent evt)
        {
            if (evt.Request.Target != _id || _brain == null || _brain.IsDead)
            {
                return;
            }

            bool wasWeakPointHit = IsWeakPointExposed || evt.Request.CanInterrupt;
            if (wasWeakPointHit)
            {
                _brain.EvaluateIncomingDamage(evt.AmountApplied, true);

                if (_vfxPresenter == null)
                {
                    _vfxPresenter = FindAnyObjectByType<VfxPresenter>();
                }

                if (_vfxPresenter != null)
                {
                    _vfxPresenter.SpawnHitImpact(transform.position, Vector2.up, isBlocked: false);
                }
            }

            int currentHealth = evt.RemainingHealth;
            int maxHealth = Mathf.Max(1, _maxHealth);
            if (_healthService != null)
            {
                HealthSnapshot snapshot = _healthService.Read(_id);
                if (snapshot.MaxHealth > 0)
                {
                    currentHealth = snapshot.CurrentHealth;
                    maxHealth = snapshot.MaxHealth;
                }
            }

            _brain.NotifyHealthChanged(currentHealth, maxHealth);

            if (_animator != null)
            {
                _animator.SetFloat("AttackSpeed", _brain.AttackSpeedMultiplier);
            }
        }

        private void HandleEntityDied(EntityDiedEvent evt)
        {
            if (evt.Entity != _id || _brain == null)
            {
                return;
            }

            _brain.NotifyDeath();

            GameBootstrap bootstrap = GameBootstrap.Instance;
            if (bootstrap?.ExtractionSessionService != null)
            {
                bootstrap.ExtractionSessionService.NotifyBossDefeatedAndGrantEscapeKey(_id, bootstrap.InventoryService);
            }

            if (_collider2D != null)
            {
                _collider2D.enabled = false;
            }

            Collider2D[] allColliders = GetComponentsInChildren<Collider2D>();
            for (int i = 0; i < allColliders.Length; i++)
            {
                allColliders[i].enabled = false;
            }

            if (_rigidbody2D != null)
            {
                _rigidbody2D.linearVelocity = Vector2.zero;
            }

            if (_animator != null)
            {
                _animator.SetInteger("BehaviorState", (int)BossAnimatorState.Death);
            }

            UpdateTelegraphVisual();
        }

        private void HandleStateChanged(BossAnimatorState state)
        {
            if (_animator != null)
            {
                _animator.SetInteger("BehaviorState", (int)state);
                if (_brain != null)
                {
                    _animator.SetFloat("AttackSpeed", _brain.AttackSpeedMultiplier);
                }
            }

            UpdateTelegraphVisual();
        }

        private void EnsureTelegraphRenderer()
        {
            if (_telegraphRenderer != null)
            {
                return;
            }

            Transform existingChild = transform.Find("BossTelegraphIndicator");
            GameObject indicatorObj;
            if (existingChild != null)
            {
                indicatorObj = existingChild.gameObject;
            }
            else
            {
                indicatorObj = new GameObject("BossTelegraphIndicator");
                indicatorObj.transform.SetParent(transform, false);
                indicatorObj.transform.localPosition = Vector3.zero;
            }

            _telegraphRenderer = indicatorObj.GetComponent<SpriteRenderer>();
            if (_telegraphRenderer == null)
            {
                _telegraphRenderer = indicatorObj.AddComponent<SpriteRenderer>();
            }

            _telegraphRenderer.sortingLayerName = "Telegraph";
            _telegraphRenderer.sortingOrder = 5;
            _telegraphRenderer.enabled = false;
        }

        private void HandlePhaseChanged(BossCombatPhase phase)
        {
            if (_spriteRenderer != null)
            {
                _spriteRenderer.color = phase == BossCombatPhase.Phase2Enraged
                    ? _phase2EnragedColor
                    : _phase1Color;
            }

            if (_animator != null && _brain != null)
            {
                _animator.SetFloat("AttackSpeed", _brain.AttackSpeedMultiplier);
            }
        }

        private void HandleAttackExecuted(BossAttackEvent evt)
        {
            CameraFeedbackPresenter cameraFeedback = _cameraFeedback != null
                ? _cameraFeedback
                : UnityEngine.Object.FindAnyObjectByType<CameraFeedbackPresenter>(FindObjectsInactive.Include);
            if (cameraFeedback != null)
            {
                if (evt.AttackType == BossAttackType.GroundSlam || evt.AttackType == BossAttackType.LeapSlam)
                {
                    cameraFeedback.TriggerHeavyImpactShake();
                }
                else
                {
                    cameraFeedback.TriggerShake(0.22f, 0.30f);
                }
            }

            ProceduralAudioPresenter audioPresenter = _audioPresenter != null
                ? _audioPresenter
                : UnityEngine.Object.FindAnyObjectByType<ProceduralAudioPresenter>(FindObjectsInactive.Include);
            if (audioPresenter != null)
            {
                audioPresenter.PlayCue(CombatSoundCue.BossGroundSlam);
            }

            IHealthService healthService = _healthService ?? GameBootstrap.Instance?.HealthService;
            if (healthService == null || !evt.TargetId.IsValid || evt.Damage <= 0)
            {
                return;
            }

            DamageRequest request = new DamageRequest(
                HitResolver.GenerateHitId("boss"),
                _id,
                evt.TargetId,
                evt.Damage,
                staggerAmount: 15f,
                cause: DamageCause.Melee,
                canInterrupt: true);

            healthService.ApplyDamage(request);
        }
    }
}
