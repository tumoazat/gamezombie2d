using System;

namespace GameZombie.Domain.Input
{
    public readonly struct Vector2D : IEquatable<Vector2D>
    {
        public static readonly Vector2D Zero = new Vector2D(0f, 0f);

        public Vector2D(float x, float y)
        {
            X = x;
            Y = y;
        }

        public float X { get; }
        public float Y { get; }

        public float SqrMagnitude => (X * X) + (Y * Y);
        public float Magnitude => (float)Math.Sqrt(SqrMagnitude);

        public Vector2D Normalized
        {
            get
            {
                float mag = Magnitude;
                if (mag > 0.0001f)
                {
                    return new Vector2D(X / mag, Y / mag);
                }
                return Zero;
            }
        }

        public bool Equals(Vector2D other) => Math.Abs(X - other.X) < 0.0001f && Math.Abs(Y - other.Y) < 0.0001f;
        public override bool Equals(object obj) => obj is Vector2D other && Equals(other);
        public override int GetHashCode() => (X.GetHashCode() * 397) ^ Y.GetHashCode();
        public override string ToString() => $"({X:F2}, {Y:F2})";

        public static bool operator ==(Vector2D left, Vector2D right) => left.Equals(right);
        public static bool operator !=(Vector2D left, Vector2D right) => !left.Equals(right);
    }

    public enum InputDeviceType
    {
        KeyboardMouse,
        Gamepad,
        Touch
    }

    public readonly struct GameplayInputFrame
    {
        public GameplayInputFrame(
            Vector2D moveDirection,
            Vector2D aimDirection,
            bool firePressed,
            bool fireHeld,
            bool dodgePressed,
            bool reloadPressed,
            bool interactPressed,
            int quickSlotSelect,
            InputDeviceType activeDevice,
            bool healPressed = false,
            bool craftPressed = false,
            bool meleePushPressed = false)
        {
            MoveDirection = moveDirection.Magnitude > 1f ? moveDirection.Normalized : moveDirection;
            AimDirection = aimDirection.Magnitude > 1f ? aimDirection.Normalized : aimDirection;
            FirePressed = firePressed;
            FireHeld = fireHeld;
            DodgePressed = dodgePressed;
            ReloadPressed = reloadPressed;
            InteractPressed = interactPressed;
            QuickSlotSelect = quickSlotSelect;
            ActiveDevice = activeDevice;
            HealPressed = healPressed;
            CraftPressed = craftPressed;
            MeleePushPressed = meleePushPressed;
        }

        public Vector2D MoveDirection { get; }
        public Vector2D AimDirection { get; }
        public bool FirePressed { get; }
        public bool FireHeld { get; }
        public bool DodgePressed { get; }
        public bool ReloadPressed { get; }
        public bool InteractPressed { get; }
        public int QuickSlotSelect { get; }
        public InputDeviceType ActiveDevice { get; }
        public bool HealPressed { get; }
        public bool CraftPressed { get; }
        public bool MeleePushPressed { get; }

        public static readonly GameplayInputFrame Empty = new GameplayInputFrame(
            Vector2D.Zero,
            Vector2D.Zero,
            false,
            false,
            false,
            false,
            false,
            0,
            InputDeviceType.KeyboardMouse);
    }

    public interface IInputSource
    {
        GameplayInputFrame Poll();
        bool IsConnected { get; }
    }

    public interface IInputGateway
    {
        GameplayInputFrame ReadFrame();
        void SetInputLocked(bool locked);
        bool IsLocked { get; }
    }

    public sealed class InputGateway : IInputGateway
    {
        private readonly IInputSource _source;
        private bool _isLocked;

        public InputGateway(IInputSource source)
        {
            _source = source ?? throw new ArgumentNullException(nameof(source));
        }

        public bool IsLocked => _isLocked;

        public void SetInputLocked(bool locked)
        {
            _isLocked = locked;
        }

        public GameplayInputFrame ReadFrame()
        {
            if (_isLocked || !_source.IsConnected)
            {
                return GameplayInputFrame.Empty;
            }

            return _source.Poll();
        }
    }
}
