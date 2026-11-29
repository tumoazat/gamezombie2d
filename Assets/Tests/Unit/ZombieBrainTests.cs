using NUnit.Framework;
using GameZombie.Domain.AI;
using GameZombie.Domain.Health;
using GameZombie.Domain.Input;

namespace GameZombie.Tests.Unit
{
    [TestFixture]
    public sealed class ZombieBrainTests
    {
        private static readonly EntityId Zombie1 = new EntityId("zombie.01");
        private static readonly EntityId Zombie2 = new EntityId("zombie.02");
        private static readonly EntityId Zombie3 = new EntityId("zombie.03");
        private static readonly EntityId PlayerId = new EntityId("player");

        private AttackTokenBucket _tokenBucket;
        private ManualAiClock _clock;
        private ZombieBrain _brain;

        [SetUp]
        public void SetUp()
        {
            _tokenBucket = new AttackTokenBucket();
            _clock = new ManualAiClock { Now = 0f, DeltaTime = 0.1f };
            _brain = new ZombieBrain(Zombie1, ZombieRoleConfig.Shambler, _tokenBucket, _clock, Vector2D.Zero);
        }

        [Test]
        public void AttackTokenBucket_EnforcesMaxConcurrentTokensAndRunnerLimit()
        {
            // Max 2 tokens total
            Assert.That(_tokenBucket.TryAcquireToken(Zombie1, ZombieType.Shambler), Is.True);
            Assert.That(_tokenBucket.TryAcquireToken(Zombie2, ZombieType.Runner), Is.True);

            // Third token request rejected
            Assert.That(_tokenBucket.TryAcquireToken(Zombie3, ZombieType.Shambler), Is.False);

            // Releasing one token allows new acquisition
            _tokenBucket.ReleaseToken(Zombie1);
            Assert.That(_tokenBucket.TryAcquireToken(Zombie3, ZombieType.Shambler), Is.True);
        }

        [Test]
        public void ZombieBrain_TransitionsFromIdleToAlertToChase()
        {
            // Player visible 5m away -> enters Alert
            _brain.Tick(new Vector2D(5f, 0f), playerVisible: true, PlayerId);
            Assert.That(_brain.CurrentState, Is.EqualTo(ZombieBehaviorState.Alert));

            // Wait 0.3s alert duration
            _clock.Now = 0.4f;
            _clock.DeltaTime = 0.35f;
            _brain.Tick(new Vector2D(5f, 0f), playerVisible: true, PlayerId);
            Assert.That(_brain.CurrentState, Is.EqualTo(ZombieBehaviorState.Chase));
            Assert.That(_brain.Velocity.X, Is.GreaterThan(0f));
        }

        [Test]
        public void Stagger_InterruptsActionAndReleasesAttackToken()
        {
            // Force brain into telegraphing
            _tokenBucket.TryAcquireToken(Zombie1, ZombieType.Shambler);
            _brain.ApplyStagger(15f); // Exceeds 10f threshold for Shambler

            Assert.That(_brain.CurrentState, Is.EqualTo(ZombieBehaviorState.Stagger));
            Assert.That(_tokenBucket.HasToken(Zombie1), Is.False);
            Assert.That(_brain.Velocity, Is.EqualTo(Vector2D.Zero));
        }

        private sealed class ManualAiClock : IAiClock
        {
            public float Now { get; set; }
            public float DeltaTime { get; set; }
        }
    }
}
