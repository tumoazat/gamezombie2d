using System.Collections.Generic;
using UnityEngine;
using GameZombie.Domain.AI;
using GameZombie.Domain.Health;
using DomainEntityId = GameZombie.Domain.Health.EntityId;

namespace GameZombie.Presentation
{
    /// <summary>
    /// Presentation component orchestrating the 3 Floors x 3 Stages (9 Stages: 1-1 to 3-3) tactical campaign
    /// and connecting domain <see cref="EscalationWaveDirector"/> with active scene enemy presenters
    /// and inter-stage <see cref="TacticalBuffDraftPresenter"/> card selection.
    /// </summary>
    public sealed class EscalationWavePresenter : MonoBehaviour
    {
        private EscalationWaveDirector _director;
        private IHealthService _healthService;
        private PlayerPresenter _playerPresenter;
        private TacticalBuffDraftPresenter _buffDraftPresenter;
        private bool _isInitialized;

        private int _currentStageIndex = 0; // 0..8 (1-1 to 3-3)
        private readonly List<ZombiePresenter> _allZombies = new List<ZombiePresenter>();
        private readonly List<CleanupSoldierPresenter> _allSoldiers = new List<CleanupSoldierPresenter>();
        private readonly List<BossPresenter> _allBosses = new List<BossPresenter>();
        private readonly HashSet<DomainEntityId> _stageRemainingEnemies = new HashSet<DomainEntityId>();

        public EscalationWaveDirector Director => _director;
        public int CurrentWaveIndex => _director != null ? _director.CurrentWaveIndex : 1;
        public int CurrentStageIndex => _currentStageIndex;
        public TacticalStageDefinition CurrentStageDefinition => TacticalCampaignCatalog.GetStage(_currentStageIndex);
        public string CurrentWaveName => $"{CurrentStageDefinition.DisplayName} [{CurrentStageDefinition.StageCode}]";
        public int ActiveEnemyCount => _stageRemainingEnemies.Count > 0
            ? _stageRemainingEnemies.Count
            : (_director != null ? _director.ActiveEnemyCount : 0);
        public bool IsBossWaveActive => CurrentStageDefinition.IncludesBoss && !IsAllWavesCleared;
        public bool IsAllWavesCleared => _director != null && _director.IsAllWavesCleared;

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

            UnbindEvents();

            _director = new EscalationWaveDirector(bootstrap?.EventBus);
            _playerPresenter = FindAnyObjectByType<PlayerPresenter>();
            _buffDraftPresenter = FindAnyObjectByType<TacticalBuffDraftPresenter>(FindObjectsInactive.Include);

            _allZombies.Clear();
            _allSoldiers.Clear();
            _allBosses.Clear();

            ZombiePresenter[] zombies = FindObjectsByType<ZombiePresenter>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < zombies.Length; i++)
            {
                if (zombies[i] != null && zombies[i].EntityId.IsValid)
                {
                    _allZombies.Add(zombies[i]);
                }
            }

            CleanupSoldierPresenter[] soldiers = FindObjectsByType<CleanupSoldierPresenter>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < soldiers.Length; i++)
            {
                if (soldiers[i] != null && soldiers[i].EntityId.IsValid)
                {
                    _allSoldiers.Add(soldiers[i]);
                }
            }

            BossPresenter[] bosses = FindObjectsByType<BossPresenter>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < bosses.Length; i++)
            {
                if (bosses[i] != null && bosses[i].EntityId.IsValid)
                {
                    _allBosses.Add(bosses[i]);
                }
            }

            if (bootstrap != null && bootstrap.HealthService != null)
            {
                _healthService = bootstrap.HealthService;
                _healthService.EntityDied += HandleEntityDied;
            }

            _currentStageIndex = 0;
            SetupStage(_currentStageIndex);

            _isInitialized = true;
        }

        private void SetupStage(int stageIndex)
        {
            TacticalStageDefinition stageDef = TacticalCampaignCatalog.GetStage(stageIndex);
            _stageRemainingEnemies.Clear();

            int shamblersNeeded = stageDef.ShamblerCount;
            int runnersNeeded = stageDef.RunnerCount;
            int spittersNeeded = stageDef.AcidSpitterCount;
            int tanksNeeded = stageDef.TankCount;
            int juggernautsNeeded = stageDef.JuggernautCount;
            int soldiersNeeded = stageDef.CleanupSoldierCount;
            bool needBoss = stageDef.IncludesBoss;

            float hpMult = stageDef.EnemyHealthMultiplier *
                           (1f + (_playerPresenter != null ? _playerPresenter.TacticalModifiers.EnemyHealthDebuffBonus : 0f));

            for (int i = 0; i < _allZombies.Count; i++)
            {
                ZombiePresenter z = _allZombies[i];
                if (z == null) continue;

                bool activate = false;
                if (z.Type == ZombieType.Shambler && shamblersNeeded > 0) { activate = true; shamblersNeeded--; }
                else if (z.Type == ZombieType.Runner && runnersNeeded > 0) { activate = true; runnersNeeded--; }
                else if (z.Type == ZombieType.AcidSpitter && spittersNeeded > 0) { activate = true; spittersNeeded--; }
                else if (z.Type == ZombieType.Tank && tanksNeeded > 0) { activate = true; tanksNeeded--; }
                else if (z.Type == ZombieType.ArmoredJuggernaut && juggernautsNeeded > 0) { activate = true; juggernautsNeeded--; }

                z.gameObject.SetActive(activate);
                if (activate)
                {
                    ReviveAndScaleEnemyHealth(z.EntityId, Mathf.RoundToInt(z.RoleConfig.MaxHealth * hpMult), z.gameObject);
                    z.Initialize(GameBootstrap.Instance);
                    _stageRemainingEnemies.Add(z.EntityId);
                }
            }

            for (int i = 0; i < _allSoldiers.Count; i++)
            {
                CleanupSoldierPresenter s = _allSoldiers[i];
                if (s == null) continue;

                bool activate = soldiersNeeded > 0;
                if (activate) soldiersNeeded--;

                s.gameObject.SetActive(activate);
                if (activate)
                {
                    ReviveAndScaleEnemyHealth(s.EntityId, Mathf.RoundToInt(60 * hpMult), s.gameObject);
                    s.Initialize(GameBootstrap.Instance);
                    _stageRemainingEnemies.Add(s.EntityId);
                }
            }

            for (int i = 0; i < _allBosses.Count; i++)
            {
                BossPresenter b = _allBosses[i];
                if (b == null) continue;

                b.gameObject.SetActive(needBoss);
                if (needBoss)
                {
                    ReviveAndScaleEnemyHealth(b.EntityId, Mathf.RoundToInt(1200 * hpMult), b.gameObject);
                    b.Initialize(GameBootstrap.Instance);
                    _stageRemainingEnemies.Add(b.EntityId);
                }
            }

            _playerPresenter?.ResetStageCraftQuota(stageDef);

            int directorWave = stageDef.FloorIndex < 1 ? 1 : (stageDef.FloorIndex > 3 ? 3 : stageDef.FloorIndex);
            _director.StartWave(directorWave, _stageRemainingEnemies);
        }

        private void ReviveAndScaleEnemyHealth(DomainEntityId id, int scaledMaxHealth, GameObject go)
        {
            if (_healthService != null && id.IsValid)
            {
                _healthService.Unregister(id);
                _healthService.Register(id, Mathf.Max(10, scaledMaxHealth));
            }

            if (go != null)
            {
                Collider2D[] cols = go.GetComponentsInChildren<Collider2D>(true);
                for (int i = 0; i < cols.Length; i++)
                {
                    cols[i].enabled = true;
                }
            }
        }

        private void OnDestroy()
        {
            UnbindEvents();
        }

        private void UnbindEvents()
        {
            if (_healthService != null)
            {
                _healthService.EntityDied -= HandleEntityDied;
                _healthService = null;
            }
        }

        private void HandleEntityDied(EntityDiedEvent evt)
        {
            if (_director == null || !evt.Entity.IsValid)
            {
                return;
            }

            if (!_stageRemainingEnemies.Remove(evt.Entity))
            {
                return;
            }

            if (_stageRemainingEnemies.Count > 0)
            {
                return;
            }

            // Current stage cleared! Advance across the 9 stages (1-1 to 3-3)
            if (_currentStageIndex < TacticalCampaignCatalog.TotalStages - 1)
            {
                _currentStageIndex++;
                TacticalStageDefinition nextStage = TacticalCampaignCatalog.GetStage(_currentStageIndex);

                if (Application.isPlaying && _buffDraftPresenter != null)
                {
                    _buffDraftPresenter.ShowDraftForStage(nextStage, chosenCard =>
                    {
                        _playerPresenter?.ApplyTacticalCard(chosenCard, nextStage);
                        SetupStage(_currentStageIndex);
                    });
                }
                else
                {
                    SetupStage(_currentStageIndex);
                }
            }
            else
            {
                // Final Stage 3-3 cleared!
                _director.NotifyEnemyDefeated(evt.Entity, autoAdvanceWave: true);
            }
        }
    }
}
