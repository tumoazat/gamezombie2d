using System;
using GameZombie.Domain.Health;
using GameZombie.Domain.Input;

namespace GameZombie.Domain.AI
{
    public enum ZombieBehaviorState
    {
        Idle,
        Alert,
        Chase,
        Approach,
        Telegraph,
        Active,
        Recovery,
        Stagger,
        Dead
    }

    public enum SimulationTier
    {
        Full,
        Throttled,
        Sleeping
    }

    public interface IAiClock
    {
        float Now { get; }
        float DeltaTime { get; }
    }

    public readonly struct AttackIntent
    {
        public AttackIntent(EntityId attackerId, EntityId targetId, float damage, Vector2D attackOrigin)
        {
            AttackerId = attackerId;
            TargetId = targetId;
            Damage = damage;
            AttackOrigin = attackOrigin;
        }

        public EntityId AttackerId { get; }
        public EntityId TargetId { get; }
        public float Damage { get; }
        public Vector2D AttackOrigin { get; }
    }

    /// <summary>
    /// Zombie AI brain implementing ADR-0009 and enemy-ai-zombies.md:
    /// - Explicit perception & states
    /// - Simulation tiers (Full, Throttled, Sleeping)
    /// - Attack token acquisition for fair attack telegraphing
    /// - Stagger and death reaction
    /// </summary>
    public sealed class ZombieBrain
    {
        private readonly EntityId _id;
        private readonly ZombieRoleConfig _config;
        private readonly IAttackTokenBucket _tokenBucket;
        private readonly IAiClock _clock;

        public Vector2D Position { get; private set; }
        public Vector2D Velocity { get; private set; }
        public ZombieBehaviorState CurrentState { get; private set; } = ZombieBehaviorState.Idle;
        public SimulationTier CurrentTier { get; private set; } = SimulationTier.Full;

        private float _stateTimer;
        private float _accumulatedStagger;
        private bool _attackCommittedThisHit;

        public event Action<AttackIntent> OnAttackLanded;
        public event Action<ZombieBehaviorState> OnStateChanged;

        public ZombieBrain(
            EntityId id,
            ZombieRoleConfig config,
            IAttackTokenBucket tokenBucket,
            IAiClock clock,
            Vector2D spawnPosition)
        {
            _id = id;
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _tokenBucket = tokenBucket ?? throw new ArgumentNullException(nameof(tokenBucket));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            Position = spawnPosition;
        }

        public void SetSimulationTier(SimulationTier tier)
        {
            CurrentTier = tier;
        }

        public void ApplyStagger(float amount)
        {
            if (CurrentState == ZombieBehaviorState.Dead) return;

            _accumulatedStagger += amount;
            if (_accumulatedStagger >= _config.StaggerThreshold)
            {
                _accumulatedStagger = 0f;
                _tokenBucket.ReleaseToken(_id);
                Velocity = Vector2D.Zero;
                _stateTimer = 0.5f; // Stagger duration
                SetState(ZombieBehaviorState.Stagger);
            }
        }

        public void NotifyDeath()
        {
            _tokenBucket.ReleaseToken(_id);
            Velocity = Vector2D.Zero;
            SetState(ZombieBehaviorState.Dead);
        }

        public void Tick(Vector2D playerPosition, bool playerVisible, EntityId playerId)
        {
            if (CurrentState == ZombieBehaviorState.Dead || CurrentTier == SimulationTier.Sleeping)
            {
                Velocity = Vector2D.Zero;
                return;
            }

            Vector2D toPlayer = new Vector2D(playerPosition.X - Position.X, playerPosition.Y - Position.Y);
            float dist = toPlayer.Magnitude;
            Vector2D dir = toPlayer.Normalized;

            switch (CurrentState)
            {
                case ZombieBehaviorState.Idle:
                    Velocity = Vector2D.Zero;
                    if (playerVisible && dist <= 12f)
                    {
                        _stateTimer = 0.3f; // Alert cue
                        SetState(ZombieBehaviorState.Alert);
                    }
                    break;

                case ZombieBehaviorState.Alert:
                    Velocity = Vector2D.Zero;
                    _stateTimer -= _clock.DeltaTime;
                    if (_stateTimer <= 0f)
                    {
                        SetState(ZombieBehaviorState.Chase);
                        Velocity = new Vector2D(dir.X * _config.MoveSpeed, dir.Y * _config.MoveSpeed);
                        Position = new Vector2D(Position.X + (Velocity.X * _clock.DeltaTime), Position.Y + (Velocity.Y * _clock.DeltaTime));
                    }
                    break;

                case ZombieBehaviorState.Chase:
                    if (dist <= _config.AttackRange)
                    {
                        Velocity = Vector2D.Zero;
                        if (_tokenBucket.TryAcquireToken(_id, _config.Type))
                        {
                            _stateTimer = _config.TelegraphDuration;
                            SetState(ZombieBehaviorState.Telegraph);
                        }
                        else
                        {
                            SetState(ZombieBehaviorState.Approach);
                        }
                    }
                    else
                    {
                        Velocity = new Vector2D(dir.X * _config.MoveSpeed, dir.Y * _config.MoveSpeed);
                        Position = new Vector2D(Position.X + (Velocity.X * _clock.DeltaTime), Position.Y + (Velocity.Y * _clock.DeltaTime));
                    }
                    break;

                case ZombieBehaviorState.Approach:
                    // Waiting for attack token; circle or hold distance
                    if (_tokenBucket.TryAcquireToken(_id, _config.Type))
                    {
                        _stateTimer = _config.TelegraphDuration;
                        SetState(ZombieBehaviorState.Telegraph);
                    }
                    else if (dist > _config.AttackRange * 1.5f)
                    {
                        SetState(ZombieBehaviorState.Chase);
                    }
                    break;

                case ZombieBehaviorState.Telegraph:
                    Velocity = Vector2D.Zero;
                    _stateTimer -= _clock.DeltaTime;
                    if (_stateTimer <= 0f)
                    {
                        _stateTimer = _config.ActiveDuration;
                        _attackCommittedThisHit = false;
                        SetState(ZombieBehaviorState.Active);
                    }
                    break;

                case ZombieBehaviorState.Active:
                    Velocity = Vector2D.Zero;
                    _stateTimer -= _clock.DeltaTime;
                    if (!_attackCommittedThisHit && dist <= _config.AttackRange + 0.3f)
                    {
                        _attackCommittedThisHit = true;
                        OnAttackLanded?.Invoke(new AttackIntent(_id, playerId, _config.AttackDamage, Position));
                    }

                    if (_stateTimer <= 0f)
                    {
                        _tokenBucket.ReleaseToken(_id);
                        _stateTimer = _config.RecoveryDuration;
                        SetState(ZombieBehaviorState.Recovery);
                    }
                    break;

                case ZombieBehaviorState.Recovery:
                    Velocity = Vector2D.Zero;
                    _stateTimer -= _clock.DeltaTime;
                    if (_stateTimer <= 0f)
                    {
                        SetState(ZombieBehaviorState.Chase);
                    }
                    break;

                case ZombieBehaviorState.Stagger:
                    Velocity = Vector2D.Zero;
                    _stateTimer -= _clock.DeltaTime;
                    if (_stateTimer <= 0f)
                    {
                        SetState(ZombieBehaviorState.Chase);
                    }
                    break;
            }
        }

        private void SetState(ZombieBehaviorState newState)
        {
            if (CurrentState == newState) return;
            CurrentState = newState;
            OnStateChanged?.Invoke(newState);
        }
    }
}
