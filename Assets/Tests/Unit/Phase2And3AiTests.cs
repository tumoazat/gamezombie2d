using System.Collections.Generic;
using NUnit.Framework;
using GameZombie.Domain.AI;
using GameZombie.Domain.Events;
using GameZombie.Domain.Health;
using GameZombie.Domain.Input;

namespace GameZombie.Tests.Unit
{
    [TestFixture]
    public sealed class Phase2And3AiTests
    {
        private static readonly EntityId BossId = new EntityId("boss.biotitan");
        private static readonly EntityId SoldierId = new EntityId("enemy.cleanup.01");
        private static readonly EntityId PlayerId = new EntityId("player");

        private ManualAiClock _clock;

        [SetUp]
        public void SetUp()
        {
            _clock = new ManualAiClock { Now = 0f, DeltaTime = 0.1f };
        }

        [Test]
        public void BioTitanBoss_ArmorReducesBodyDamageBy50Percent_AndWeakPointDeals2Point5xDamage()
        {
            BioTitanBossBrain boss = new BioTitanBossBrain(BossId, BioTitanBossConfig.Default, _clock, Vector2D.Zero);

            int bodyDamage = boss.EvaluateIncomingDamage(baseDamage: 20, hitWeakPoint: false);
            int weakPointDamage = boss.EvaluateIncomingDamage(baseDamage: 20, hitWeakPoint: true);

            Assert.That(bodyDamage, Is.EqualTo(10));
            Assert.That(weakPointDamage, Is.EqualTo(50));
        }

        [Test]
        public void BioTitanBoss_AccumulatingWeakPointDamage_Triggers4SecondDownedState()
        {
            BioTitanBossBrain boss = new BioTitanBossBrain(BossId, BioTitanBossConfig.Default, _clock, Vector2D.Zero);

            // First weakpoint hit: 20 * 2.5 = 50 (< 120 threshold)
            boss.EvaluateIncomingDamage(baseDamage: 20, hitWeakPoint: true);
            Assert.That(boss.IsDowned, Is.False);
            Assert.That(boss.AccumulatedWeakPointDamage, Is.EqualTo(50));

            // Second weakpoint hit: 30 * 2.5 = 75 -> total 125 (>= 120 threshold) -> Downed for 4.0s
            boss.EvaluateIncomingDamage(baseDamage: 30, hitWeakPoint: true);
            Assert.That(boss.IsDowned, Is.True);
            Assert.That(boss.IsWeakPointExposed, Is.True);
            Assert.That(boss.AccumulatedWeakPointDamage, Is.EqualTo(0));

            // Still downed after 3.5s
            _clock.DeltaTime = 3.5f;
            boss.Tick(new Vector2D(2f, 0f), PlayerId);
            Assert.That(boss.IsDowned, Is.True);

            // Recovers after 4.0s total
            _clock.DeltaTime = 0.6f;
            boss.Tick(new Vector2D(2f, 0f), PlayerId);
            Assert.That(boss.IsDowned, Is.False);
            Assert.That(boss.IsWeakPointExposed, Is.False);
        }

        [Test]
        public void BioTitanBoss_TransitionsToPhase2EnragedAtHalfHealth_IncreasingAttackSpeedTo1Point25x()
        {
            BioTitanBossBrain boss = new BioTitanBossBrain(BossId, BioTitanBossConfig.Default, _clock, Vector2D.Zero);
            BossCombatPhase observedPhase = BossCombatPhase.Phase1;
            boss.OnPhaseChanged += phase => observedPhase = phase;

            Assert.That(boss.CurrentPhase, Is.EqualTo(BossCombatPhase.Phase1));
            Assert.That(boss.AttackSpeedMultiplier, Is.EqualTo(1.0f).Within(0.001f));

            boss.NotifyHealthChanged(currentHealth: 600, maxHealth: 1200);

            Assert.That(boss.CurrentPhase, Is.EqualTo(BossCombatPhase.Phase2Enraged));
            Assert.That(observedPhase, Is.EqualTo(BossCombatPhase.Phase2Enraged));
            Assert.That(boss.AnimatorState, Is.EqualTo(BossAnimatorState.Enraged));
            Assert.That(boss.IsWeakPointExposed, Is.True);
            Assert.That(boss.AttackSpeedMultiplier, Is.EqualTo(1.25f).Within(0.001f));
        }

        [Test]
        public void BioTitanBoss_GroundSlamTelegraphsFor1Point2Seconds_BeforeExecutingAttack()
        {
            BioTitanBossBrain boss = new BioTitanBossBrain(BossId, BioTitanBossConfig.Default, _clock, Vector2D.Zero);
            List<BossAttackEvent> attacks = new List<BossAttackEvent>();
            boss.OnAttackExecuted += evt => attacks.Add(evt);

            Vector2D playerPos = new Vector2D(2.0f, 0f);

            // First tick within range initiates GroundSlam telegraph (1.2s)
            _clock.DeltaTime = 0.1f;
            boss.Tick(playerPos, PlayerId);
            Assert.That(boss.IsTelegraphing, Is.True);
            Assert.That(boss.CurrentAttack, Is.EqualTo(BossAttackType.GroundSlam));
            Assert.That(boss.AnimatorState, Is.EqualTo(BossAnimatorState.Slam));
            Assert.That(attacks.Count, Is.EqualTo(0));

            // Advance 1.1s -> still telegraphing
            _clock.DeltaTime = 1.1f;
            boss.Tick(playerPos, PlayerId);
            Assert.That(boss.IsTelegraphing, Is.True);
            Assert.That(attacks.Count, Is.EqualTo(0));

            // Advance final 0.15s (>= 1.2s total) -> executes GroundSlam
            _clock.DeltaTime = 0.15f;
            boss.Tick(playerPos, PlayerId);
            Assert.That(boss.IsTelegraphing, Is.False);
            Assert.That(attacks.Count, Is.EqualTo(1));
            Assert.That(attacks[0].AttackType, Is.EqualTo(BossAttackType.GroundSlam));
            Assert.That(attacks[0].Damage, Is.EqualTo(40));
        }

        [Test]
        public void CleanupSoldier_MaintainsMidRangeDistance_AndTelegraphsLaserSightFor0Point8sBeforeBurstFire()
        {
            CleanupSoldierBrain soldier = new CleanupSoldierBrain(
                SoldierId,
                CleanupSoldierConfig.Default,
                _clock,
                Vector2D.Zero);

            List<SoldierBurstFireEvent> bursts = new List<SoldierBurstFireEvent>();
            soldier.OnBurstFired += evt => bursts.Add(evt);

            // When player is too close (< 3.5m), soldier retreats away
            _clock.DeltaTime = 0.1f;
            soldier.Tick(new Vector2D(2.0f, 0f), hasLineOfSight: true, PlayerId);
            Assert.That(soldier.CurrentState, Is.EqualTo(CleanupSoldierState.Walk));
            Assert.That(soldier.Velocity.X, Is.LessThan(0f));

            // When player is in tactical mid-range (~5.5m) with line of sight, soldier enters Aim state
            Vector2D midRangePlayer = new Vector2D(5.5f, 0f);
            soldier.Tick(midRangePlayer, hasLineOfSight: true, PlayerId);
            Assert.That(soldier.CurrentState, Is.EqualTo(CleanupSoldierState.Aim));
            Assert.That(soldier.IsLaserSightActive, Is.True);
            Assert.That(bursts.Count, Is.EqualTo(0));

            // Advance 0.7s -> still aiming laser sight
            _clock.DeltaTime = 0.7f;
            soldier.Tick(midRangePlayer, hasLineOfSight: true, PlayerId);
            Assert.That(soldier.IsLaserSightActive, Is.True);
            Assert.That(bursts.Count, Is.EqualTo(0));

            // Advance 0.15s (>= 0.8s total) -> fires burst
            _clock.DeltaTime = 0.15f;
            soldier.Tick(midRangePlayer, hasLineOfSight: true, PlayerId);
            Assert.That(soldier.CurrentState, Is.EqualTo(CleanupSoldierState.Fire));
            Assert.That(soldier.IsLaserSightActive, Is.False);
            Assert.That(bursts.Count, Is.EqualTo(1));
            Assert.That(bursts[0].Damage, Is.EqualTo(18));
        }

        [Test]
        public void CleanupSoldier_AccumulatingStagger_InterruptsLaserAimIntoHurtState()
        {
            CleanupSoldierBrain soldier = new CleanupSoldierBrain(
                SoldierId,
                CleanupSoldierConfig.Default,
                _clock,
                Vector2D.Zero);

            // Enter Aim state
            soldier.Tick(new Vector2D(5.5f, 0f), hasLineOfSight: true, PlayerId);
            Assert.That(soldier.CurrentState, Is.EqualTo(CleanupSoldierState.Aim));
            Assert.That(soldier.IsLaserSightActive, Is.True);

            // Apply stagger exceeding 15f threshold
            soldier.ApplyStagger(16f);
            Assert.That(soldier.CurrentState, Is.EqualTo(CleanupSoldierState.Hurt));
            Assert.That(soldier.IsLaserSightActive, Is.False);
            Assert.That(soldier.Velocity, Is.EqualTo(Vector2D.Zero));
        }

        [Test]
        public void EscalationWaveDirector_AdvancesAcrossWaves1To3_AndEmitsAllWavesClearedOnBossDefeat()
        {
            EventBus eventBus = new EventBus();
            EscalationWaveDirector director = new EscalationWaveDirector(eventBus);

            List<WaveStartedEvent> startedWaves = new List<WaveStartedEvent>();
            AllWavesClearedEvent? clearedEvent = null;

            eventBus.Subscribe<WaveStartedEvent>(evt => startedWaves.Add(evt));
            eventBus.Subscribe<AllWavesClearedEvent>(evt => clearedEvent = evt);

            EntityId wave1Enemy = new EntityId("zombie.w1.01");
            EntityId wave2Enemy = new EntityId("cleanup.w2.01");

            // Start Wave 1
            director.StartWave(1, new[] { wave1Enemy });
            Assert.That(director.CurrentWaveIndex, Is.EqualTo(1));
            Assert.That(director.ActiveEnemyCount, Is.EqualTo(1));
            Assert.That(director.IsBossWaveActive, Is.False);

            // Defeating Wave 1 enemy auto-advances to Wave 2
            director.NotifyEnemyDefeated(wave1Enemy, autoAdvanceWave: true);
            Assert.That(director.CurrentWaveIndex, Is.EqualTo(2));
            director.RegisterWaveEnemy(wave2Enemy);
            Assert.That(director.ActiveEnemyCount, Is.EqualTo(1));

            // Defeating Wave 2 enemy auto-advances to Wave 3 (Boss Wave)
            director.NotifyEnemyDefeated(wave2Enemy, autoAdvanceWave: true);
            Assert.That(director.CurrentWaveIndex, Is.EqualTo(3));
            Assert.That(director.IsBossWaveActive, Is.True);
            director.RegisterWaveEnemy(BossId);

            // Defeating the Boss clears all waves
            director.NotifyEnemyDefeated(BossId, autoAdvanceWave: true);
            Assert.That(director.IsAllWavesCleared, Is.True);
            Assert.That(director.IsBossWaveActive, Is.False);
            Assert.That(startedWaves.Count, Is.EqualTo(3));
            Assert.That(startedWaves[2].IncludesBoss, Is.True);
            Assert.That(clearedEvent.HasValue, Is.True);
            Assert.That(clearedEvent.Value.TotalWavesCleared, Is.EqualTo(3));
        }

        [Test]
        public void BioTitanBoss_TelegraphProgress_InterpolatesFrom0To1AcrossGroundSlam1Point2sAndArmSweep0Point8s()
        {
            BioTitanBossBrain boss = new BioTitanBossBrain(BossId, BioTitanBossConfig.Default, _clock, Vector2D.Zero);
            Vector2D playerPos = new Vector2D(2.0f, 0f);

            // Start GroundSlam telegraph via Tick (1.2s total)
            _clock.DeltaTime = 0.01f;
            boss.Tick(playerPos, PlayerId);
            Assert.That(boss.IsTelegraphing, Is.True);
            Assert.That(boss.CurrentAttack, Is.EqualTo(BossAttackType.GroundSlam));
            Assert.That(boss.TelegraphProgress, Is.EqualTo(0f).Within(0.001f));
            Assert.That(boss.TelegraphRemainingSeconds, Is.EqualTo(1.2f).Within(0.001f));

            // Advance 0.6s -> 50% progress
            _clock.DeltaTime = 0.6f;
            boss.Tick(playerPos, PlayerId);
            Assert.That(boss.IsTelegraphing, Is.True);
            Assert.That(boss.TelegraphProgress, Is.EqualTo(0.5f).Within(0.001f));
            Assert.That(boss.TelegraphRemainingSeconds, Is.EqualTo(0.6f).Within(0.001f));

            // Advance remaining 0.6s -> completes telegraph
            _clock.DeltaTime = 0.6f;
            boss.Tick(playerPos, PlayerId);
            Assert.That(boss.IsTelegraphing, Is.False);
            Assert.That(boss.TelegraphProgress, Is.EqualTo(0f).Within(0.001f));

            // Force start ArmSweep telegraph (0.8s total)
            boss.ForceStartTelegraph(BossAttackType.ArmSweep, new Vector2D(1f, 0f));
            Assert.That(boss.IsTelegraphing, Is.True);
            Assert.That(boss.CurrentAttack, Is.EqualTo(BossAttackType.ArmSweep));
            Assert.That(boss.TelegraphProgress, Is.EqualTo(0f).Within(0.001f));
            Assert.That(boss.TelegraphRemainingSeconds, Is.EqualTo(0.8f).Within(0.001f));

            // Advance 0.4s -> 50% progress
            _clock.DeltaTime = 0.4f;
            boss.Tick(playerPos, PlayerId);
            Assert.That(boss.IsTelegraphing, Is.True);
            Assert.That(boss.TelegraphProgress, Is.EqualTo(0.5f).Within(0.001f));
            Assert.That(boss.TelegraphRemainingSeconds, Is.EqualTo(0.4f).Within(0.001f));

            // Advance remaining 0.4s -> completes ArmSweep telegraph
            _clock.DeltaTime = 0.4f;
            boss.Tick(playerPos, PlayerId);
            Assert.That(boss.IsTelegraphing, Is.False);
            Assert.That(boss.TelegraphProgress, Is.EqualTo(0f).Within(0.001f));
        }

        [Test]
        public void BioTitanBoss_ForceStartTelegraph_ConfiguresRadiusSweepAngleAndAimDirection()
        {
            BioTitanBossBrain boss = new BioTitanBossBrain(BossId, BioTitanBossConfig.Default, _clock, Vector2D.Zero);

            boss.ForceStartTelegraph(BossAttackType.GroundSlam, new Vector2D(0f, -2f));
            Assert.That(boss.IsTelegraphing, Is.True);
            Assert.That(boss.CurrentAttack, Is.EqualTo(BossAttackType.GroundSlam));
            Assert.That(boss.TelegraphRadius, Is.EqualTo(3.5f).Within(0.001f));
            Assert.That(boss.TelegraphSweepAngleDegrees, Is.EqualTo(360f).Within(0.001f));
            Assert.That(boss.AimDirection.X, Is.EqualTo(0f).Within(0.001f));
            Assert.That(boss.AimDirection.Y, Is.EqualTo(-1f).Within(0.001f));
            Assert.That(boss.IsWeakPointExposed, Is.True);
            Assert.That(boss.AnimatorState, Is.EqualTo(BossAnimatorState.Slam));

            boss.ForceStartTelegraph(BossAttackType.ArmSweep, new Vector2D(3f, 4f));
            Assert.That(boss.IsTelegraphing, Is.True);
            Assert.That(boss.CurrentAttack, Is.EqualTo(BossAttackType.ArmSweep));
            Assert.That(boss.TelegraphRadius, Is.EqualTo(4.2f).Within(0.001f));
            Assert.That(boss.TelegraphSweepAngleDegrees, Is.EqualTo(120f).Within(0.001f));
            Assert.That(boss.AimDirection.X, Is.EqualTo(0.6f).Within(0.001f));
            Assert.That(boss.AimDirection.Y, Is.EqualTo(0.8f).Within(0.001f));
            Assert.That(boss.IsWeakPointExposed, Is.True);
            Assert.That(boss.AnimatorState, Is.EqualTo(BossAnimatorState.Sweep));
        }

        [Test]
        public void BioTitanBoss_FormatBossHudStatusLabel_ReflectsPhase1Phase2EnragedWeakPointAndDefeatedStates()
        {
            BioTitanBossBrain boss = new BioTitanBossBrain(BossId, BioTitanBossConfig.Default, _clock, Vector2D.Zero);

            Assert.That(
                boss.FormatBossHudStatusLabel(1200, 1200),
                Is.EqualTo("THE BIO-TITAN [PHASE 1]"));

            boss.SetWeakPointExposed(true);
            Assert.That(
                boss.FormatBossHudStatusLabel(1000, 1200),
                Is.EqualTo("THE BIO-TITAN [PHASE 1 | WEAKPOINT EXPOSED x2.5]"));

            // Trigger Downed state
            boss.EvaluateIncomingDamage(baseDamage: 60, hitWeakPoint: true);
            Assert.That(boss.IsDowned, Is.True);
            Assert.That(
                boss.FormatBossHudStatusLabel(850, 1200),
                Is.EqualTo("THE BIO-TITAN [DOWNED | WEAKPOINT EXPOSED x2.5]"));

            // Recover from Downed state
            _clock.DeltaTime = 4.1f;
            boss.Tick(new Vector2D(10f, 0f), PlayerId);
            Assert.That(boss.IsDowned, Is.False);

            // Transition to Phase 2 Enraged
            boss.NotifyHealthChanged(600, 1200);
            Assert.That(
                boss.FormatBossHudStatusLabel(600, 1200),
                Is.EqualTo("THE BIO-TITAN [PHASE 2: ENRAGED | WEAKPOINT EXPOSED x2.5]"));

            boss.SetWeakPointExposed(false);
            Assert.That(
                boss.FormatBossHudStatusLabel(500, 1200),
                Is.EqualTo("THE BIO-TITAN [PHASE 2: ENRAGED]"));

            // Defeated state
            boss.NotifyHealthChanged(0, 1200);
            Assert.That(
                boss.FormatBossHudStatusLabel(0, 1200),
                Is.EqualTo("THE BIO-TITAN — DEFEATED"));
        }

        private sealed class ManualAiClock : IAiClock
        {
            public float Now { get; set; }
            public float DeltaTime { get; set; }
        }
    }
}
