using NUnit.Framework;
using GameZombie.Domain.Events;
using GameZombie.Domain.Input;
using GameZombie.Domain.Player;

namespace GameZombie.Tests.Unit
{
    public sealed class FoundationTests
    {
        // ---------------- EventBus Tests ----------------
        [Test]
        public void EventBus_PublishesTypedEventToSubscribers()
        {
            EventBus bus = new EventBus();
            int receivedCount = 0;
            string payload = null;

            using (bus.Subscribe<TestEvent>(e =>
            {
                receivedCount++;
                payload = e.Message;
            }))
            {
                bus.Publish(new TestEvent("Zombies approaching!"));
            }

            Assert.That(receivedCount, Is.EqualTo(1));
            Assert.That(payload, Is.EqualTo("Zombies approaching!"));

            // After dispose, should not receive further events
            bus.Publish(new TestEvent("Second wave"));
            Assert.That(receivedCount, Is.EqualTo(1));
        }

        // ---------------- InputGateway Tests ----------------
        [Test]
        public void InputGateway_ReturnsEmptyFrameWhenLockedOrDisconnected()
        {
            MockInputSource source = new MockInputSource();
            InputGateway gateway = new InputGateway(source);

            source.NextFrame = new GameplayInputFrame(
                new Vector2D(1f, 0f),
                new Vector2D(0f, 1f),
                true, false, false, false, false, 1, InputDeviceType.KeyboardMouse);

            GameplayInputFrame read = gateway.ReadFrame();
            Assert.That(read.MoveDirection.X, Is.EqualTo(1f));
            Assert.That(read.FirePressed, Is.True);

            // Lock Input
            gateway.SetInputLocked(true);
            Assert.That(gateway.ReadFrame().MoveDirection, Is.EqualTo(Vector2D.Zero));
            Assert.That(gateway.ReadFrame().FirePressed, Is.False);

            // Unlock but Disconnect
            gateway.SetInputLocked(false);
            source.IsConnected = false;
            Assert.That(gateway.ReadFrame().MoveDirection, Is.EqualTo(Vector2D.Zero));
        }

        // ---------------- PlayerMotor Tests ----------------
        [Test]
        public void PlayerMotor_MovesAtBaseSpeed_WhenExploring()
        {
            ManualPlayerClock clock = new ManualPlayerClock { Now = 0f, DeltaTime = 0.1f };
            PlayerMotorConfig config = new PlayerMotorConfig { BaseMoveSpeed = 5.0f };
            PlayerMotor motor = new PlayerMotor(config, clock, Vector2D.Zero);

            GameplayInputFrame frame = new GameplayInputFrame(
                new Vector2D(1f, 0f),
                Vector2D.Zero,
                false, false, false, false, false, 0, InputDeviceType.KeyboardMouse);

            motor.Tick(frame);

            Assert.That(motor.CurrentState, Is.EqualTo(PlayerActionState.Exploring));
            Assert.That(motor.Position.X, Is.EqualTo(0.5f).Within(0.001f));
            Assert.That(motor.FacingDirection.X, Is.EqualTo(1f).Within(0.001f));
        }

        [Test]
        public void PlayerMotor_ExecutesDodge_WithCooldownAndStateChange()
        {
            ManualPlayerClock clock = new ManualPlayerClock { Now = 0f, DeltaTime = 0.1f };
            PlayerMotorConfig config = new PlayerMotorConfig
            {
                BaseMoveSpeed = 4.0f,
                DodgeSpeed = 10.0f,
                DodgeDuration = 0.2f,
                DodgeCooldown = 0.5f
            };
            PlayerMotor motor = new PlayerMotor(config, clock, Vector2D.Zero);

            GameplayInputFrame dodgeFrame = new GameplayInputFrame(
                new Vector2D(1f, 0f),
                Vector2D.Zero,
                false, false, true, false, false, 0, InputDeviceType.KeyboardMouse);

            motor.Tick(dodgeFrame);

            Assert.That(motor.CurrentState, Is.EqualTo(PlayerActionState.Dodging));
            Assert.That(motor.Position.X, Is.EqualTo(1.0f).Within(0.001f)); // 10 * 0.1

            // Advance 0.1s to finish dodge
            clock.Now = 0.2f;
            motor.Tick(GameplayInputFrame.Empty);

            Assert.That(motor.CurrentState, Is.EqualTo(PlayerActionState.Exploring));
            Assert.That(motor.Position.X, Is.EqualTo(2.0f).Within(0.001f));

            // Try to dodge again immediately during cooldown -> should fail
            bool dodgedAgain = motor.TryStartDodge(new Vector2D(1f, 0f));
            Assert.That(dodgedAgain, Is.False);

            // Advance past cooldown
            clock.Now = 0.8f;
            Assert.That(motor.CanDodge, Is.True);
        }

        private readonly struct TestEvent
        {
            public TestEvent(string message) => Message = message;
            public string Message { get; }
        }

        private sealed class MockInputSource : IInputSource
        {
            public GameplayInputFrame NextFrame { get; set; } = GameplayInputFrame.Empty;
            public bool IsConnected { get; set; } = true;

            public GameplayInputFrame Poll() => NextFrame;
        }

        private sealed class ManualPlayerClock : IPlayerClock
        {
            public float Now { get; set; }
            public float DeltaTime { get; set; }
        }
    }
}
