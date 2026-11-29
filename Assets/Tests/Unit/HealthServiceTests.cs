using NUnit.Framework;
using GameZombie.Domain.Health;

namespace GameZombie.Tests.Unit
{
    public sealed class HealthServiceTests
    {
        private static readonly EntityId Player = new EntityId("player");
        private static readonly EntityId Zombie = new EntityId("zombie");
        private static readonly EntityId TestWeapon = new EntityId("weapon.pistol");

        private ManualHealthClock _clock;
        private HealthService _service;

        [SetUp]
        public void SetUp()
        {
            _clock = new ManualHealthClock();
            _service = new HealthService(_clock);
            Assert.That(_service.Register(Player, 100), Is.True);
            Assert.That(_service.Register(Zombie, 30), Is.True);
        }

        [Test]
        public void ApplyDamage_ReducesHealthAndPublishesEvent()
        {
            int events = 0;
            _service.DamageApplied += _ => events++;

            DamageResult result = _service.ApplyDamage(Damage(25, "hit-001", Player));

            Assert.That(result.Accepted, Is.True);
            Assert.That(result.AmountApplied, Is.EqualTo(25));
            Assert.That(_service.Read(Player).CurrentHealth, Is.EqualTo(75));
            Assert.That(events, Is.EqualTo(1));
        }

        [Test]
        public void ApplyDamage_ClampsAtZeroAndPublishesDeathOnce()
        {
            int deaths = 0;
            _service.EntityDied += _ => deaths++;

            DamageResult result = _service.ApplyDamage(Damage(999, "hit-lethal", Zombie));
            DamageResult second = _service.ApplyDamage(Damage(1, "hit-after-death", Zombie));

            Assert.That(result.Killed, Is.True);
            Assert.That(_service.Read(Zombie).CurrentHealth, Is.Zero);
            Assert.That(_service.Read(Zombie).State, Is.EqualTo(HealthState.Dead));
            Assert.That(second.RejectionReason, Is.EqualTo(DamageRejectionReason.Dead));
            Assert.That(deaths, Is.EqualTo(1));
        }

        [Test]
        public void ApplyDamage_RejectsDuplicateHitIdWithoutMutation()
        {
            DamageRequest request = Damage(10, "same-hit", Player);

            DamageResult first = _service.ApplyDamage(request);
            DamageResult duplicate = _service.ApplyDamage(request);

            Assert.That(first.Accepted, Is.True);
            Assert.That(duplicate.RejectionReason, Is.EqualTo(DamageRejectionReason.DuplicateHit));
            Assert.That(_service.Read(Player).CurrentHealth, Is.EqualTo(90));
        }

        [Test]
        public void ApplyDamage_RejectsDamageDuringImmunity()
        {
            Assert.That(_service.TryBeginImmunity(Player, new ImmunityRequest(0.5f, ImmunityReason.Dodge)), Is.True);

            DamageResult result = _service.ApplyDamage(Damage(10, "immune-hit", Player));

            Assert.That(result.RejectionReason, Is.EqualTo(DamageRejectionReason.Immune));
            Assert.That(_service.Read(Player).CurrentHealth, Is.EqualTo(100));
        }

        [Test]
        public void TryHeal_ClampsToMaxHealth()
        {
            _service.ApplyDamage(Damage(30, "damage-before-heal", Player));

            HealResult result = _service.TryHeal(new HealRequest(new EntityId("medkit"), Player, 999));

            Assert.That(result.Accepted, Is.True);
            Assert.That(result.AmountApplied, Is.EqualTo(30));
            Assert.That(_service.Read(Player).CurrentHealth, Is.EqualTo(100));
        }

        [Test]
        public void TryHeal_RejectsDeadEntity()
        {
            _service.ApplyDamage(Damage(999, "lethal-before-heal", Player));

            HealResult result = _service.TryHeal(new HealRequest(new EntityId("medkit"), Player, 25));

            Assert.That(result.Accepted, Is.False);
            Assert.That(result.RejectionReason, Is.EqualTo(DamageRejectionReason.Dead));
            Assert.That(_service.Read(Player).CurrentHealth, Is.Zero);
        }

        private static DamageRequest Damage(int amount, string hitId, EntityId target)
        {
            return new DamageRequest(
                new HitId(hitId),
                TestWeapon,
                target,
                amount,
                0f,
                DamageCause.Bullet,
                true);
        }

        private sealed class ManualHealthClock : IHealthClock
        {
            public float Now { get; set; }
        }
    }
}
