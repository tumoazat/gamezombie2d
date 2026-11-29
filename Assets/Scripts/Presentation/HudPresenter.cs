using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using GameZombie.Domain.AI;
using GameZombie.Domain.Combat;
using GameZombie.Domain.Environment;
using GameZombie.Domain.Events;
using GameZombie.Domain.Health;
using GameZombie.Domain.Inventory;
using GameZombie.Domain.Player;
using DomainEntityId = GameZombie.Domain.Health.EntityId;

namespace GameZombie.Presentation
{
    /// <summary>
    /// Presentation component rendering HUD health, ammo/reload, dodge state, and reactive crosshair.
    /// Strictly adheres to ADR-0002: observes committed domain state and events without mutating HP or ammo.
    /// </summary>
    public sealed class HudPresenter : MonoBehaviour
    {
        [Header("Player Reference")]
        [SerializeField] private PlayerPresenter _playerPresenter;
        [SerializeField] private string _fallbackPlayerId = "entity.player";

        [Header("HUD Elements")]
        [SerializeField] private Image _healthFillImage;
        [SerializeField] private Text _healthText;
        [SerializeField] private Text _ammoText;
        [SerializeField] private Image _weaponIconImage;
        [SerializeField] private Image _reloadIconImage;
        [SerializeField] private Image _dodgeIconImage;

        [Header("Crosshair")]
        [SerializeField] private Image _crosshairImage;
        [SerializeField] private Sprite _crosshairDefaultSprite;
        [SerializeField] private Sprite _crosshairAimSprite;
        [SerializeField] private Sprite _crosshairHitSprite;

        [Header("QuickSlots & Weapon Icons")]
        [SerializeField] private Image _quickSlot1Image;
        [SerializeField] private Image _quickSlot2Image;
        [SerializeField] private Image _quickSlot3Image;
        [SerializeField] private Sprite _pistolSprite;
        [SerializeField] private Sprite _shotgunSprite;
        [SerializeField] private Sprite _smgSprite;
        [SerializeField] private Color _quickSlotActiveColor = Color.white;
        [SerializeField] private Color _quickSlotInactiveColor = new Color(1f, 1f, 1f, 0.45f);

        [Header("Phase 4 Outpost Resources & Weapon Tier")]
        [SerializeField] private Text _scrapText;
        [SerializeField] private Text _medkitText;
        [SerializeField] private Text _weaponTierText;
        [SerializeField] private Image _scrapIconImage;
        [SerializeField] private Image _medkitIconImage;
        [SerializeField] private Image _staminaFillImage;
        [SerializeField] private Text _staminaText;

        [Header("Phase 3 Giant Boss Health Bar UI")]
        [SerializeField] private BossPresenter _bossPresenter;
        [SerializeField] private GameObject _bossHudPanel;
        [SerializeField] private Image _bossHealthFillImage;
        [SerializeField] private Text _bossNameAndPhaseText;
        [SerializeField] private Text _bossHealthText;
        [SerializeField] private Image _bossPhase2BadgeImage;
        [SerializeField] private Image _bossWeakPointBadgeImage;
        [SerializeField] private Color _bossPhase1FillColor = new Color(0.85f, 0.16f, 0.22f, 0.95f);
        [SerializeField] private Color _bossPhase2FillColor = new Color(1.0f, 0.32f, 0.12f, 1.0f);

        [Header("Stage 3 Extraction Objective & Win/Loss End Screen")]
        [SerializeField] private Text _objectiveStatusText;
        [SerializeField] private GameObject _sessionOutcomeOverlayPanel;
        [SerializeField] private Text _sessionOutcomeTitleText;
        [SerializeField] private Text _sessionOutcomeSubtitleText;
        [SerializeField] private Image _sessionOutcomeBadgeImage;
        [SerializeField] private Sprite _victoryBadgeSprite;
        [SerializeField] private Sprite _defeatBadgeSprite;

        [Header("Visual Tuning")]
        [SerializeField] private Color _reloadHighlightColor = new Color(1f, 0.75f, 0.2f, 1f);
        [SerializeField] private Color _reloadNormalColor = new Color(1f, 1f, 1f, 0.45f);
        [SerializeField] private Color _dodgeActiveColor = new Color(0.4f, 0.9f, 1f, 1f);
        [SerializeField] private Color _dodgeNormalColor = new Color(1f, 1f, 1f, 0.45f);
        [SerializeField] private Color _crosshairHitColor = new Color(1f, 0.35f, 0.15f, 1f);
        [SerializeField] private float _hitMarkerDuration = 0.12f;

        private DomainEntityId _playerId;
        private IEventBus _eventBus;
        private CombatService _combatService;
        private IDisposable _hitResolvedSub;
        private float _hitMarkerTimer;

        public void ConfigureBindings(
            Image healthFill,
            Text healthText,
            Text ammoText,
            Image weaponIcon,
            Image reloadIcon,
            Image dodgeIcon,
            Image crosshairImage,
            Sprite crosshairDefault,
            Sprite crosshairAim,
            Sprite crosshairHit)
        {
            _healthFillImage = healthFill;
            _healthText = healthText;
            _ammoText = ammoText;
            _weaponIconImage = weaponIcon;
            _reloadIconImage = reloadIcon;
            _dodgeIconImage = dodgeIcon;
            _crosshairImage = crosshairImage;
            _crosshairDefaultSprite = crosshairDefault;
            _crosshairAimSprite = crosshairAim;
            _crosshairHitSprite = crosshairHit;

            if (_crosshairImage != null && _crosshairDefaultSprite != null)
            {
                _crosshairImage.sprite = _crosshairDefaultSprite;
                _crosshairImage.color = Color.white;
            }
        }

        public void ConfigureQuickSlots(
            Image quickSlot1,
            Image quickSlot2,
            Image quickSlot3,
            Sprite pistolSprite,
            Sprite shotgunSprite,
            Sprite smgSprite)
        {
            _quickSlot1Image = quickSlot1;
            _quickSlot2Image = quickSlot2;
            _quickSlot3Image = quickSlot3;
            _pistolSprite = pistolSprite;
            _shotgunSprite = shotgunSprite;
            _smgSprite = smgSprite;
        }

        public void ConfigurePhase4Bindings(
            Text scrapText,
            Text medkitText,
            Text weaponTierText,
            Image scrapIconImage = null,
            Image medkitIconImage = null)
        {
            _scrapText = scrapText;
            _medkitText = medkitText;
            _weaponTierText = weaponTierText;
            _scrapIconImage = scrapIconImage;
            _medkitIconImage = medkitIconImage;
        }

        public void ConfigureStaminaBindings(Image staminaFillImage, Text staminaText)
        {
            _staminaFillImage = staminaFillImage;
            _staminaText = staminaText;
        }

        public void SetPlayerPresenter(PlayerPresenter playerPresenter)
        {
            _playerPresenter = playerPresenter;
            if (_playerPresenter != null && _playerPresenter.EntityId.IsValid)
            {
                _playerId = _playerPresenter.EntityId;
            }
        }

        public void SetBossPresenter(BossPresenter bossPresenter)
        {
            _bossPresenter = bossPresenter;
        }

        public void ConfigureBossHudBindings(
            GameObject bossHudPanel,
            Image bossHealthFillImage,
            Text bossNameAndPhaseText,
            Text bossHealthText,
            Image bossPhase2BadgeImage = null,
            Image bossWeakPointBadgeImage = null)
        {
            _bossHudPanel = bossHudPanel;
            _bossHealthFillImage = bossHealthFillImage;
            _bossNameAndPhaseText = bossNameAndPhaseText;
            _bossHealthText = bossHealthText;
            _bossPhase2BadgeImage = bossPhase2BadgeImage;
            _bossWeakPointBadgeImage = bossWeakPointBadgeImage;
        }

        public void ConfigureSessionOutcomeBindings(
            Text objectiveStatusText,
            GameObject outcomeOverlayPanel,
            Text outcomeTitleText,
            Text outcomeSubtitleText,
            Image outcomeBadgeImage = null,
            Sprite victoryBadgeSprite = null,
            Sprite defeatBadgeSprite = null)
        {
            _objectiveStatusText = objectiveStatusText;
            _sessionOutcomeOverlayPanel = outcomeOverlayPanel;
            _sessionOutcomeTitleText = outcomeTitleText;
            _sessionOutcomeSubtitleText = outcomeSubtitleText;
            _sessionOutcomeBadgeImage = outcomeBadgeImage;
            _victoryBadgeSprite = victoryBadgeSprite;
            _defeatBadgeSprite = defeatBadgeSprite;
        }

        public void RefreshNow() => RefreshHud();

        public int ResolveActiveSlotIndex(WeaponDefinition weapon)
        {
            if (weapon == null)
            {
                return 1;
            }

            string idValue = weapon.Id.Value ?? string.Empty;
            if (weapon.AmmoType == AmmoType.ShotgunShell ||
                idValue.IndexOf("shotgun", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return 2;
            }

            if (weapon.AmmoType == AmmoType.SmgRound ||
                idValue.IndexOf("smg", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return 3;
            }

            return 1;
        }

        public Sprite ResolveWeaponSprite(WeaponDefinition weapon)
        {
            int slot = ResolveActiveSlotIndex(weapon);
            switch (slot)
            {
                case 2:
                    return _shotgunSprite;
                case 3:
                    return _smgSprite;
                default:
                    return _pistolSprite;
            }
        }

        private void OnEnable()
        {
            ResolvePlayer();
            TryBindEvents();
        }

        private void Start()
        {
            ResolvePlayer();
            TryBindEvents();
            RefreshHud();
        }

        private void Update()
        {
            if (_playerPresenter == null)
            {
                ResolvePlayer();
            }

            if (_hitResolvedSub == null && _combatService == null)
            {
                TryBindEvents();
            }

            RefreshHud();
            UpdateCrosshair();
        }

        private void OnDisable()
        {
            UnbindEvents();
        }

        private void OnDestroy()
        {
            UnbindEvents();
        }

        private void ResolvePlayer()
        {
            if (_playerPresenter == null)
            {
                _playerPresenter = FindAnyObjectByType<PlayerPresenter>();
            }

            if (_playerPresenter != null && _playerPresenter.EntityId.IsValid)
            {
                _playerId = _playerPresenter.EntityId;
            }
            else if (!_playerId.IsValid)
            {
                _playerId = new DomainEntityId(_fallbackPlayerId);
            }
        }

        private void TryBindEvents()
        {
            if (_hitResolvedSub != null || _combatService != null)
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
                _eventBus = bootstrap.EventBus;
                _hitResolvedSub = _eventBus.Subscribe<CombatHitResolvedEvent>(HandleHitResolved);
            }
            else if (bootstrap.CombatService != null)
            {
                _combatService = bootstrap.CombatService;
                _combatService.HitResolved += HandleHitResolved;
            }
        }

        private void UnbindEvents()
        {
            _hitResolvedSub?.Dispose();
            _hitResolvedSub = null;
            _eventBus = null;

            if (_combatService != null)
            {
                _combatService.HitResolved -= HandleHitResolved;
                _combatService = null;
            }
        }

        private void HandleHitResolved(CombatHitResolvedEvent evt)
        {
            if (evt.Resolution.Status == HitResolutionStatus.Accepted && evt.DamageAccepted)
            {
                _hitMarkerTimer = _hitMarkerDuration;
                if (_crosshairImage != null)
                {
                    if (_crosshairHitSprite != null)
                    {
                        _crosshairImage.sprite = _crosshairHitSprite;
                    }

                    _crosshairImage.color = _crosshairHitColor;
                }
            }
        }

        private void RefreshHud()
        {
            if (_playerPresenter == null || !_playerId.IsValid)
            {
                ResolvePlayer();
            }

            GameBootstrap bootstrap = GameBootstrap.Instance;

            // 1. Health read-only snapshot
            if (bootstrap != null && bootstrap.HealthService != null && _playerId.IsValid)
            {
                HealthSnapshot snapshot = bootstrap.HealthService.Read(_playerId);
                int current = snapshot.CurrentHealth;
                int max = snapshot.MaxHealth;

                if (_healthFillImage != null)
                {
                    _healthFillImage.fillAmount = max > 0 ? (float)current / max : 0f;
                }

                if (_healthText != null)
                {
                    _healthText.text = $"{current} / {max}";
                }
            }

            // 1b. Stamina bar snapshot
            if (_playerPresenter != null)
            {
                float curStamina = _playerPresenter.CurrentStamina;
                float maxStamina = Mathf.Max(1f, _playerPresenter.MaxStamina);

                if (_staminaFillImage != null)
                {
                    _staminaFillImage.fillAmount = Mathf.Clamp01(curStamina / maxStamina);
                }

                if (_staminaText != null)
                {
                    _staminaText.text = $"STAMINA: {Mathf.FloorToInt(curStamina)} / {Mathf.FloorToInt(maxStamina)}";
                }
            }

            // 2. Equipped weapon icon, quickslots, magazine, reserve ammo & reload highlight
            WeaponDefinition weapon = _playerPresenter != null ? _playerPresenter.EquippedWeapon : null;
            if (weapon != null)
            {
                if (_weaponIconImage != null)
                {
                    Sprite resolvedSprite = ResolveWeaponSprite(weapon);
                    if (resolvedSprite != null)
                    {
                        _weaponIconImage.sprite = resolvedSprite;
                    }
                }

                int activeSlot = ResolveActiveSlotIndex(weapon);
                UpdateQuickSlotVisual(_quickSlot1Image, activeSlot == 1);
                UpdateQuickSlotVisual(_quickSlot2Image, activeSlot == 2);
                UpdateQuickSlotVisual(_quickSlot3Image, activeSlot == 3);

                if (bootstrap != null && bootstrap.CombatService != null && _playerId.IsValid)
                {
                    int mag = bootstrap.CombatService.GetMagazineAmmo(_playerId, weapon.Id);
                    int reserve = bootstrap.CombatService.GetReserveAmmo(_playerId, weapon.Id);
                    bool isReloading = bootstrap.CombatService.IsReloading(_playerId, weapon.Id);

                    if (_ammoText != null)
                    {
                        _ammoText.text = isReloading ? "RELOAD..." : $"{mag:00} / {reserve:000}";
                    }

                    if (_reloadIconImage != null)
                    {
                        _reloadIconImage.color = (isReloading || mag == 0)
                            ? _reloadHighlightColor
                            : _reloadNormalColor;
                    }
                }
            }

            // 3. Dodge indicator
            if (_dodgeIconImage != null && _playerPresenter != null && _playerPresenter.Motor != null)
            {
                _dodgeIconImage.color = _playerPresenter.Motor.CurrentState == PlayerActionState.Dodging
                    ? _dodgeActiveColor
                    : _dodgeNormalColor;
            }

            // 4. Phase 4 Outpost Resources (Scrap & Medkit)
            if (bootstrap != null && bootstrap.InventoryService != null)
            {
                int scrapCount = bootstrap.InventoryService.GetTotalAmount(CraftingAndUpgradeService.ScrapMetalId);
                int medkitCount = bootstrap.InventoryService.GetTotalAmount(CraftingAndUpgradeService.SmallMedkitId);

                if (_scrapText != null)
                {
                    _scrapText.text = $"SCRAP: {scrapCount:00}";
                }

                if (_medkitText != null)
                {
                    _medkitText.text = $"MEDKIT: {medkitCount} [H]";
                }
            }

            // 5. Phase 4 Weapon Tier & Installed Attachments
            if (_weaponTierText != null && weapon != null)
            {
                int tier = 1;
                int installedCount = 0;
                if (bootstrap?.CraftingAndUpgradeService != null)
                {
                    tier = bootstrap.CraftingAndUpgradeService.GetWeaponTier(weapon.Id);
                    installedCount = bootstrap.CraftingAndUpgradeService.GetInstalledAttachments(weapon.Id).Count;
                }

                if (Application.isPlaying && _playerPresenter != null)
                {
                    _weaponTierText.text = $"TIER {tier} ({installedCount}/4) [C]Craft ({_playerPresenter.CraftsRemainingInStage}/{_playerPresenter.MaxCraftsPerStage}) [E]Upgrade";
                }
                else
                {
                    _weaponTierText.text = $"TIER {tier} ({installedCount}/4) [C]Craft [E]Upgrade";
                }
            }

            // 6. Phase 3 Giant Boss Health Bar UI
            if (_bossPresenter == null || !_bossPresenter.gameObject.activeInHierarchy)
            {
                _bossPresenter = FindAnyObjectByType<BossPresenter>();
            }

            bool bossActive = _bossPresenter != null &&
                              _bossPresenter.gameObject.activeInHierarchy &&
                              bootstrap?.HealthService != null &&
                              _bossPresenter.EntityId.IsValid;

            if (bossActive)
            {
                HealthSnapshot bossSnap = bootstrap.HealthService.Read(_bossPresenter.EntityId);
                if (bossSnap.MaxHealth > 0)
                {
                    if (_bossHudPanel != null)
                    {
                        _bossHudPanel.SetActive(true);
                    }

                    if (_bossHealthFillImage != null)
                    {
                        _bossHealthFillImage.fillAmount = bossSnap.MaxHealth > 0
                            ? (float)bossSnap.CurrentHealth / bossSnap.MaxHealth
                            : 0f;
                        _bossHealthFillImage.color = _bossPresenter.CurrentPhase == 2
                            ? _bossPhase2FillColor
                            : _bossPhase1FillColor;
                    }

                    if (_bossHealthText != null)
                    {
                        _bossHealthText.text = $"{bossSnap.CurrentHealth} / {bossSnap.MaxHealth}";
                    }

                    if (_bossNameAndPhaseText != null)
                    {
                        _bossNameAndPhaseText.text = _bossPresenter.Brain != null
                            ? _bossPresenter.Brain.FormatBossHudStatusLabel(bossSnap.CurrentHealth, bossSnap.MaxHealth)
                            : $"THE BIO-TITAN [PHASE {_bossPresenter.CurrentPhase}]";
                    }

                    if (_bossPhase2BadgeImage != null)
                    {
                        bool isPhase2 = _bossPresenter.CurrentPhase == 2;
                        _bossPhase2BadgeImage.color = isPhase2
                            ? new Color(1f, 0.25f, 0.2f, 1f)
                            : new Color(1f, 1f, 1f, 0.22f);
                        _bossPhase2BadgeImage.rectTransform.localScale = isPhase2
                            ? new Vector3(1.12f, 1.12f, 1f)
                            : Vector3.one;
                    }

                    if (_bossWeakPointBadgeImage != null)
                    {
                        bool weakExposed = _bossPresenter.IsWeakPointExposed;
                        _bossWeakPointBadgeImage.color = weakExposed
                            ? new Color(1f, 0.72f, 0.15f, 1f)
                            : new Color(1f, 1f, 1f, 0.22f);
                        _bossWeakPointBadgeImage.rectTransform.localScale = weakExposed
                            ? new Vector3(1.12f, 1.12f, 1f)
                            : Vector3.one;
                    }
                }
            }
            else if (Application.isPlaying && _bossHudPanel != null)
            {
                _bossHudPanel.SetActive(false);
            }

            // 7. Stage 3 Extraction Objective & Win/Loss End Screen
            ExtractionAndSessionLoopLogic session = bootstrap?.ExtractionSessionService;
            if (session != null)
            {
                if (_objectiveStatusText != null)
                {
                    EscalationWavePresenter wavePresenter = FindAnyObjectByType<EscalationWavePresenter>();
                    if (Application.isPlaying && wavePresenter != null && !wavePresenter.IsBossWaveActive && !wavePresenter.IsAllWavesCleared)
                    {
                        _objectiveStatusText.text = $"{wavePresenter.CurrentWaveName} ({wavePresenter.ActiveEnemyCount} LEFT)";
                    }
                    else
                    {
                        _objectiveStatusText.text = session.FormatObjectiveStatusText(bootstrap?.InventoryService);
                    }
                }

                bool isEnded = session.SessionOutcome != GameSessionOutcome.InProgress;
                if (_sessionOutcomeOverlayPanel != null)
                {
                    _sessionOutcomeOverlayPanel.SetActive(isEnded);
                }

                if (isEnded)
                {
                    if (_sessionOutcomeTitleText != null)
                    {
                        _sessionOutcomeTitleText.text = session.BannerTitle;
                    }

                    if (_sessionOutcomeSubtitleText != null)
                    {
                        _sessionOutcomeSubtitleText.text = session.BannerSubtitle;
                    }

                    if (_sessionOutcomeBadgeImage != null)
                    {
                        Sprite badge = session.SessionOutcome == GameSessionOutcome.Victory
                            ? _victoryBadgeSprite
                            : _defeatBadgeSprite;
                        if (badge != null)
                        {
                            _sessionOutcomeBadgeImage.sprite = badge;
                        }
                    }
                }
            }
        }

        private void UpdateQuickSlotVisual(Image slotImage, bool isActive)
        {
            if (slotImage == null)
            {
                return;
            }

            slotImage.color = isActive ? _quickSlotActiveColor : _quickSlotInactiveColor;
            slotImage.rectTransform.localScale = isActive ? new Vector3(1.08f, 1.08f, 1f) : Vector3.one;
        }

        private void UpdateCrosshair()
        {
            if (_crosshairImage == null)
            {
                return;
            }

            if (Mouse.current != null)
            {
                _crosshairImage.rectTransform.position = Mouse.current.position.ReadValue();
            }

            if (_hitMarkerTimer > 0f)
            {
                _hitMarkerTimer -= Time.deltaTime;
                if (_hitMarkerTimer > 0f)
                {
                    return;
                }
            }

            bool isAiming = _playerPresenter != null &&
                            _playerPresenter.Motor != null &&
                            (_playerPresenter.Motor.CurrentState == PlayerActionState.Aiming ||
                             _playerPresenter.Motor.CurrentState == PlayerActionState.Shooting);

            Sprite targetSprite = isAiming && _crosshairAimSprite != null
                ? _crosshairAimSprite
                : _crosshairDefaultSprite;

            if (targetSprite != null)
            {
                _crosshairImage.sprite = targetSprite;
            }

            _crosshairImage.color = Color.white;
        }
    }
}
