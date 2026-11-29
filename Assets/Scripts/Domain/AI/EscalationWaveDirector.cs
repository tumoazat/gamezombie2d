using System;
using System.Collections.Generic;
using GameZombie.Domain.Events;
using GameZombie.Domain.Health;

namespace GameZombie.Domain.AI
{
    public readonly struct WaveStartedEvent
    {
        public WaveStartedEvent(int waveIndex, string waveName, int enemyCount, bool includesBoss)
        {
            WaveIndex = waveIndex;
            WaveName = waveName;
            EnemyCount = enemyCount;
            IncludesBoss = includesBoss;
        }

        public int WaveIndex { get; }
        public string WaveName { get; }
        public int EnemyCount { get; }
        public bool IncludesBoss { get; }
    }

    public readonly struct AllWavesClearedEvent
    {
        public AllWavesClearedEvent(int totalWavesCleared)
        {
            TotalWavesCleared = totalWavesCleared;
        }

        public int TotalWavesCleared { get; }
    }

    /// <summary>
    /// Pure C# Wave Director coordinating the 3 escalation phases:
    /// Wave 1: Outbreak Perimeter
    /// Wave 2: Escalation & Cleanup Force
    /// Wave 3: Final Escape & Bio-Titan Boss
    /// </summary>
    public sealed class EscalationWaveDirector
    {
        private const int TotalWaveCount = 3;

        private readonly IEventBus _eventBus;
        private readonly HashSet<EntityId> _activeEnemies = new HashSet<EntityId>();

        public EscalationWaveDirector(IEventBus eventBus = null)
        {
            _eventBus = eventBus;
        }

        public int CurrentWaveIndex { get; private set; }
        public int ActiveEnemyCount => _activeEnemies.Count;
        public bool IsBossWaveActive => CurrentWaveIndex == TotalWaveCount && !IsAllWavesCleared;
        public bool IsAllWavesCleared { get; private set; }

        public event Action<WaveStartedEvent> OnWaveStarted;
        public event Action<AllWavesClearedEvent> OnAllWavesCleared;

        public WaveStartedEvent StartWave(int waveIndex, IEnumerable<EntityId> waveEnemies = null)
        {
            if (waveIndex < 1 || waveIndex > TotalWaveCount)
            {
                throw new ArgumentOutOfRangeException(nameof(waveIndex), "Wave index must be between 1 and 3.");
            }

            CurrentWaveIndex = waveIndex;
            IsAllWavesCleared = false;
            _activeEnemies.Clear();

            if (waveEnemies != null)
            {
                foreach (EntityId enemyId in waveEnemies)
                {
                    if (enemyId.IsValid)
                    {
                        _activeEnemies.Add(enemyId);
                    }
                }
            }

            string waveName = GetWaveName(waveIndex);
            bool includesBoss = waveIndex == TotalWaveCount;

            WaveStartedEvent startedEvent = new WaveStartedEvent(
                CurrentWaveIndex,
                waveName,
                _activeEnemies.Count,
                includesBoss);

            OnWaveStarted?.Invoke(startedEvent);
            _eventBus?.Publish(startedEvent);
            return startedEvent;
        }

        public void RegisterWaveEnemy(EntityId enemyId)
        {
            if (enemyId.IsValid)
            {
                _activeEnemies.Add(enemyId);
            }
        }

        public bool NotifyEnemyDefeated(EntityId enemyId, bool autoAdvanceWave = true)
        {
            if (!_activeEnemies.Remove(enemyId))
            {
                return false;
            }

            if (_activeEnemies.Count == 0 && autoAdvanceWave)
            {
                if (CurrentWaveIndex < TotalWaveCount)
                {
                    StartWave(CurrentWaveIndex + 1);
                }
                else
                {
                    IsAllWavesCleared = true;
                    AllWavesClearedEvent clearedEvent = new AllWavesClearedEvent(TotalWaveCount);
                    OnAllWavesCleared?.Invoke(clearedEvent);
                    _eventBus?.Publish(clearedEvent);
                }
            }

            return true;
        }

        private static string GetWaveName(int waveIndex)
        {
            switch (waveIndex)
            {
                case 1:
                    return "Phase 1: Outbreak Perimeter";
                case 2:
                    return "Phase 2: Escalation & Cleanup Force";
                case 3:
                    return "Phase 3: Final Escape & Bio-Titan Boss";
                default:
                    return $"Phase {waveIndex}";
            }
        }
    }
}
