using System;
using GameZombie.Domain.Input;

namespace GameZombie.Domain.Player
{
    public enum PlayerActionState
    {
        Exploring,
        Aiming,
        Shooting,
        Dodging,
        Interacting,
        Hurt,
        Dead
    }

    public sealed class PlayerMotorConfig
    {
        public float BaseMoveSpeed { get; set; } = 4.0f;
        public float AimMoveSpeedMultiplier { get; set; } = 0.65f;
        public float DodgeSpeed { get; set; } = 8.5f;
        public float DodgeDuration { get; set; } = 0.35f;
        public float DodgeCooldown { get; set; } = 0.75f;
        public float MaxStamina { get; set; } = 100f;
        public float DodgeStaminaCost { get; set; } = 35f;
        public float MeleePushStaminaCost { get; set; } = 20f;
        public float MeleePushCooldown { get; set; } = 0.75f;
        public float StaminaRegenPerSecond { get; set; } = 26f;
        public float StaminaRegenDelay { get; set; } = 0.45f;
        public float ExhaustedMoveSpeedMultiplier { get; set; } = 0.80f;
    }

    public interface IPlayerClock
    {
        float Now { get; }
        float DeltaTime { get; }
    }

    public sealed class PlayerMotor
    {
        private readonly PlayerMotorConfig _config;
        private readonly IPlayerClock _clock;

        public Vector2D Position { get; private set; }
        public Vector2D FacingDirection { get; private set; } = new Vector2D(1f, 0f);
        public Vector2D Velocity { get; private set; }
        public PlayerActionState CurrentState { get; private set; } = PlayerActionState.Exploring;

        public float MaxStamina => _config.MaxStamina;
        public float CurrentStamina { get; private set; }
        public float MoveSpeedMultiplier { get; set; } = 1.0f;
        public float DodgeStaminaCostMultiplier { get; set; } = 1.0f;
        public float StaminaRegenMultiplier { get; set; } = 1.0f;
        public bool IsExhausted => CurrentStamina < 5f;
        public float EffectiveDodgeStaminaCost => Math.Max(1f, _config.DodgeStaminaCost * DodgeStaminaCostMultiplier);
        public float EffectiveMeleePushStaminaCost => Math.Max(1f, _config.MeleePushStaminaCost * DodgeStaminaCostMultiplier);

        public bool CanMeleePush => CurrentState != PlayerActionState.Dead &&
                                    CurrentState != PlayerActionState.Hurt &&
                                    CurrentState != PlayerActionState.Dodging &&
                                    CurrentStamina >= EffectiveMeleePushStaminaCost &&
                                    (_clock.Now - _lastMeleePushTime >= _config.MeleePushCooldown);

        private float _dodgeTimer;
        private float _lastDodgeEndTime = -100f;
        private float _lastMeleePushTime = -100f;
        private Vector2D _dodgeDirection;
        private float _hurtTimer = 0f;
        private float _staminaRegenDelayTimer = 0f;
        private const float MaxHurtDuration = 0.15f;

        public event Action OnDodgeStarted;
        public event Action OnDodgeCompleted;
        public event Action OnMeleePushStarted;
        public event Action<PlayerActionState> OnStateChanged;

        public PlayerMotor(PlayerMotorConfig config, IPlayerClock clock, Vector2D startPosition)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            Position = startPosition;
            CurrentStamina = Math.Max(1f, _config.MaxStamina);
        }

        public bool CanDodge => CurrentState != PlayerActionState.Dead &&
                                CurrentState != PlayerActionState.Hurt &&
                                CurrentState != PlayerActionState.Dodging &&
                                CurrentStamina >= EffectiveDodgeStaminaCost &&
                                (_clock.Now - _lastDodgeEndTime >= _config.DodgeCooldown);

        public bool TryStartDodge(Vector2D inputDirection)
        {
            if (!CanDodge) return false;

            CurrentStamina = Math.Max(0f, CurrentStamina - EffectiveDodgeStaminaCost);
            _staminaRegenDelayTimer = _config.StaminaRegenDelay;

            _dodgeDirection = inputDirection.SqrMagnitude > 0.01f ? inputDirection.Normalized : FacingDirection;
            _dodgeTimer = _config.DodgeDuration;
            Velocity = new Vector2D(_dodgeDirection.X * _config.DodgeSpeed, _dodgeDirection.Y * _config.DodgeSpeed);
            SetState(PlayerActionState.Dodging);
            OnDodgeStarted?.Invoke();
            return true;
        }

        public bool TryStartMeleePush()
        {
            if (!CanMeleePush) return false;

            CurrentStamina = Math.Max(0f, CurrentStamina - EffectiveMeleePushStaminaCost);
            _staminaRegenDelayTimer = _config.StaminaRegenDelay;
            _lastMeleePushTime = _clock.Now;
            OnMeleePushStarted?.Invoke();
            return true;
        }

        public bool TryConsumeActionStamina(float amount)
        {
            if (amount <= 0f)
            {
                return true;
            }

            bool hadEnough = CurrentStamina >= amount;
            CurrentStamina = Math.Max(0f, CurrentStamina - amount);
            _staminaRegenDelayTimer = _config.StaminaRegenDelay;
            return hadEnough;
        }

        public void RestoreStamina(float amount)
        {
            if (amount <= 0f) return;
            CurrentStamina = Math.Min(_config.MaxStamina, CurrentStamina + amount);
        }

        public void NotifyHurt()
        {
            if (CurrentState == PlayerActionState.Dead) return;
            Velocity = Vector2D.Zero;
            _hurtTimer = MaxHurtDuration;
            SetState(PlayerActionState.Hurt);
        }

        public void NotifyHurtRecovered()
        {
            if (CurrentState == PlayerActionState.Hurt)
            {
                _hurtTimer = 0f;
                SetState(PlayerActionState.Exploring);
            }
        }

        public void NotifyDeath()
        {
            Velocity = Vector2D.Zero;
            SetState(PlayerActionState.Dead);
        }

        public void Tick(GameplayInputFrame input)
        {
            if (CurrentState == PlayerActionState.Dead)
            {
                Velocity = Vector2D.Zero;
                return;
            }

            // Update facing direction from aim, or movement if aim is zero
            if (input.AimDirection.SqrMagnitude > 0.01f)
            {
                FacingDirection = input.AimDirection.Normalized;
            }
            else if (input.MoveDirection.SqrMagnitude > 0.01f)
            {
                FacingDirection = input.MoveDirection.Normalized;
            }

            if (CurrentState == PlayerActionState.Dodging)
            {
                _dodgeTimer -= _clock.DeltaTime;
                Velocity = new Vector2D(_dodgeDirection.X * _config.DodgeSpeed, _dodgeDirection.Y * _config.DodgeSpeed);
                Position = new Vector2D(Position.X + (Velocity.X * _clock.DeltaTime), Position.Y + (Velocity.Y * _clock.DeltaTime));

                if (_dodgeTimer <= 0f)
                {
                    _lastDodgeEndTime = _clock.Now;
                    SetState(PlayerActionState.Exploring);
                    OnDodgeCompleted?.Invoke();
                }
                return;
            }

            if (CurrentState == PlayerActionState.Hurt)
            {
                _hurtTimer -= _clock.DeltaTime;
                if (_hurtTimer <= 0f)
                {
                    _hurtTimer = 0f;
                    SetState(PlayerActionState.Exploring);
                }
                else
                {
                    Velocity = Vector2D.Zero;
                    return;
                }
            }

            // Process Dodge Request
            if (input.DodgePressed && TryStartDodge(input.MoveDirection))
            {
                _dodgeTimer -= _clock.DeltaTime;
                Position = new Vector2D(Position.X + (Velocity.X * _clock.DeltaTime), Position.Y + (Velocity.Y * _clock.DeltaTime));
                if (_dodgeTimer <= 0f)
                {
                    Velocity = Vector2D.Zero;
                    _lastDodgeEndTime = _clock.Now;
                    SetState(PlayerActionState.Exploring);
                    OnDodgeCompleted?.Invoke();
                }
                return;
            }

            // Stamina Regeneration when not dodging
            if (_staminaRegenDelayTimer > 0f)
            {
                _staminaRegenDelayTimer = Math.Max(0f, _staminaRegenDelayTimer - _clock.DeltaTime);
            }
            else if (CurrentStamina < _config.MaxStamina)
            {
                float idleBonus = input.MoveDirection.SqrMagnitude < 0.01f ? 1.25f : 1.0f;
                float regen = _config.StaminaRegenPerSecond * StaminaRegenMultiplier * idleBonus * _clock.DeltaTime;
                CurrentStamina = Math.Min(_config.MaxStamina, CurrentStamina + regen);
            }

            // Regular Movement
            float speed = _config.BaseMoveSpeed * MoveSpeedMultiplier;
            if (IsExhausted)
            {
                speed *= _config.ExhaustedMoveSpeedMultiplier;
            }

            if (input.AimDirection.SqrMagnitude > 0.01f)
            {
                speed *= _config.AimMoveSpeedMultiplier;
                SetState(input.FireHeld ? PlayerActionState.Shooting : PlayerActionState.Aiming);
            }
            else
            {
                SetState(PlayerActionState.Exploring);
            }

            Vector2D moveDir = input.MoveDirection;
            Velocity = new Vector2D(moveDir.X * speed, moveDir.Y * speed);
            Position = new Vector2D(Position.X + (Velocity.X * _clock.DeltaTime), Position.Y + (Velocity.Y * _clock.DeltaTime));
        }

        private void SetState(PlayerActionState newState)
        {
            if (CurrentState == newState) return;
            CurrentState = newState;
            OnStateChanged?.Invoke(newState);
        }
    }
}
