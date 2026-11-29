using System;
using GameZombie.Domain.Health;
using GameZombie.Domain.Input;

namespace GameZombie.Domain.AI
{
    public enum CleanupSoldierState
    {
        Walk = 0,
        Aim = 1,
        Fire = 2,
        Hurt = 3,
        Death = 4
    }

    public readonly struct SoldierBurstFireEvent
    {
        public SoldierBurstFireEvent(
            EntityId soldierId,
            EntityId targetId,
            int damage,
            Vector2D origin,
            Vector2D aimDirection)
        {
            SoldierId = soldierId;
            TargetId = targetId;
            Damage = damage;
            Origin = origin;
            AimDirection = aimDirection;
        }

        public EntityId SoldierId { get; }
        public EntityId TargetId { get; }
        public int Damage { get; }
        public Vector2D Origin { get; }
        public Vector2D AimDirection { get; }
    }

    public sealed class CleanupSoldierConfig
    {
        public int MaxHealth { get; set; } = 60;
        public float MoveSpeed { get; set; } = 2.8f;
        public float PreferredMinRange { get; set; } = 4.5f;
        public float PreferredMaxRange { get; set; } = 7.5f;
        public float RetreatThresholdRange { get; set; } = 3.5f;
        public float LaserAimTelegraphDuration { get; set; } = 0.8f;
        public float FireDuration { get; set; } = 0.3f;
        public float RecoveryCooldown { get; set; } = 1.0f;
        public int BurstDamage { get; set; } = 18;
        public float PistolArmorDamageMultiplier { get; set; } = 0.75f;
        public float StaggerThreshold { get; set; } = 15f;
        public float StaggerDuration { get; set; } = 0.55f;

        public static CleanupSoldierConfig Default => new CleanupSoldierConfig();
    }

    /// <summary>
    /// Pure C# Domain AI brain for the Government Cleanup Force soldier (Hazmat Cleaner).
    /// Implements government-cleanup-force.md, ADR-0001, ADR-0008, and ADR-0009.
    /// </summary>
    public sealed class CleanupSoldierBrain
    {
        private readonly CleanupSoldierConfig _config;
        private readonly IAiClock _clock;

        private float _stateTimer;
        private float _cooldownTimer;
        private float _accumulatedStagger;

        public CleanupSoldierBrain(
            EntityId id,
            CleanupSoldierConfig config,
            IAiClock clock,
            Vector2D spawnPosition)
        {
            Id = id;
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            Position = spawnPosition;
        }

        public EntityId Id { get; }
        public Vector2D Position { get; private set; }
        public Vector2D Velocity { get; private set; }
        public Vector2D AimDirection { get; private set; } = new Vector2D(-1f, 0f);
        public CleanupSoldierState CurrentState { get; private set; } = CleanupSoldierState.Walk;
        public bool IsLaserSightActive => CurrentState == CleanupSoldierState.Aim;
        public bool IsDead => CurrentState == CleanupSoldierState.Death;

        public event Action<CleanupSoldierState> OnStateChanged;
        public event Action<SoldierBurstFireEvent> OnBurstFired;

        public void ApplyStagger(float staggerAmount)
        {
            if (IsDead || staggerAmount <= 0f)
            {
                return;
            }

            _accumulatedStagger += staggerAmount;
            if (_accumulatedStagger >= _config.StaggerThreshold)
            {
                _accumulatedStagger = 0f;
                Velocity = Vector2D.Zero;
                _stateTimer = _config.StaggerDuration;
                SetState(CleanupSoldierState.Hurt);
            }
        }

        public void NotifyDeath()
        {
            Velocity = Vector2D.Zero;
            SetState(CleanupSoldierState.Death);
        }

        public void Tick(Vector2D playerPosition, bool hasLineOfSight, EntityId playerId)
        {
            if (IsDead)
            {
                Velocity = Vector2D.Zero;
                return;
            }

            Vector2D toPlayer = new Vector2D(playerPosition.X - Position.X, playerPosition.Y - Position.Y);
            float dist = toPlayer.Magnitude;
            Vector2D dir = toPlayer.Normalized;

            if (dist > 0.0001f)
            {
                AimDirection = dir;
            }

            switch (CurrentState)
            {
                case CleanupSoldierState.Walk:
                    if (_cooldownTimer > 0f)
                    {
                        _cooldownTimer = Math.Max(0f, _cooldownTimer - _clock.DeltaTime);
                    }

                    if (dist > _config.PreferredMaxRange || !hasLineOfSight)
                    {
                        Velocity = new Vector2D(dir.X * _config.MoveSpeed, dir.Y * _config.MoveSpeed);
                        Position = new Vector2D(
                            Position.X + (Velocity.X * _clock.DeltaTime),
                            Position.Y + (Velocity.Y * _clock.DeltaTime));
                    }
                    else if (dist < _config.RetreatThresholdRange)
                    {
                        float retreatSpeed = _config.MoveSpeed * 0.85f;
                        Velocity = new Vector2D(-dir.X * retreatSpeed, -dir.Y * retreatSpeed);
                        Position = new Vector2D(
                            Position.X + (Velocity.X * _clock.DeltaTime),
                            Position.Y + (Velocity.Y * _clock.DeltaTime));
                    }
                    else
                    {
                        Velocity = Vector2D.Zero;
                        if (hasLineOfSight && _cooldownTimer <= 0f)
                        {
                            _stateTimer = _config.LaserAimTelegraphDuration;
                            SetState(CleanupSoldierState.Aim);
                        }
                    }
                    break;

                case CleanupSoldierState.Aim:
                    Velocity = Vector2D.Zero;
                    _stateTimer -= _clock.DeltaTime;
                    if (_stateTimer <= 0f)
                    {
                        _stateTimer = _config.FireDuration;
                        SetState(CleanupSoldierState.Fire);
                        OnBurstFired?.Invoke(new SoldierBurstFireEvent(
                            Id,
                            playerId,
                            _config.BurstDamage,
                            Position,
                            AimDirection));
                    }
                    break;

                case CleanupSoldierState.Fire:
                    Velocity = Vector2D.Zero;
                    _stateTimer -= _clock.DeltaTime;
                    if (_stateTimer <= 0f)
                    {
                        _cooldownTimer = _config.RecoveryCooldown;
                        SetState(CleanupSoldierState.Walk);
                    }
                    break;

                case CleanupSoldierState.Hurt:
                    Velocity = Vector2D.Zero;
                    _stateTimer -= _clock.DeltaTime;
                    if (_stateTimer <= 0f)
                    {
                        SetState(CleanupSoldierState.Walk);
                    }
                    break;
            }
        }

        private void SetState(CleanupSoldierState newState)
        {
            if (CurrentState == newState)
            {
                return;
            }

            CurrentState = newState;
            OnStateChanged?.Invoke(newState);
        }
    }
}
