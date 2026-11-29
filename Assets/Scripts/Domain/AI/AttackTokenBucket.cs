using System;
using System.Collections.Generic;
using GameZombie.Domain.Health;

namespace GameZombie.Domain.AI
{
    public interface IAttackTokenBucket
    {
        bool TryAcquireToken(EntityId zombieId, ZombieType type);
        void ReleaseToken(EntityId zombieId);
        bool HasToken(EntityId zombieId);
        int ActiveTokenCount { get; }
    }

    /// <summary>
    /// Fairness arbiter per ADR-0009 and enemy-ai-zombies.md:
    /// - Max 2 concurrent attack tokens across all active zombies
    /// - Max 1 Runner attack token simultaneously
    /// - Prevents unfair dogpiling on the player
    /// </summary>
    public sealed class AttackTokenBucket : IAttackTokenBucket
    {
        public const int MaxConcurrentTokens = 2;
        public const int MaxConcurrentRunnerTokens = 1;

        private readonly Dictionary<EntityId, ZombieType> _activeTokens = new Dictionary<EntityId, ZombieType>();

        public int ActiveTokenCount => _activeTokens.Count;

        public bool HasToken(EntityId zombieId) => _activeTokens.ContainsKey(zombieId);

        public bool TryAcquireToken(EntityId zombieId, ZombieType type)
        {
            if (!zombieId.IsValid) return false;
            if (_activeTokens.ContainsKey(zombieId)) return true;

            if (_activeTokens.Count >= MaxConcurrentTokens)
            {
                return false;
            }

            if (type == ZombieType.Runner)
            {
                int runnerCount = 0;
                foreach (ZombieType assigned in _activeTokens.Values)
                {
                    if (assigned == ZombieType.Runner) runnerCount++;
                }

                if (runnerCount >= MaxConcurrentRunnerTokens)
                {
                    return false;
                }
            }

            _activeTokens.Add(zombieId, type);
            return true;
        }

        public void ReleaseToken(EntityId zombieId)
        {
            _activeTokens.Remove(zombieId);
        }

        public void Clear()
        {
            _activeTokens.Clear();
        }
    }
}
