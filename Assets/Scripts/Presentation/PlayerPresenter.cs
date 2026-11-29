using System;
using System.Collections.Generic;
using UnityEngine;
using GameZombie.Domain.AI;
using GameZombie.Domain.Combat;
using GameZombie.Domain.Environment;
using GameZombie.Domain.Health;
using GameZombie.Domain.Input;
using GameZombie.Domain.Inventory;
using GameZombie.Domain.Player;
using DomainEntityId = GameZombie.Domain.Health.EntityId;
using EntityId = GameZombie.Domain.Health.EntityId;

namespace GameZombie.Presentation
{
    /// <summary>
    /// Connects domain <see cref="PlayerMotor"/> to Unity GameObject and Rigidbody2D.
    /// Follows using-unity 2D physics guidelines and ADR-0004/ADR-0010.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class PlayerPresenter : MonoBehaviour
    {
        [Header("Identity & Combat Visuals")]
        [SerializeField] private string _entityId = "entity.player";
        [SerializeField] private Transform _muzzleAnchor;
        [SerializeField] private CombatPresenter _combatPresenter;

        [Header("Configuration")]
        [SerializeField] private int _maxHealth = 100;
        [SerializeField] private float _baseMoveSpeed = 3.2f;
        [SerializeField] private float _aimMoveSpeedMultiplier = 0.72f;
        [SerializeField] private float _dodgeSpeed = 8.2f;
        [SerializeField] private float _dodgeDuration = 0.34f;
        [SerializeField] private float _dodgeCooldown = 0.60f;

        [Header("Visual Feedback")]
        [SerializeField] private SpriteRenderer _spriteRenderer;
        [SerializeField] private Animator _animator;

        private static readonly float[] AutoSpreadFactors = { 0f, 0.25f, -0.25f, 0.5f, -0.5f };

        private Rigidbody2D _rigidbody2D;
        private PlayerMotor _motor;
        private InputGateway _inputGateway;
        private UnityInputAdapter _inputAdapter;
        private DomainEntityId _id;
        private WeaponDefinition[] _loadout;
        private WeaponDefinition _equippedWeapon;
        private int _activeQuickSlot = 1;
        private int _shotCounter;
        private float _invulnerableTimer = 0f;
        private int _maxCraftsPerStage = TacticalCampaignCatalog.BaseCraftsPerStage;
        private int _craftsRemainingInStage = TacticalCampaignCatalog.BaseCraftsPerStage;
        private readonly PlayerTacticalModifiers _tacticalModifiers = new PlayerTacticalModifiers();

        public PlayerMotor Motor => _motor;
        public DomainEntityId EntityId => _id.IsValid ? _id : (_id = new DomainEntityId(_entityId));
        public int ActiveQuickSlot => _activeQuickSlot;
        public WeaponDefinition EquippedWeapon => EnsureEquippedWeapon();
        public IReadOnlyList<WeaponDefinition> LoadoutWeapons => EnsureLoadout();
        public int MaxCraftsPerStage => _maxCraftsPerStage;
        public int CraftsRemainingInStage => _craftsRemainingInStage;
        public PlayerTacticalModifiers TacticalModifiers => _tacticalModifiers;
        public float CurrentStamina => _motor != null ? _motor.CurrentStamina : 100f;
        public float MaxStamina => _motor != null ? _motor.MaxStamina : 100f;

        public event Action<int, WeaponDefinition> OnWeaponSwitched;

        private void Awake()
        {
            _id = new DomainEntityId(_entityId);
            EnsureEquippedWeapon();

            _rigidbody2D = GetComponent<Rigidbody2D>();
            _rigidbody2D.gravityScale = 0f;
            _rigidbody2D.freezeRotation = true;

            if (_spriteRenderer == null)
            {
                _spriteRenderer = GetComponentInChildren<SpriteRenderer>();
            }

            if (_animator == null)
            {
                _animator = GetComponentInChildren<Animator>();
            }

            _inputAdapter = FindAnyObjectByType<UnityInputAdapter>();
            if (_inputAdapter != null)
            {
                _inputAdapter.SetAimOrigin(transform);
                _inputGateway = new InputGateway(_inputAdapter);
            }

            PlayerMotorConfig config = new PlayerMotorConfig
            {
                BaseMoveSpeed = _baseMoveSpeed,
                AimMoveSpeedMultiplier = _aimMoveSpeedMultiplier,
                DodgeSpeed = _dodgeSpeed,
                DodgeDuration = _dodgeDuration,
                DodgeCooldown = _dodgeCooldown
            };

            IPlayerClock clock = GetComponent<IPlayerClock>() ?? gameObject.AddComponent<UnityPlayerClock>();
            _motor = new PlayerMotor(config, clock, new Vector2D(transform.position.x, transform.position.y));

            _motor.OnStateChanged += HandleStateChanged;
            _motor.OnDodgeStarted += HandleDodgeStarted;

            HandleStateChanged(_motor.CurrentState);
        }

        private void Start()
        {
            if (!_id.IsValid)
            {
                _id = new DomainEntityId(_entityId);
            }

            if (_combatPresenter == null)
            {
                _combatPresenter = FindAnyObjectByType<CombatPresenter>();
            }

            if (_combatPresenter != null)
            {
                _combatPresenter.RegisterActor(
                    _id,
                    transform,
                    _spriteRenderer,
                    _muzzleAnchor,
                    () => _motor != null
                        ? new Vector2(_motor.FacingDirection.X, _motor.FacingDirection.Y)
                        : Vector2.right);
            }

            InitializeCombatLoadout(GameBootstrap.Instance);
        }

        public void InitializeCombatLoadout(GameBootstrap bootstrap = null)
        {
            if (!_id.IsValid)
            {
                _id = new DomainEntityId(_entityId);
            }

            WeaponDefinition[] loadout = EnsureLoadout();
            WeaponDefinition equipped = EnsureEquippedWeapon();

            if (bootstrap == null)
            {
                bootstrap = GameBootstrap.Instance;
            }

            if (bootstrap == null)
            {
                return;
            }

            bootstrap.HealthService?.Register(_id, Mathf.Max(1, _maxHealth));
            if (bootstrap.HealthService != null)
            {
                bootstrap.HealthService.DamageApplied -= HandleDamageApplied;
                bootstrap.HealthService.DamageApplied += HandleDamageApplied;
                bootstrap.HealthService.EntityDied -= HandleAnyEntityDied;
                bootstrap.HealthService.EntityDied += HandleAnyEntityDied;
            }

            _maxCraftsPerStage = TacticalCampaignCatalog.BaseCraftsPerStage + _tacticalModifiers.ExtraCraftsPerStage;
            _craftsRemainingInStage = _maxCraftsPerStage;

            if (bootstrap.InventoryService != null)
            {
                ItemId handgunAmmoId = new ItemId("ammo.handgun");
                if (bootstrap.InventoryService.GetTotalAmount(handgunAmmoId) == 0)
                {
                    bootstrap.InventoryService.TryAdd(handgunAmmoId, 60);
                }

                ItemId shotgunAmmoId = new ItemId("ammo.shotgun");
                if (bootstrap.InventoryService.GetTotalAmount(shotgunAmmoId) == 0)
                {
                    bootstrap.InventoryService.TryAdd(shotgunAmmoId, 24);
                }

                ItemId smgAmmoId = new ItemId("ammo.smg");
                if (bootstrap.InventoryService.GetTotalAmount(smgAmmoId) == 0)
                {
                    bootstrap.InventoryService.TryAdd(smgAmmoId, 120);
                }

                ItemId scrapMetalId = new ItemId("mat.scrap_metal");
                if (bootstrap.InventoryService.GetTotalAmount(scrapMetalId) == 0)
                {
                    bootstrap.InventoryService.TryAdd(scrapMetalId, 16);
                }

                ItemId smallMedkitId = new ItemId("medkit.small");
                if (bootstrap.InventoryService.GetTotalAmount(smallMedkitId) == 0)
                {
                    bootstrap.InventoryService.TryAdd(smallMedkitId, 1);
                }
            }

            if (bootstrap.CombatService != null)
            {
                bootstrap.CombatService.InitializeWeapon(_id, loadout[0], 12, 60);
                bootstrap.CombatService.InitializeWeapon(_id, loadout[1], 6, 24);
                bootstrap.CombatService.InitializeWeapon(_id, loadout[2], 30, 120);
            }

            bootstrap.InventoryService?.SetActiveWeapon(equipped.Id);
        }

        public void ResetStageCraftQuota(TacticalStageDefinition stageDef = null)
        {
            _maxCraftsPerStage = Mathf.Max(1, TacticalCampaignCatalog.BaseCraftsPerStage + _tacticalModifiers.ExtraCraftsPerStage);
            _craftsRemainingInStage = _maxCraftsPerStage;

            if (_motor != null)
            {
                float stageRegenMult = stageDef != null ? stageDef.StaminaRegenMultiplier : 1.0f;
                float stageCostMult = stageDef != null ? stageDef.StaminaCostMultiplier : 1.0f;
                _motor.MoveSpeedMultiplier = _tacticalModifiers.MoveSpeedMultiplier;
                _motor.StaminaRegenMultiplier = _tacticalModifiers.StaminaRegenMultiplier * stageRegenMult;
                _motor.DodgeStaminaCostMultiplier = _tacticalModifiers.DodgeStaminaCostMultiplier * stageCostMult;
                _motor.RestoreStamina(_motor.MaxStamina);
            }
        }

        public void ApplyTacticalCard(TacticalBuffCard card, TacticalStageDefinition stageDef = null)
        {
            if (card == null) return;
            card.ApplyTo(_tacticalModifiers);

            // Rebuild weapon loadout with updated damage multiplier
            _loadout = null;
            _equippedWeapon = null;
            WeaponDefinition[] loadout = EnsureLoadout();
            EnsureEquippedWeapon();

            ResetStageCraftQuota(stageDef);

            GameBootstrap bootstrap = GameBootstrap.Instance;
            if (bootstrap?.HealthService != null && _id.IsValid)
            {
                HealthSnapshot snap = bootstrap.HealthService.Read(_id);
                int newMax = Mathf.Max(40, _maxHealth + _tacticalModifiers.MaxHealthBonus);
                int targetHp = Mathf.Clamp(snap.CurrentHealth + Mathf.Max(0, newMax - snap.MaxHealth), 1, newMax);
                bootstrap.HealthService.Unregister(_id);
                bootstrap.HealthService.Register(_id, newMax);
                if (targetHp < newMax)
                {
                    bootstrap.HealthService.ApplyDamage(new DamageRequest(
                        HitResolver.GenerateHitId("buff_adjust"),
                        _id,
                        _id,
                        newMax - targetHp,
                        0f,
                        DamageCause.Scripted,
                        false));
                }
            }
        }

        private void HandleAnyEntityDied(EntityDiedEvent evt)
        {
            if (!evt.Entity.IsValid || evt.Entity == _id)
            {
                return;
            }

            if (_tacticalModifiers.StaminaOnKill > 0f)
            {
                _motor?.RestoreStamina(_tacticalModifiers.StaminaOnKill);
            }

            GameBootstrap bootstrap = GameBootstrap.Instance;
            if (_tacticalModifiers.HealOnKill > 0 && bootstrap?.HealthService != null)
            {
                bootstrap.HealthService.TryHeal(new HealRequest(
                    _id,
                    _id,
                    _tacticalModifiers.HealOnKill));
            }

            // In active gameplay, defeating enemies yields scavenged scrap metal for limited tactical crafting
            if (Application.isPlaying && bootstrap?.InventoryService != null)
            {
                bootstrap.InventoryService.TryAdd(new ItemId("mat.scrap_metal"), 2);
            }
        }

        private void OnDestroy()
        {
            if (_combatPresenter != null)
            {
                _combatPresenter.UnregisterActor(_id);
            }

            if (_motor != null)
            {
                _motor.OnStateChanged -= HandleStateChanged;
                _motor.OnDodgeStarted -= HandleDodgeStarted;
            }

            if (GameBootstrap.Instance?.HealthService != null)
            {
                GameBootstrap.Instance.HealthService.DamageApplied -= HandleDamageApplied;
                GameBootstrap.Instance.HealthService.EntityDied -= HandleAnyEntityDied;
            }
        }

        private void HandleDamageApplied(DamageAppliedEvent evt)
        {
            if (evt.Request.Target == _id)
            {
                _invulnerableTimer = 0.85f;
                GameBootstrap.Instance?.HealthService?.TryBeginImmunity(
                    _id,
                    new ImmunityRequest(0.85f, ImmunityReason.HurtRecovery));
            }
        }

        private void Update()
        {
            if (_invulnerableTimer > 0f)
            {
                _invulnerableTimer -= Time.deltaTime;
                if (_spriteRenderer != null)
                {
                    _spriteRenderer.enabled = (Mathf.FloorToInt(_invulnerableTimer * 14f) % 2 == 0);
                }
            }
            else if (_spriteRenderer != null && !_spriteRenderer.enabled)
            {
                _spriteRenderer.enabled = true;
            }
            if (_inputGateway != null && _motor != null)
            {
                GameplayInputFrame frame = _inputGateway.ReadFrame();

                if (GameBootstrap.Instance?.ExtractionSessionService != null &&
                    GameBootstrap.Instance.ExtractionSessionService.SessionOutcome != GameSessionOutcome.InProgress)
                {
                    if (frame.ReloadPressed)
                    {
                        TryRestartSessionIfEnded();
                    }

                    return;
                }

                _motor.Tick(frame);

                // Update visual facing
                if (_spriteRenderer != null && Math.Abs(_motor.FacingDirection.X) > 0.05f)
                {
                    _spriteRenderer.flipX = _motor.FacingDirection.X < 0f;
                }

                // Synchronize continuous locomotion and facing parameters with Animator
                if (_animator != null)
                {
                    _animator.SetBool("IsMoving", _motor.Velocity.SqrMagnitude > 0.01f);
                    _animator.SetFloat("FacingX", Mathf.Abs(_motor.FacingDirection.X));
                    _animator.SetFloat("FacingY", _motor.FacingDirection.Y);
                }

                // Switch weapon quick slot (1..3)
                if (frame.QuickSlotSelect >= 1 && frame.QuickSlotSelect <= 3 && _motor.CurrentState != PlayerActionState.Dead)
                {
                    SwitchWeaponSlot(frame.QuickSlotSelect);
                }

                WeaponDefinition equippedWeapon = EnsureEquippedWeapon();
                bool wantsToFire = equippedWeapon.FireMode == FireMode.Auto
                    ? (frame.FirePressed || frame.FireHeld)
                    : frame.FirePressed;

                // Fire weapon when trigger active for current FireMode
                if (wantsToFire && _motor.CurrentState != PlayerActionState.Dodging && _motor.CurrentState != PlayerActionState.Dead)
                {
                    TryFireWeapon();
                }

                // Reload weapon when reload pressed
                if (frame.ReloadPressed && _motor.CurrentState != PlayerActionState.Dodging && _motor.CurrentState != PlayerActionState.Dead)
                {
                    GameBootstrap.Instance?.CombatService?.TryReload(new ReloadCommand(_id, equippedWeapon));
                }

                if (_motor.CurrentState != PlayerActionState.Dodging && _motor.CurrentState != PlayerActionState.Dead)
                {
                    if (frame.MeleePushPressed)
                    {
                        TryPerformMeleePush();
                    }

                    if (frame.HealPressed)
                    {
                        TryUseMedkit();
                    }

                    if (frame.CraftPressed)
                    {
                        TryQuickCraftAmmoForEquippedWeapon();
                    }

                    if (frame.InteractPressed)
                    {
                        GateInteractionResult gateRes = TryInteractWithNearbyExtractionGate();
                        if (!gateRes.Success && gateRes.RejectionReason == GateInteractionRejection.InvalidInventory)
                        {
                            TryInteractWithNearbyWorkbench();
                        }
                    }
                }
            }
        }

        public GateInteractionResult TryInteractWithNearbyExtractionGate()
        {
            ExtractionGatePresenter[] gates = FindObjectsByType<ExtractionGatePresenter>();
            ExtractionGatePresenter nearest = null;
            float bestDist = float.MaxValue;

            for (int i = 0; i < gates.Length; i++)
            {
                ExtractionGatePresenter gate = gates[i];
                if (gate != null && gate.isActiveAndEnabled && gate.IsPlayerInRange(this))
                {
                    float d = Vector2.Distance(transform.position, gate.transform.position);
                    if (d < bestDist)
                    {
                        bestDist = d;
                        nearest = gate;
                    }
                }
            }

            if (nearest == null)
            {
                return GateInteractionResult.Rejected(
                    GateInteractionRejection.InvalidInventory,
                    ExtractionGateState.Locked,
                    GameSessionOutcome.InProgress,
                    string.Empty);
            }

            return nearest.TryInteractOrExtract(this);
        }

        public bool TryRestartSessionIfEnded()
        {
            GameBootstrap bootstrap = GameBootstrap.Instance;
            if (bootstrap?.ExtractionSessionService == null)
            {
                return false;
            }

            if (!bootstrap.ExtractionSessionService.TryRequestRestart())
            {
                return false;
            }

            if (!_id.IsValid)
            {
                _id = new DomainEntityId(_entityId);
            }

            if (bootstrap.HealthService != null)
            {
                bootstrap.HealthService.Unregister(_id);
                bootstrap.HealthService.Register(_id, Mathf.Max(1, _maxHealth));
            }

            ExtractionGatePresenter[] gates = FindObjectsByType<ExtractionGatePresenter>();
            for (int i = 0; i < gates.Length; i++)
            {
                gates[i]?.SyncVisualState();
            }

            return true;
        }

        public WeaponDefinition GetWeaponForSlot(int quickSlotIndex)
        {
            WeaponDefinition[] loadout = EnsureLoadout();
            if (quickSlotIndex < 1 || quickSlotIndex > loadout.Length)
            {
                return null;
            }

            return loadout[quickSlotIndex - 1];
        }

        public bool SwitchWeaponSlot(int quickSlotIndex)
        {
            WeaponDefinition[] loadout = EnsureLoadout();
            if (quickSlotIndex < 1 || quickSlotIndex > loadout.Length)
            {
                return false;
            }

            if (quickSlotIndex == _activeQuickSlot && _equippedWeapon != null)
            {
                return false;
            }

            if (!_id.IsValid)
            {
                _id = new DomainEntityId(_entityId);
            }

            if (GameBootstrap.Instance?.CombatService != null && _equippedWeapon != null)
            {
                GameBootstrap.Instance.CombatService.CancelReload(_id, _equippedWeapon.Id);
            }

            _activeQuickSlot = quickSlotIndex;
            _equippedWeapon = loadout[quickSlotIndex - 1];
            _shotCounter = 0;

            GameBootstrap.Instance?.InventoryService?.SetActiveWeapon(_equippedWeapon.Id);
            OnWeaponSwitched?.Invoke(_activeQuickSlot, _equippedWeapon);
            return true;
        }

        public CraftResult TryCraftItem(string recipeId)
        {
            GameBootstrap bootstrap = GameBootstrap.Instance;
            if (bootstrap?.CraftingAndUpgradeService == null || bootstrap.InventoryService == null)
            {
                return CraftResult.Rejected(CraftRejectionReason.InvalidInventory, recipeId, 0);
            }

            return bootstrap.CraftingAndUpgradeService.TryCraft(recipeId, bootstrap.InventoryService);
        }

        public CraftResult TryQuickCraftAmmoForEquippedWeapon()
        {
            WeaponDefinition weapon = EnsureEquippedWeapon();
            string recipeId = CraftingAndUpgradeService.RecipeHandgunAmmo;
            if (weapon != null)
            {
                if (weapon.AmmoType == AmmoType.ShotgunShell)
                {
                    recipeId = CraftingAndUpgradeService.RecipeShotgunAmmo;
                }
                else if (weapon.AmmoType == AmmoType.SmgRound)
                {
                    recipeId = CraftingAndUpgradeService.RecipeSmgAmmo;
                }
            }

            if (_craftsRemainingInStage <= 0)
            {
                int remainingScrap = GameBootstrap.Instance?.InventoryService != null
                    ? GameBootstrap.Instance.InventoryService.GetTotalAmount(CraftingAndUpgradeService.ScrapMetalId)
                    : 0;
                return CraftResult.Rejected(CraftRejectionReason.InsufficientScrap, recipeId, remainingScrap);
            }

            CraftResult result = TryCraftItem(recipeId);
            if (result.Success)
            {
                _craftsRemainingInStage = Mathf.Max(0, _craftsRemainingInStage - 1);
            }

            return result;
        }

        public bool TryPerformMeleePush()
        {
            if (_motor == null || !_motor.TryStartMeleePush())
            {
                return false;
            }

            Vector2 playerPos = transform.position;
            Vector2 pushDir = new Vector2(_motor.FacingDirection.X, _motor.FacingDirection.Y).normalized;
            if (pushDir.sqrMagnitude < 0.001f)
            {
                pushDir = Vector2.right;
            }

            // Camera shake & Audio feedback
            CameraFeedbackPresenter cameraFeedback = FindAnyObjectByType<CameraFeedbackPresenter>();
            cameraFeedback?.TriggerHeavyImpactShake();

            ProceduralAudioPresenter audioPresenter = FindAnyObjectByType<ProceduralAudioPresenter>();
            audioPresenter?.PlayCue(CombatSoundCue.MeleePush);

            // Cone check: radius 2.6f, half angle ~75 deg (dot > 0.25)
            float pushRadius = 2.6f;
            float minDot = 0.25f;
            int pushDamage = 12;

            Collider2D[] colliders = Physics2D.OverlapCircleAll(playerPos, pushRadius);
            HashSet<DomainEntityId> pushedEntities = new HashSet<DomainEntityId>();
            IHealthService healthService = GameBootstrap.Instance?.HealthService;

            for (int i = 0; i < colliders.Length; i++)
            {
                Collider2D col = colliders[i];
                if (col == null || col.gameObject == gameObject) continue;

                Vector2 toTarget = (Vector2)col.transform.position - playerPos;
                float dist = toTarget.magnitude;
                if (dist > pushRadius) continue;

                Vector2 dirToTarget = dist > 0.001f ? toTarget / dist : pushDir;
                float dot = Vector2.Dot(pushDir, dirToTarget);
                if (dot < minDot && dist > 0.8f) continue; // Allow very close enemies even slightly to the side

                // Check ZombiePresenter
                ZombiePresenter zombie = col.GetComponentInParent<ZombiePresenter>();
                if (zombie != null && zombie.EntityId.IsValid && !pushedEntities.Contains(zombie.EntityId))
                {
                    pushedEntities.Add(zombie.EntityId);
                    Rigidbody2D enemyRb = zombie.GetComponent<Rigidbody2D>();
                    if (enemyRb != null)
                    {
                        enemyRb.linearVelocity = dirToTarget * 6.5f;
                    }
                    if (healthService != null)
                    {
                        healthService.ApplyDamage(new DamageRequest(
                            HitResolver.GenerateHitId("push"),
                            _id,
                            zombie.EntityId,
                            pushDamage,
                            0f,
                            DamageCause.Melee,
                            false));
                    }
                    continue;
                }

                // Check CleanupSoldierPresenter
                CleanupSoldierPresenter soldier = col.GetComponentInParent<CleanupSoldierPresenter>();
                if (soldier != null && soldier.EntityId.IsValid && !pushedEntities.Contains(soldier.EntityId))
                {
                    pushedEntities.Add(soldier.EntityId);
                    Rigidbody2D enemyRb = soldier.GetComponent<Rigidbody2D>();
                    if (enemyRb != null)
                    {
                        enemyRb.linearVelocity = dirToTarget * 6.0f;
                    }
                    if (healthService != null)
                    {
                        healthService.ApplyDamage(new DamageRequest(
                            HitResolver.GenerateHitId("push"),
                            _id,
                            soldier.EntityId,
                            pushDamage,
                            0f,
                            DamageCause.Melee,
                            false));
                    }
                    continue;
                }

                // Check BossPresenter
                BossPresenter boss = col.GetComponentInParent<BossPresenter>();
                if (boss != null && boss.EntityId.IsValid && !pushedEntities.Contains(boss.EntityId))
                {
                    pushedEntities.Add(boss.EntityId);
                    Rigidbody2D enemyRb = boss.GetComponent<Rigidbody2D>();
                    if (enemyRb != null)
                    {
                        enemyRb.linearVelocity = dirToTarget * 2.5f;
                    }
                    if (healthService != null)
                    {
                        healthService.ApplyDamage(new DamageRequest(
                            HitResolver.GenerateHitId("push"),
                            _id,
                            boss.EntityId,
                            pushDamage,
                            0f,
                            DamageCause.Melee,
                            false));
                    }
                    continue;
                }
            }

            return true;
        }

        public MedkitUseResult TryUseMedkit()
        {
            if (!_id.IsValid)
            {
                _id = new DomainEntityId(_entityId);
            }

            GameBootstrap bootstrap = GameBootstrap.Instance;
            if (bootstrap?.CraftingAndUpgradeService == null || bootstrap.InventoryService == null || bootstrap.HealthService == null)
            {
                return MedkitUseResult.Rejected(MedkitRejectionReason.InvalidServices, 0, 0);
            }

            return bootstrap.CraftingAndUpgradeService.TryUseMedkit(_id, bootstrap.InventoryService, bootstrap.HealthService);
        }

        public WeaponUpgradeResult TryInstallAttachmentOnEquippedWeapon(WeaponAttachmentType attachment)
        {
            if (!_id.IsValid)
            {
                _id = new DomainEntityId(_entityId);
            }

            GameBootstrap bootstrap = GameBootstrap.Instance;
            if (bootstrap?.CraftingAndUpgradeService == null || bootstrap.InventoryService == null)
            {
                return WeaponUpgradeResult.Rejected(UpgradeRejectionReason.InvalidInventory, attachment);
            }

            WeaponDefinition current = EnsureEquippedWeapon();
            WeaponUpgradeResult result = bootstrap.CraftingAndUpgradeService.TryInstallAttachment(
                _id,
                current,
                attachment,
                bootstrap.InventoryService,
                bootstrap.CombatService);

            if (result.Success && result.UpgradedWeapon != null)
            {
                WeaponDefinition[] loadout = EnsureLoadout();
                int slotIndex = Mathf.Clamp(_activeQuickSlot - 1, 0, loadout.Length - 1);
                loadout[slotIndex] = result.UpgradedWeapon;
                _equippedWeapon = result.UpgradedWeapon;
            }

            return result;
        }

        public WeaponUpgradeResult TryInteractWithNearbyWorkbench()
        {
            OutpostWorkbenchPresenter[] workbenches = FindObjectsByType<OutpostWorkbenchPresenter>();
            OutpostWorkbenchPresenter nearest = null;
            float bestDist = float.MaxValue;

            for (int i = 0; i < workbenches.Length; i++)
            {
                OutpostWorkbenchPresenter wb = workbenches[i];
                if (wb != null && wb.isActiveAndEnabled && wb.IsPlayerInRange(this))
                {
                    float d = Vector2.Distance(transform.position, wb.transform.position);
                    if (d < bestDist)
                    {
                        bestDist = d;
                        nearest = wb;
                    }
                }
            }

            if (nearest == null)
            {
                return WeaponUpgradeResult.Rejected(UpgradeRejectionReason.InvalidInventory, WeaponAttachmentType.Suppressor);
            }

            GameBootstrap bootstrap = GameBootstrap.Instance;
            WeaponDefinition equipped = EnsureEquippedWeapon();
            if (bootstrap?.CraftingAndUpgradeService == null || equipped == null)
            {
                return WeaponUpgradeResult.Rejected(UpgradeRejectionReason.InvalidInventory, WeaponAttachmentType.Suppressor);
            }

            WeaponAttachmentType[] order =
            {
                WeaponAttachmentType.Suppressor,
                WeaponAttachmentType.Magazine,
                WeaponAttachmentType.RedDot,
                WeaponAttachmentType.Scope
            };

            for (int i = 0; i < order.Length; i++)
            {
                if (!bootstrap.CraftingAndUpgradeService.HasAttachment(equipped.Id, order[i]))
                {
                    return nearest.InteractInstallAttachment(this, order[i]);
                }
            }

            return WeaponUpgradeResult.Rejected(UpgradeRejectionReason.MaxTierReached, WeaponAttachmentType.Scope);
        }

        public int GetEquippedWeaponTier()
        {
            GameBootstrap bootstrap = GameBootstrap.Instance;
            WeaponDefinition equipped = EnsureEquippedWeapon();
            if (bootstrap?.CraftingAndUpgradeService == null || equipped == null)
            {
                return 1;
            }

            return bootstrap.CraftingAndUpgradeService.GetWeaponTier(equipped.Id);
        }

        public IReadOnlyCollection<WeaponAttachmentType> GetEquippedWeaponAttachments()
        {
            GameBootstrap bootstrap = GameBootstrap.Instance;
            if (bootstrap?.CraftingAndUpgradeService == null)
            {
                return Array.Empty<WeaponAttachmentType>();
            }

            return bootstrap.CraftingAndUpgradeService.GetInstalledAttachments(EnsureEquippedWeapon().Id);
        }

        private WeaponDefinition[] EnsureLoadout()
        {
            if (_loadout == null || _loadout.Length != 3)
            {
                float dmgMult = Mathf.Max(0.5f, _tacticalModifiers.DamageMultiplier);
                _loadout = new[]
                {
                    new WeaponDefinition(
                        id: new WeaponId("weapon.pistol.service"),
                        itemId: new ItemId("weapon.pistol.service"),
                        displayName: "Service Pistol",
                        fireRate: 6f,
                        magazineSize: 12,
                        damage: Mathf.Max(1, Mathf.RoundToInt(25 * dmgMult)),
                        staggerAmount: 1f,
                        range: 18f,
                        spread: 1.5f,
                        reloadDuration: 1.2f,
                        ammoType: AmmoType.Handgun,
                        fireMode: FireMode.Semi,
                        reloadType: ReloadType.Magazine,
                        pelletsPerShot: 1
                    ),
                    new WeaponDefinition(
                        id: new WeaponId("weapon.shotgun.tactical"),
                        itemId: new ItemId("weapon.shotgun.tactical"),
                        displayName: "Tactical Shotgun",
                        fireRate: 1.25f,
                        magazineSize: 6,
                        damage: Mathf.Max(1, Mathf.RoundToInt(18 * dmgMult)),
                        staggerAmount: 2.5f,
                        range: 10f,
                        spread: 14f,
                        reloadDuration: 0.55f,
                        ammoType: AmmoType.ShotgunShell,
                        fireMode: FireMode.PelletSpread,
                        reloadType: ReloadType.PerShell,
                        pelletsPerShot: 5
                    ),
                    new WeaponDefinition(
                        id: new WeaponId("weapon.smg.compact"),
                        itemId: new ItemId("weapon.smg.compact"),
                        displayName: "Compact SMG",
                        fireRate: 11f,
                        magazineSize: 30,
                        damage: Mathf.Max(1, Mathf.RoundToInt(14 * dmgMult)),
                        staggerAmount: 0.45f,
                        range: 15f,
                        spread: 4.5f,
                        reloadDuration: 1.5f,
                        ammoType: AmmoType.SmgRound,
                        fireMode: FireMode.Auto,
                        reloadType: ReloadType.Magazine,
                        pelletsPerShot: 1
                    )
                };
            }

            return _loadout;
        }

        private WeaponDefinition EnsureEquippedWeapon()
        {
            WeaponDefinition[] loadout = EnsureLoadout();
            if (_activeQuickSlot < 1 || _activeQuickSlot > loadout.Length)
            {
                _activeQuickSlot = 1;
            }

            if (_equippedWeapon == null)
            {
                _equippedWeapon = loadout[_activeQuickSlot - 1];
            }

            return _equippedWeapon;
        }

        public FireResult TryFireWeapon()
        {
            if (!_id.IsValid)
            {
                _id = new DomainEntityId(_entityId);
            }

            WeaponDefinition weapon = EnsureEquippedWeapon();
            GameBootstrap bootstrap = GameBootstrap.Instance;
            if (bootstrap == null || bootstrap.CombatService == null)
            {
                return FireResult.Rejected(FireRejectionReason.InvalidWeapon);
            }

            Physics2D.SyncTransforms();

            Vector2 baseDir = _motor != null
                ? new Vector2(_motor.FacingDirection.X, _motor.FacingDirection.Y).normalized
                : (Vector2)transform.right;
            if (baseDir.sqrMagnitude < 0.01f)
            {
                baseDir = Vector2.right;
            }

            Vector2 origin = (Vector2)transform.position + Vector2.up * 0.4f;
            List<HitCandidate> targets = new List<HitCandidate>();

            if (weapon.FireMode == FireMode.PelletSpread && weapon.PelletsPerShot > 1)
            {
                int pellets = weapon.PelletsPerShot;
                float halfSpread = weapon.Spread * 0.5f;
                for (int i = 0; i < pellets; i++)
                {
                    float t = (float)i / (pellets - 1);
                    float angleOffset = Mathf.Lerp(-halfSpread, halfSpread, t);
                    Vector2 rayDir = RotateDirection(baseDir, angleOffset);
                    CollectRayHitCandidate(origin, rayDir, weapon.Range, targets);
                }
            }
            else
            {
                float angleOffset = 0f;
                if (weapon.FireMode == FireMode.Auto)
                {
                    int patternIndex = _shotCounter % AutoSpreadFactors.Length;
                    _shotCounter++;
                    angleOffset = AutoSpreadFactors[patternIndex] * (weapon.Spread * 0.5f);
                }
                else
                {
                    _shotCounter++;
                }

                Vector2 rayDir = Mathf.Abs(angleOffset) > 0.0001f
                    ? RotateDirection(baseDir, angleOffset)
                    : baseDir;
                CollectRayHitCandidate(origin, rayDir, weapon.Range, targets);
            }

            FireResult result = bootstrap.CombatService.TryFire(new FireCommand(_id, weapon, targets));
            if (result.Success)
            {
                float baseStaminaCost = weapon.FireMode == FireMode.PelletSpread
                    ? 11.0f
                    : (weapon.FireMode == FireMode.Auto ? 2.2f : 3.5f);
                _motor?.TryConsumeActionStamina(baseStaminaCost * Mathf.Max(0.5f, _tacticalModifiers.FireStaminaCostMultiplier));

                if (_animator != null)
                {
                    _animator.SetInteger("ActionState", (int)PlayerActionState.Shooting);
                }
            }

            return result;
        }

        private void CollectRayHitCandidate(Vector2 origin, Vector2 rayDir, float range, List<HitCandidate> targets)
        {
            RaycastHit2D[] hits = Physics2D.RaycastAll(origin, rayDir, range);
            RaycastHit2D validHit = default;
            bool foundValidHit = false;

            for (int i = 0; i < hits.Length; i++)
            {
                RaycastHit2D candidate = hits[i];
                if (candidate.collider == null ||
                    candidate.collider.isTrigger ||
                    candidate.collider.gameObject == gameObject ||
                    candidate.collider.transform.IsChildOf(transform) ||
                    candidate.collider.GetComponentInParent<PlayerPresenter>() != null)
                {
                    continue;
                }

                if (!foundValidHit || candidate.distance < validHit.distance)
                {
                    validHit = candidate;
                    foundValidHit = true;
                }
            }

            if (!foundValidHit || validHit.collider == null)
            {
                return;
            }

            ZombiePresenter zombie = validHit.collider.GetComponentInParent<ZombiePresenter>();
            if (zombie != null && zombie.EntityId.IsValid)
            {
                targets.Add(new HitCandidate(
                    hitId: HitResolver.GenerateHitId(),
                    source: _id,
                    target: zombie.EntityId,
                    hitZone: HitZone.Body,
                    distance: validHit.distance
                ));
                return;
            }

            BossPresenter boss = validHit.collider.GetComponentInParent<BossPresenter>();
            if (boss != null && boss.EntityId.IsValid)
            {
                bool hitWeakPoint = boss.IsWeakPointExposed;
                targets.Add(new HitCandidate(
                    hitId: HitResolver.GenerateHitId(),
                    source: _id,
                    target: boss.EntityId,
                    hitZone: hitWeakPoint ? HitZone.WeakPoint : HitZone.Body,
                    distance: validHit.distance,
                    isBlocked: false,
                    isWeakPoint: hitWeakPoint
                ));
                return;
            }

            CleanupSoldierPresenter soldier = validHit.collider.GetComponentInParent<CleanupSoldierPresenter>();
            if (soldier != null && soldier.EntityId.IsValid)
            {
                targets.Add(new HitCandidate(
                    hitId: HitResolver.GenerateHitId(),
                    source: _id,
                    target: soldier.EntityId,
                    hitZone: HitZone.Body,
                    distance: validHit.distance
                ));
                return;
            }

            DestructibleProp destructible = validHit.collider.GetComponentInParent<DestructibleProp>();
            if (destructible != null && destructible.EntityId.IsValid)
            {
                targets.Add(new HitCandidate(
                    hitId: HitResolver.GenerateHitId(),
                    source: _id,
                    target: destructible.EntityId,
                    hitZone: HitZone.Body,
                    distance: validHit.distance
                ));
                return;
            }

            EnvironmentPropPresenter prop = validHit.collider.GetComponentInParent<EnvironmentPropPresenter>();
            if (prop != null && prop.EntityId.IsValid)
            {
                targets.Add(new HitCandidate(
                    hitId: HitResolver.GenerateHitId(),
                    source: _id,
                    target: prop.EntityId,
                    hitZone: HitZone.Body,
                    distance: validHit.distance,
                    isBlocked: !prop.IsDestructible
                ));
            }
        }

        private static Vector2 RotateDirection(Vector2 direction, float degrees)
        {
            float radians = degrees * Mathf.Deg2Rad;
            float cos = Mathf.Cos(radians);
            float sin = Mathf.Sin(radians);
            return new Vector2(
                direction.x * cos - direction.y * sin,
                direction.x * sin + direction.y * cos).normalized;
        }

        private void FixedUpdate()
        {
            if (_motor != null && _rigidbody2D != null)
            {
                // Synchronize velocity with Rigidbody2D
                _rigidbody2D.linearVelocity = new Vector2(_motor.Velocity.X, _motor.Velocity.Y);
            }
        }

        private void HandleStateChanged(PlayerActionState state)
        {
            if (_animator != null)
            {
                _animator.SetInteger("ActionState", (int)state);
            }
        }

        private void HandleDodgeStarted()
        {
            GameBootstrap.Instance?.HealthService?.TryBeginImmunity(
                _id,
                new ImmunityRequest(_dodgeDuration, ImmunityReason.Dodge));

            if (_animator != null)
            {
                _animator.SetTrigger("DodgeTrigger");
            }
        }
    }
}
