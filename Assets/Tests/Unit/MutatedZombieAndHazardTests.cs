using NUnit.Framework;
using GameZombie.Domain.AI;
using GameZombie.Domain.Environment;
using GameZombie.Domain.Events;
using GameZombie.Domain.Health;
using GameZombie.Domain.Input;

namespace GameZombie.Tests.Unit
{
    [TestFixture]
    public sealed class MutatedZombieAndHazardTests
    {
        private static readonly EntityId PlayerId = new EntityId("player");
        private static readonly EntityId SpitterId = new EntityId("zombie.acid_spitter.01");

        private ManualClock _clock;
        private HealthService _healthService;
        private EventBus _eventBus;

        [SetUp]
        public void SetUp()
        {
            _clock = new ManualClock { Now = 0f, DeltaTime = 0.1f };
            _healthService = new HealthService(_clock);
            _eventBus = new EventBus();
            _healthService.Register(PlayerId, 100);
        }

        [Test]
        public void ZombieRoleConfig_ForType_ReturnsExpectedStatsForAcidSpitterAndArmoredJuggernaut()
        {
            ZombieRoleConfig spitter = ZombieRoleConfig.ForType(ZombieType.AcidSpitter);
            Assert.That(spitter.Type, Is.EqualTo(ZombieType.AcidSpitter));
            Assert.That(spitter.MaxHealth, Is.EqualTo(45));
            Assert.That(spitter.AttackRange, Is.EqualTo(5.5f).Within(0.001f));
            Assert.That(spitter.AttackDamage, Is.EqualTo(18f).Within(0.001f));
            Assert.That(spitter.IsRangedAcidSpitter, Is.True);
            Assert.That(spitter.ArmorDamageMultiplier, Is.EqualTo(1.0f).Within(0.001f));

            ZombieRoleConfig juggernaut = ZombieRoleConfig.ForType(ZombieType.ArmoredJuggernaut);
            Assert.That(juggernaut.Type, Is.EqualTo(ZombieType.ArmoredJuggernaut));
            Assert.That(juggernaut.MaxHealth, Is.EqualTo(140));
            Assert.That(juggernaut.AttackRange, Is.EqualTo(2.0f).Within(0.001f));
            Assert.That(juggernaut.AttackDamage, Is.EqualTo(42f).Within(0.001f));
            Assert.That(juggernaut.StaggerThreshold, Is.EqualTo(50f).Within(0.001f));
            Assert.That(juggernaut.IsRangedAcidSpitter, Is.False);
            Assert.That(juggernaut.ArmorDamageMultiplier, Is.EqualTo(0.6f).Within(0.001f));
        }

        [Test]
        public void AcidSpitterBrain_AttacksPlayerFromRangedDistance_WithoutRequiringMeleeProximity()
        {
            AttackTokenBucket tokenBucket = new AttackTokenBucket();
            ZombieBrain spitterBrain = new ZombieBrain(
                SpitterId,
                ZombieRoleConfig.AcidSpitter,
                tokenBucket,
                _clock,
                Vector2D.Zero);

            AttackIntent? landedIntent = null;
            spitterBrain.OnAttackLanded += intent => landedIntent = intent;

            Vector2D playerPos = new Vector2D(5.0f, 0f); // Within 5.5m AcidSpitter range, far outside 1.2m melee range

            // Idle -> Alert
            spitterBrain.Tick(playerPos, playerVisible: true, PlayerId);
            Assert.That(spitterBrain.CurrentState, Is.EqualTo(ZombieBehaviorState.Alert));

            // Alert -> Chase
            _clock.DeltaTime = 0.35f;
            spitterBrain.Tick(playerPos, playerVisible: true, PlayerId);
            Assert.That(spitterBrain.CurrentState, Is.EqualTo(ZombieBehaviorState.Chase));

            // Chase -> Telegraph at ~4.1m distance without closing to melee range
            _clock.DeltaTime = 0.1f;
            spitterBrain.Tick(playerPos, playerVisible: true, PlayerId);
            Assert.That(spitterBrain.CurrentState, Is.EqualTo(ZombieBehaviorState.Telegraph));

            // Telegraph (0.55s) -> Active
            _clock.DeltaTime = 0.6f;
            spitterBrain.Tick(playerPos, playerVisible: true, PlayerId);
            Assert.That(spitterBrain.CurrentState, Is.EqualTo(ZombieBehaviorState.Active));

            // Active -> emits ranged AttackIntent at 18 damage
            _clock.DeltaTime = 0.1f;
            spitterBrain.Tick(playerPos, playerVisible: true, PlayerId);
            Assert.That(landedIntent.HasValue, Is.True);
            Assert.That(landedIntent.Value.AttackerId, Is.EqualTo(SpitterId));
            Assert.That(landedIntent.Value.TargetId, Is.EqualTo(PlayerId));
            Assert.That(landedIntent.Value.Damage, Is.EqualTo(18f).Within(0.001f));
        }

        [Test]
        public void ArmoredJuggernaut_EvaluateIncomingDamage_ReducesBodyDamageBy40PercentAndKeepsFullWeakPointDamage()
        {
            ZombieRoleConfig juggernaut = ZombieRoleConfig.ArmoredJuggernaut;

            // Body hit takes 0.6x multiplier (40% damage reduction)
            int bodyDamage = juggernaut.EvaluateIncomingDamage(rawDamage: 25, isWeakPointOrHead: false);
            Assert.That(bodyDamage, Is.EqualTo(15));

            // Weak point / head hit bypasses armor for 100% full damage
            int weakPointDamage = juggernaut.EvaluateIncomingDamage(rawDamage: 25, isWeakPointOrHead: true);
            Assert.That(weakPointDamage, Is.EqualTo(25));

            // Minimum damage floor of 1 for positive hits
            Assert.That(juggernaut.EvaluateIncomingDamage(rawDamage: 1, isWeakPointOrHead: false), Is.EqualTo(1));
            Assert.That(juggernaut.EvaluateIncomingDamage(rawDamage: 0, isWeakPointOrHead: false), Is.EqualTo(0));
        }

        [Test]
        public void HazardZoneLogic_AppliesPeriodicHazardDamage_AndRespectsTickIntervalCooldown()
        {
            HazardZoneLogic acidZone = new HazardZoneLogic(
                hazardId: "hazard.acid_pool.01",
                hazardType: HazardZoneType.AcidPool,
                damagePerTick: 12,
                tickInterval: 0.75f,
                radius: 1.6f,
                eventBus: _eventBus);

            // First tick at t = 1.0s applies 12 damage
            DamageResult firstTick = acidZone.TryApplyHazardTick(PlayerId, _healthService, currentTime: 1.0f);
            Assert.That(firstTick.Accepted, Is.True);
            Assert.That(firstTick.AmountApplied, Is.EqualTo(12));
            Assert.That(_healthService.Read(PlayerId).CurrentHealth, Is.EqualTo(88));

            // Attempt tick before 0.75s cooldown expires (t = 1.4s) -> rejected
            Assert.That(acidZone.CanTickTarget(PlayerId, 1.4f), Is.False);
            DamageResult earlyTick = acidZone.TryApplyHazardTick(PlayerId, _healthService, currentTime: 1.4f);
            Assert.That(earlyTick.Accepted, Is.False);
            Assert.That(_healthService.Read(PlayerId).CurrentHealth, Is.EqualTo(88));

            // Tick after cooldown expires (t = 1.75s) -> accepted
            Assert.That(acidZone.CanTickTarget(PlayerId, 1.75f), Is.True);
            DamageResult secondTick = acidZone.TryApplyHazardTick(PlayerId, _healthService, currentTime: 1.75f);
            Assert.That(secondTick.Accepted, Is.True);
            Assert.That(secondTick.AmountApplied, Is.EqualTo(12));
            Assert.That(_healthService.Read(PlayerId).CurrentHealth, Is.EqualTo(76));
        }

        [Test]
        public void HazardZoneLogic_RespectsPlayerDodgeImmunityFrames_DealingZeroDamageDuringDodge()
        {
            HazardZoneLogic fireZone = new HazardZoneLogic(
                hazardId: "hazard.fire_pool.01",
                hazardType: HazardZoneType.FirePool,
                damagePerTick: 15,
                tickInterval: 0.75f,
                radius: 1.6f,
                eventBus: _eventBus);

            _clock.Now = 2.0f;
            Assert.That(_healthService.TryBeginImmunity(PlayerId, new ImmunityRequest(0.35f, ImmunityReason.Dodge)), Is.True);

            DamageResult immuneTick = fireZone.TryApplyHazardTick(PlayerId, _healthService, currentTime: 2.1f);
            Assert.That(immuneTick.Accepted, Is.False);
            Assert.That(immuneTick.RejectionReason, Is.EqualTo(DamageRejectionReason.Immune));
            Assert.That(_healthService.Read(PlayerId).CurrentHealth, Is.EqualTo(100));

            // Once dodge immunity ends, hazard tick succeeds immediately since immune tick did not consume cooldown
            _clock.Now = 2.5f;
            DamageResult postDodgeTick = fireZone.TryApplyHazardTick(PlayerId, _healthService, currentTime: 2.5f);
            Assert.That(postDodgeTick.Accepted, Is.True);
            Assert.That(postDodgeTick.AmountApplied, Is.EqualTo(15));
            Assert.That(_healthService.Read(PlayerId).CurrentHealth, Is.EqualTo(85));
        }

        [Test]
        public void HazardZoneLogic_PublishesHazardDamageAppliedEvent_OnEventBus()
        {
            HazardZoneLogic acidZone = new HazardZoneLogic(
                hazardId: "hazard.acid_pool.bus",
                hazardType: HazardZoneType.AcidPool,
                damagePerTick: 14,
                tickInterval: 0.75f,
                radius: 1.8f,
                eventBus: _eventBus);

            HazardDamageAppliedEvent? busEvent = null;
            HazardDamageAppliedEvent? localEvent = null;

            _eventBus.Subscribe<HazardDamageAppliedEvent>(evt => busEvent = evt);
            acidZone.OnHazardDamageApplied += evt => localEvent = evt;

            DamageResult result = acidZone.TryApplyHazardTick(PlayerId, _healthService, currentTime: 0.5f);
            Assert.That(result.Accepted, Is.True);

            Assert.That(busEvent.HasValue, Is.True);
            Assert.That(busEvent.Value.HazardId, Is.EqualTo("hazard.acid_pool.bus"));
            Assert.That(busEvent.Value.HazardType, Is.EqualTo(HazardZoneType.AcidPool));
            Assert.That(busEvent.Value.Target, Is.EqualTo(PlayerId));
            Assert.That(busEvent.Value.DamageApplied, Is.EqualTo(14));

            Assert.That(localEvent.HasValue, Is.True);
            Assert.That(localEvent.Value.DamageApplied, Is.EqualTo(14));
        }

        private sealed class ManualClock : IHealthClock, IAiClock
        {
            public float Now { get; set; }
            public float DeltaTime { get; set; }
        }
    }
}
