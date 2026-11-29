using System;
using GameZombie.Domain.Health;
using GameZombie.Domain.Input;

namespace GameZombie.Domain.AI
{
    public enum BossAnimatorState
    {
        Idle = 0,
        Slam = 1,
        Sweep = 2,
        Enraged = 3,
        Death = 4
    }

    public enum BossCombatPhase
    {
        Phase1 = 1,
        Phase2Enraged = 2
    }

    public enum BossAttackType
    {
        None = 0,
        GroundSlam = 1,
        ArmSweep = 2,
        DebrisThrow = 3,
        LeapSlam = 4,
        BulldozerCharge = 5,
        ToxicMortar = 6
    }

    public readonly struct BossAttackEvent
    {
        public BossAttackEvent(
            EntityId bossId,
            EntityId targetId,
            BossAttackType attackType,
            int damage,
            float radius,
            Vector2D origin,
            Vector2D direction)
        {
            BossId = bossId;
            TargetId = targetId;
            AttackType = attackType;
            Damage = damage;
            Radius = radius;
            Origin = origin;
            Direction = direction;
        }

        public EntityId BossId { get; }
        public EntityId TargetId { get; }
        public BossAttackType AttackType { get; }
        public int Damage { get; }
        public float Radius { get; }
        public Vector2D Origin { get; }
        public Vector2D Direction { get; }
    }

    public sealed class BioTitanBossConfig
    {
        public int MaxHealth { get; set; } = 1200;
        public float MoveSpeed { get; set; } = 1.8f;
        public float ArmorDamageMultiplier { get; set; } = 0.5f;
        public float WeakPointDamageMultiplier { get; set; } = 2.5f;
        public int WeakPointDownedThreshold { get; set; } = 120;
        public float DownedDuration { get; set; } = 4.0f;
        public float GroundSlamTelegraphDuration { get; set; } = 1.2f;
        public int GroundSlamDamage { get; set; } = 40;
        public float GroundSlamRadius { get; set; } = 3.5f;
        public float ArmSweepTelegraphDuration { get; set; } = 0.8f;
        public int ArmSweepDamage { get; set; } = 35;
        public float ArmSweepRange { get; set; } = 4.2f;
        public int DebrisThrowDamage { get; set; } = 25;
        public float DebrisThrowRange { get; set; } = 8.0f;
        public float LeapSlamTelegraphDuration { get; set; } = 1.15f;
        public float LeapSlamFlightDuration { get; set; } = 0.45f;
        public int LeapSlamDamage { get; set; } = 42;
        public float LeapSlamRadius { get; set; } = 3.8f;
        public float BulldozerChargeTelegraphDuration { get; set; } = 0.85f;
        public float BulldozerChargeDuration { get; set; } = 0.55f;
        public float BulldozerChargeSpeed { get; set; } = 11.5f;
        public int BulldozerChargeDamage { get; set; } = 36;
        public float ToxicMortarTelegraphDuration { get; set; } = 0.75f;
        public int ToxicMortarDamage { get; set; } = 28;
        public float ActiveWindowDuration { get; set; } = 0.35f;
        public float RecoveryDuration { get; set; } = 1.2f;
        public float Phase2AttackSpeedMultiplier { get; set; } = 1.25f;

        public static BioTitanBossConfig Default => new BioTitanBossConfig();
    }

    /// <summary>
    /// Pure C# Domain AI brain for the Giant Boss ("The Bio-Titan").
    /// Supports 5 distinct telegraphed movesets:
    /// 1. GroundSlam (AoE seismic slam)
    /// 2. ArmSweep (Wide frontal cone sweep)
    /// 3. LeapSlam (Parabolic jump onto player's locked landing zone)
    /// 4. BulldozerCharge (High-speed linear rush along telegraphed corridor)
    /// 5. ToxicMortar (Multi-pool acid barrage around player)
    /// </summary>
    public sealed class BioTitanBossBrain
    {
        private enum BossActionStage
        {
            Approach = 0,
            Telegraph = 1,
            ExecutingMove = 2,
            Recovery = 3
        }

        private readonly BioTitanBossConfig _config;
        private readonly IAiClock _clock;

        private BossActionStage _actionStage = BossActionStage.Approach;
        private float _stageTimer;
        private float _telegraphTotalDuration;
        private float _execTotalDuration;
        private float _downedTimer;
        private float _approachElapsed;
        private int _attackCycleIndex;
        private int _completedAttackCount;
        private Vector2D _leapStartPosition;

        public BioTitanBossBrain(EntityId id, BioTitanBossConfig config, IAiClock clock, Vector2D spawnPosition)
        {
            Id = id;
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            Position = spawnPosition;
            TargetLandingPosition = spawnPosition;
        }

        public EntityId Id { get; }
        public Vector2D Position { get; private set; }
        public Vector2D Velocity { get; private set; }
        public Vector2D AimDirection { get; private set; } = new Vector2D(0f, -1f);
        public Vector2D TargetLandingPosition { get; private set; }
        public float JumpArcHeight { get; private set; }
        public bool IsAirborneLeap => _actionStage == BossActionStage.ExecutingMove && CurrentAttack == BossAttackType.LeapSlam;
        public bool IsExecutingCharge => _actionStage == BossActionStage.ExecutingMove && CurrentAttack == BossAttackType.BulldozerCharge;
        public BossAnimatorState AnimatorState { get; private set; } = BossAnimatorState.Idle;
        public BossCombatPhase CurrentPhase { get; private set; } = BossCombatPhase.Phase1;
        public BossAttackType CurrentAttack { get; private set; } = BossAttackType.None;
        public float AttackSpeedMultiplier => CurrentPhase == BossCombatPhase.Phase2Enraged
            ? _config.Phase2AttackSpeedMultiplier
            : 1.0f;
        public bool IsTelegraphing { get; private set; }
        public float TelegraphRadius { get; private set; }
        public float TelegraphRemainingSeconds => IsTelegraphing ? Math.Max(0f, _stageTimer) : 0f;
        public float TelegraphProgress
        {
            get
            {
                if (!IsTelegraphing || _telegraphTotalDuration <= 0.0001f)
                {
                    return 0f;
                }

                float p = 1f - (_stageTimer / _telegraphTotalDuration);
                return p < 0f ? 0f : (p > 1f ? 1f : p);
            }
        }
        public float TelegraphSweepAngleDegrees => CurrentAttack == BossAttackType.ArmSweep ? 120f : 360f;
        public bool IsWeakPointExposed { get; private set; }
        public bool IsDowned { get; private set; }
        public bool IsDead => AnimatorState == BossAnimatorState.Death;
        public int AccumulatedWeakPointDamage { get; private set; }

        public event Action<BossAnimatorState> OnStateChanged;
        public event Action<BossCombatPhase> OnPhaseChanged;
        public event Action<BossAttackEvent> OnAttackExecuted;
        public event Action<int> OnMinionSummonRequested;

        public void SetWeakPointExposed(bool exposed)
        {
            if (IsDead)
            {
                return;
            }

            IsWeakPointExposed = exposed;
        }

        public int EvaluateIncomingDamage(int baseDamage, bool hitWeakPoint)
        {
            if (IsDead || baseDamage <= 0)
            {
                return 0;
            }

            bool effectiveWeakPoint = hitWeakPoint || IsWeakPointExposed || IsDowned;
            float mult = effectiveWeakPoint ? _config.WeakPointDamageMultiplier : _config.ArmorDamageMultiplier;
            int finalDamage = Math.Max(1, (int)Math.Round(baseDamage * mult));

            if (effectiveWeakPoint && !IsDowned)
            {
                AccumulatedWeakPointDamage += finalDamage;
                if (AccumulatedWeakPointDamage >= _config.WeakPointDownedThreshold)
                {
                    AccumulatedWeakPointDamage = 0;
                    IsDowned = true;
                    IsWeakPointExposed = true;
                    IsTelegraphing = false;
                    JumpArcHeight = 0f;
                    CurrentAttack = BossAttackType.None;
                    Velocity = Vector2D.Zero;
                    _downedTimer = _config.DownedDuration;
                    _actionStage = BossActionStage.Approach;
                    SetAnimatorState(BossAnimatorState.Idle);
                }
            }

            return finalDamage;
        }

        public void NotifyHealthChanged(int currentHealth, int maxHealth)
        {
            if (currentHealth <= 0)
            {
                NotifyDeath();
                return;
            }

            if (CurrentPhase == BossCombatPhase.Phase1 && currentHealth <= maxHealth / 2)
            {
                CurrentPhase = BossCombatPhase.Phase2Enraged;
                IsDowned = false;
                _downedTimer = 0f;
                IsWeakPointExposed = true;
                SetAnimatorState(BossAnimatorState.Enraged);
                OnPhaseChanged?.Invoke(CurrentPhase);
            }
        }

        public void NotifyDeath()
        {
            IsTelegraphing = false;
            IsDowned = false;
            IsWeakPointExposed = false;
            JumpArcHeight = 0f;
            CurrentAttack = BossAttackType.None;
            Velocity = Vector2D.Zero;
            _actionStage = BossActionStage.Approach;
            SetAnimatorState(BossAnimatorState.Death);
        }

        public void ForceStartTelegraph(BossAttackType attackType, Vector2D? aimDirection = null, Vector2D? targetPosition = null)
        {
            if (IsDead)
            {
                return;
            }

            if (aimDirection.HasValue && aimDirection.Value.SqrMagnitude > 0.0001f)
            {
                AimDirection = aimDirection.Value.Normalized;
            }

            IsDowned = false;
            _downedTimer = 0f;
            JumpArcHeight = 0f;
            Velocity = Vector2D.Zero;
            IsTelegraphing = true;
            IsWeakPointExposed = true;
            _actionStage = BossActionStage.Telegraph;

            TargetLandingPosition = targetPosition ?? new Vector2D(
                Position.X + AimDirection.X * 5.0f,
                Position.Y + AimDirection.Y * 5.0f);
            _leapStartPosition = Position;

            switch (attackType)
            {
                case BossAttackType.ArmSweep:
                    CurrentAttack = BossAttackType.ArmSweep;
                    TelegraphRadius = _config.ArmSweepRange;
                    _telegraphTotalDuration = _config.ArmSweepTelegraphDuration / AttackSpeedMultiplier;
                    _stageTimer = _telegraphTotalDuration;
                    SetAnimatorState(BossAnimatorState.Sweep);
                    break;

                case BossAttackType.LeapSlam:
                    CurrentAttack = BossAttackType.LeapSlam;
                    TelegraphRadius = _config.LeapSlamRadius;
                    _telegraphTotalDuration = _config.LeapSlamTelegraphDuration / AttackSpeedMultiplier;
                    _stageTimer = _telegraphTotalDuration;
                    SetAnimatorState(BossAnimatorState.Slam);
                    break;

                case BossAttackType.BulldozerCharge:
                    CurrentAttack = BossAttackType.BulldozerCharge;
                    TelegraphRadius = _config.ArmSweepRange * 1.4f;
                    _telegraphTotalDuration = _config.BulldozerChargeTelegraphDuration / AttackSpeedMultiplier;
                    _stageTimer = _telegraphTotalDuration;
                    SetAnimatorState(BossAnimatorState.Sweep);
                    break;

                case BossAttackType.ToxicMortar:
                    CurrentAttack = BossAttackType.ToxicMortar;
                    TelegraphRadius = _config.GroundSlamRadius;
                    _telegraphTotalDuration = _config.ToxicMortarTelegraphDuration / AttackSpeedMultiplier;
                    _stageTimer = _telegraphTotalDuration;
                    SetAnimatorState(BossAnimatorState.Enraged);
                    break;

                default:
                    CurrentAttack = BossAttackType.GroundSlam;
                    TelegraphRadius = _config.GroundSlamRadius;
                    _telegraphTotalDuration = _config.GroundSlamTelegraphDuration / AttackSpeedMultiplier;
                    _stageTimer = _telegraphTotalDuration;
                    SetAnimatorState(BossAnimatorState.Slam);
                    break;
            }
        }

        public string FormatBossHudStatusLabel(int currentHealth, int maxHealth)
        {
            if (IsDead || currentHealth <= 0)
            {
                return "THE BIO-TITAN — DEFEATED";
            }

            if (IsDowned)
            {
                return "THE BIO-TITAN [DOWNED | WEAKPOINT EXPOSED x2.5]";
            }

            string phaseLabel = CurrentPhase == BossCombatPhase.Phase2Enraged ? "PHASE 2: ENRAGED" : "PHASE 1";
            string moveLabel = CurrentAttack != BossAttackType.None ? $" | {CurrentAttack.ToString().ToUpperInvariant()}" : string.Empty;
            string weakLabel = IsWeakPointExposed ? " | WEAKPOINT EXPOSED x2.5" : string.Empty;
            return $"THE BIO-TITAN [{phaseLabel}{moveLabel}{weakLabel}]";
        }

        public void Tick(Vector2D playerPosition, EntityId playerId)
        {
            if (IsDead)
            {
                Velocity = Vector2D.Zero;
                return;
            }

            if (IsDowned)
            {
                _downedTimer -= _clock.DeltaTime;
                Velocity = Vector2D.Zero;
                if (_downedTimer <= 0f)
                {
                    _downedTimer = 0f;
                    IsDowned = false;
                    IsWeakPointExposed = false;
                    _actionStage = BossActionStage.Approach;
                }

                return;
            }

            Vector2D toPlayer = new Vector2D(playerPosition.X - Position.X, playerPosition.Y - Position.Y);
            float dist = toPlayer.Magnitude;
            Vector2D dir = toPlayer.Normalized;
            if (toPlayer.SqrMagnitude > 0.0001f && _actionStage == BossActionStage.Approach)
            {
                AimDirection = dir;
            }

            switch (_actionStage)
            {
                case BossActionStage.Approach:
                    _approachElapsed += _clock.DeltaTime;

                    // Trigger ranged LeapSlam / BulldozerCharge / ToxicMortar if chasing from far away
                    if (dist > _config.ArmSweepRange && _approachElapsed >= 1.65f)
                    {
                        _approachElapsed = 0f;
                        int farMove = _attackCycleIndex % 3;
                        BossAttackType chosenFar = farMove == 0
                            ? BossAttackType.LeapSlam
                            : (farMove == 1 ? BossAttackType.BulldozerCharge : BossAttackType.ToxicMortar);
                        ForceStartTelegraph(chosenFar, dir, playerPosition);
                        break;
                    }

                    if (dist > _config.ArmSweepRange)
                    {
                        float speed = _config.MoveSpeed * AttackSpeedMultiplier;
                        Velocity = new Vector2D(dir.X * speed, dir.Y * speed);
                        Position = new Vector2D(
                            Position.X + (Velocity.X * _clock.DeltaTime),
                            Position.Y + (Velocity.Y * _clock.DeltaTime));
                        IsTelegraphing = false;
                        CurrentAttack = BossAttackType.None;
                        if (AnimatorState != BossAnimatorState.Idle && AnimatorState != BossAnimatorState.Enraged)
                        {
                            SetAnimatorState(BossAnimatorState.Idle);
                        }
                    }
                    else
                    {
                        _approachElapsed = 0f;
                        BossAttackType nextMove;
                        if (_attackCycleIndex < 2)
                        {
                            // First 2 close-range cycles stay GroundSlam -> ArmSweep for deterministic unit tests
                            nextMove = (_attackCycleIndex % 2 == 0) ? BossAttackType.GroundSlam : BossAttackType.ArmSweep;
                        }
                        else
                        {
                            int mod = _attackCycleIndex % 5;
                            nextMove = mod == 0 ? BossAttackType.GroundSlam
                                : (mod == 1 ? BossAttackType.ArmSweep
                                : (mod == 2 ? BossAttackType.LeapSlam
                                : (mod == 3 ? BossAttackType.BulldozerCharge : BossAttackType.ToxicMortar)));
                        }

                        ForceStartTelegraph(nextMove, dir, playerPosition);
                    }
                    break;

                case BossActionStage.Telegraph:
                    Velocity = Vector2D.Zero;
                    _stageTimer -= _clock.DeltaTime;
                    if (_stageTimer <= 0f)
                    {
                        IsTelegraphing = false;

                        if (CurrentAttack == BossAttackType.LeapSlam)
                        {
                            _actionStage = BossActionStage.ExecutingMove;
                            _execTotalDuration = Math.Max(0.15f, _config.LeapSlamFlightDuration / AttackSpeedMultiplier);
                            _stageTimer = _execTotalDuration;
                            _leapStartPosition = Position;
                            break;
                        }

                        if (CurrentAttack == BossAttackType.BulldozerCharge)
                        {
                            _actionStage = BossActionStage.ExecutingMove;
                            _execTotalDuration = Math.Max(0.15f, _config.BulldozerChargeDuration / AttackSpeedMultiplier);
                            _stageTimer = _execTotalDuration;
                            break;
                        }

                        int attackDamage = CurrentAttack == BossAttackType.GroundSlam
                            ? _config.GroundSlamDamage
                            : (CurrentAttack == BossAttackType.ArmSweep ? _config.ArmSweepDamage : _config.ToxicMortarDamage);

                        if (CurrentAttack == BossAttackType.ToxicMortar || dist <= TelegraphRadius + 0.5f)
                        {
                            OnAttackExecuted?.Invoke(new BossAttackEvent(
                                Id,
                                playerId,
                                CurrentAttack,
                                attackDamage,
                                TelegraphRadius,
                                CurrentAttack == BossAttackType.ToxicMortar ? playerPosition : Position,
                                AimDirection));
                        }

                        CompleteAttackCycle();
                    }
                    break;

                case BossActionStage.ExecutingMove:
                    _stageTimer -= _clock.DeltaTime;
                    if (CurrentAttack == BossAttackType.LeapSlam)
                    {
                        float t = 1f - Math.Max(0f, _stageTimer / Math.Max(0.001f, _execTotalDuration));
                        Position = new Vector2D(
                            _leapStartPosition.X + (TargetLandingPosition.X - _leapStartPosition.X) * t,
                            _leapStartPosition.Y + (TargetLandingPosition.Y - _leapStartPosition.Y) * t);
                        JumpArcHeight = (float)Math.Sin(t * Math.PI) * 3.8f;
                        Velocity = Vector2D.Zero;

                        if (_stageTimer <= 0f)
                        {
                            Position = TargetLandingPosition;
                            JumpArcHeight = 0f;
                            float landDist = new Vector2D(playerPosition.X - Position.X, playerPosition.Y - Position.Y).Magnitude;
                            if (landDist <= _config.LeapSlamRadius + 0.5f)
                            {
                                OnAttackExecuted?.Invoke(new BossAttackEvent(
                                    Id,
                                    playerId,
                                    BossAttackType.LeapSlam,
                                    _config.LeapSlamDamage,
                                    _config.LeapSlamRadius,
                                    Position,
                                    AimDirection));
                            }

                            CompleteAttackCycle();
                        }
                    }
                    else if (CurrentAttack == BossAttackType.BulldozerCharge)
                    {
                        float cSpeed = _config.BulldozerChargeSpeed * AttackSpeedMultiplier;
                        Velocity = new Vector2D(AimDirection.X * cSpeed, AimDirection.Y * cSpeed);
                        Position = new Vector2D(
                            Position.X + Velocity.X * _clock.DeltaTime,
                            Position.Y + Velocity.Y * _clock.DeltaTime);

                        if (dist <= 2.2f)
                        {
                            OnAttackExecuted?.Invoke(new BossAttackEvent(
                                Id,
                                playerId,
                                BossAttackType.BulldozerCharge,
                                _config.BulldozerChargeDamage,
                                2.2f,
                                Position,
                                AimDirection));
                            _stageTimer = 0f;
                        }

                        if (_stageTimer <= 0f)
                        {
                            Velocity = Vector2D.Zero;
                            CompleteAttackCycle();
                        }
                    }
                    break;

                case BossActionStage.Recovery:
                    Velocity = Vector2D.Zero;
                    JumpArcHeight = 0f;
                    _stageTimer -= _clock.DeltaTime;
                    if (_stageTimer <= 0f)
                    {
                        _actionStage = BossActionStage.Approach;
                        IsWeakPointExposed = false;
                        CurrentAttack = BossAttackType.None;
                        SetAnimatorState(BossAnimatorState.Idle);
                    }
                    break;
            }
        }

        private void CompleteAttackCycle()
        {
            _completedAttackCount++;
            _attackCycleIndex++;
            if (_completedAttackCount % 2 == 0)
            {
                OnMinionSummonRequested?.Invoke(2);
            }

            _actionStage = BossActionStage.Recovery;
            _stageTimer = _config.RecoveryDuration / AttackSpeedMultiplier;
            IsWeakPointExposed = true;
        }

        private void SetAnimatorState(BossAnimatorState newState)
        {
            if (AnimatorState == newState)
            {
                return;
            }

            AnimatorState = newState;
            OnStateChanged?.Invoke(newState);
        }
    }
}
