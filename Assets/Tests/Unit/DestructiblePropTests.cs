using System;
using System.Collections.Generic;
using NUnit.Framework;
using GameZombie.Domain.Combat;
using GameZombie.Domain.Environment;
using GameZombie.Domain.Events;
using GameZombie.Domain.Health;
using GameZombie.Domain.Input;

namespace GameZombie.Tests.Unit
{
    [TestFixture]
    public sealed class DestructiblePropTests
    {
        private static readonly EntityId PlayerId = new EntityId("entity.player");
        private static readonly EntityId ZombieId = new EntityId("zombie.shambler.01");
        private static readonly EntityId BarrelId = new EntityId("prop.Prop_Toxic_Barrel.100");
        private static readonly EntityId CrateId = new EntityId("prop.Prop_WoodenCrate.101");

        private ManualHealthClock _clock;
        private HealthService _healthService;
        private EventBus _eventBus;

        [SetUp]
        public void SetUp()
        {
            _clock = new ManualHealthClock();
            _healthService = new HealthService(_clock);
            _eventBus = new EventBus();

            Assert.That(_healthService.Register(PlayerId, 100), Is.True);
            Assert.That(_healthService.Register(ZombieId, 80), Is.True);
        }

        [TearDown]
        public void TearDown()
        {
            _eventBus?.Clear();
        }

        [Test]
        public void Register_RegistersPropInHealthServiceWithConfiguredMaxHealth()
        {
            using (var crate = new DestructiblePropLogic(
                CrateId,
                maxHealth: 30,
                isExplosive: false,
                explosionRadius: 0f,
                explosionDamage: 0,
                healthService: _healthService,
                eventBus: _eventBus))
            {
                Assert.That(crate.Register(), Is.True);
                Assert.That(crate.Register(), Is.False); // Idempotent

                HealthSnapshot snapshot = _healthService.Read(CrateId);
                Assert.That(snapshot.Entity, Is.EqualTo(CrateId));
                Assert.That(snapshot.CurrentHealth, Is.EqualTo(30));
                Assert.That(snapshot.MaxHealth, Is.EqualTo(30));
                Assert.That(snapshot.State, Is.EqualTo(HealthState.Alive));
            }
        }

        [Test]
        public void ApplyDamage_NonLethalOnCrate_NotifiesDamageWithoutDestroying()
        {
            using (var crate = new DestructiblePropLogic(
                CrateId,
                maxHealth: 30,
                isExplosive: false,
                explosionRadius: 0f,
                explosionDamage: 0,
                healthService: _healthService,
                eventBus: _eventBus))
            {
                crate.Register();

                int damageHandled = 0;
                int deathsHandled = 0;
                int explosionEvents = 0;

                _healthService.DamageApplied += evt =>
                {
                    if (crate.ShouldHandleDamage(evt))
                    {
                        damageHandled++;
                    }
                };
                _healthService.EntityDied += evt =>
                {
                    if (crate.TryProcessDeath(evt, Vector2D.Zero, () => Array.Empty<EntityId>(), out _))
                    {
                        deathsHandled++;
                    }
                };
                using (_eventBus.Subscribe<PropExplodedEvent>(_ => explosionEvents++))
                {
                    DamageResult result = _healthService.ApplyDamage(BulletHit("hit-crate-1", CrateId, 12));

                    Assert.That(result.Accepted, Is.True);
                    Assert.That(result.Killed, Is.False);
                    Assert.That(_healthService.Read(CrateId).CurrentHealth, Is.EqualTo(18));
                    Assert.That(damageHandled, Is.EqualTo(1));
                    Assert.That(deathsHandled, Is.Zero);
                    Assert.That(explosionEvents, Is.Zero);
                    Assert.That(crate.IsDestroyed, Is.False);
                }
            }
        }

        [Test]
        public void ApplyDamage_LethalOnNonExplosiveCrate_MarksDestroyedAndIgnoresSubsequentDamage()
        {
            using (var crate = new DestructiblePropLogic(
                CrateId,
                maxHealth: 30,
                isExplosive: false,
                explosionRadius: 3.0f,
                explosionDamage: 60,
                healthService: _healthService,
                eventBus: _eventBus))
            {
                crate.Register();

                int explosionEvents = 0;
                int affectedTargets = -1;
                using (_eventBus.Subscribe<PropExplodedEvent>(_ => explosionEvents++))
                {
                    _healthService.EntityDied += evt =>
                    {
                        crate.TryProcessDeath(evt, new Vector2D(2f, 3f), () => new[] { ZombieId, PlayerId }, out affectedTargets);
                    };

                    DamageResult lethal = _healthService.ApplyDamage(BulletHit("hit-crate-kill", CrateId, 30));
                    DamageResult afterDeath = _healthService.ApplyDamage(BulletHit("hit-crate-after", CrateId, 10));

                    Assert.That(lethal.Accepted, Is.True);
                    Assert.That(lethal.Killed, Is.True);
                    Assert.That(crate.IsDestroyed, Is.True);
                    Assert.That(affectedTargets, Is.Zero);
                    Assert.That(explosionEvents, Is.Zero);
                    Assert.That(afterDeath.Accepted, Is.False);
                    Assert.That(afterDeath.RejectionReason, Is.EqualTo(DamageRejectionReason.Dead));
                }
            }
        }

        [Test]
        public void ApplyDamage_LethalOnExplosiveBarrel_DeduplicatesTargetsDamagesActorsAndPublishesEvent()
        {
            using (var barrel = new DestructiblePropLogic(
                BarrelId,
                maxHealth: 30,
                isExplosive: true,
                explosionRadius: 3.0f,
                explosionDamage: 60,
                healthService: _healthService,
                eventBus: _eventBus))
            {
                barrel.Register();

                List<PropExplodedEvent> explodedEvents = new List<PropExplodedEvent>();
                List<DamageAppliedEvent> hazardDamageEvents = new List<DamageAppliedEvent>();

                _healthService.DamageApplied += evt =>
                {
                    if (evt.Request.Cause == DamageCause.Hazard)
                    {
                        hazardDamageEvents.Add(evt);
                    }
                };
                _healthService.EntityDied += evt =>
                {
                    barrel.TryProcessDeath(
                        evt,
                        new Vector2D(5f, -2f),
                        // Deliberately include self and duplicate colliders from same entity
                        () => new[] { BarrelId, ZombieId, ZombieId, PlayerId, default(EntityId) },
                        out _);
                };

                using (_eventBus.Subscribe<PropExplodedEvent>(e => explodedEvents.Add(e)))
                {
                    DamageResult lethal = _healthService.ApplyDamage(BulletHit("hit-barrel-kill", BarrelId, 35));

                    Assert.That(lethal.Accepted, Is.True);
                    Assert.That(lethal.Killed, Is.True);
                    Assert.That(barrel.IsDestroyed, Is.True);

                    // Zombie (80 - 60 = 20) & Player (100 - 60 = 40), each hit once despite duplicate candidate entries
                    Assert.That(_healthService.Read(ZombieId).CurrentHealth, Is.EqualTo(20));
                    Assert.That(_healthService.Read(PlayerId).CurrentHealth, Is.EqualTo(40));
                    Assert.That(hazardDamageEvents.Count, Is.EqualTo(2));
                    Assert.That(hazardDamageEvents[0].Request.Source, Is.EqualTo(BarrelId));
                    Assert.That(hazardDamageEvents[0].Request.Amount, Is.EqualTo(60));

                    Assert.That(explodedEvents.Count, Is.EqualTo(1));
                    Assert.That(explodedEvents[0].Source, Is.EqualTo(BarrelId));
                    Assert.That(explodedEvents[0].Radius, Is.EqualTo(3.0f).Within(0.001f));
                    Assert.That(explodedEvents[0].Damage, Is.EqualTo(60));
                    Assert.That(explodedEvents[0].AffectedTargetCount, Is.EqualTo(2));
                }
            }
        }

        [Test]
        public void Explosion_RespectsDodgeImmunityOnPlayer_WhileDamagingVulnerableZombie()
        {
            using (var barrel = new DestructiblePropLogic(
                BarrelId,
                maxHealth: 20,
                isExplosive: true,
                explosionRadius: 3.0f,
                explosionDamage: 60,
                healthService: _healthService,
                eventBus: _eventBus))
            {
                barrel.Register();
                Assert.That(_healthService.TryBeginImmunity(PlayerId, new ImmunityRequest(0.35f, ImmunityReason.Dodge)), Is.True);

                PropExplodedEvent? captured = null;
                _healthService.EntityDied += evt =>
                {
                    barrel.TryProcessDeath(evt, Vector2D.Zero, () => new[] { PlayerId, ZombieId }, out _);
                };

                using (_eventBus.Subscribe<PropExplodedEvent>(e => captured = e))
                {
                    _healthService.ApplyDamage(BulletHit("hit-barrel-immune-test", BarrelId, 25));

                    Assert.That(_healthService.Read(PlayerId).CurrentHealth, Is.EqualTo(100));
                    Assert.That(_healthService.Read(ZombieId).CurrentHealth, Is.EqualTo(20));
                    Assert.That(captured.HasValue, Is.True);
                    Assert.That(captured.Value.AffectedTargetCount, Is.EqualTo(1));
                }
            }
        }

        [Test]
        public void Explosion_ChainsToAdjacentBarrelWithoutInfiniteRecursion()
        {
            EntityId secondBarrelId = new EntityId("prop.Prop_Toxic_Barrel.102");
            using (var barrelA = new DestructiblePropLogic(BarrelId, 30, true, 3.0f, 60, _healthService, _eventBus))
            using (var barrelB = new DestructiblePropLogic(secondBarrelId, 30, true, 3.0f, 60, _healthService, _eventBus))
            {
                barrelA.Register();
                barrelB.Register();

                List<EntityId> explosionSources = new List<EntityId>();
                _healthService.EntityDied += evt =>
                {
                    barrelA.TryProcessDeath(evt, Vector2D.Zero, () => new[] { secondBarrelId }, out _);
                    barrelB.TryProcessDeath(evt, new Vector2D(1.5f, 0f), () => new[] { BarrelId, ZombieId }, out _);
                };

                using (_eventBus.Subscribe<PropExplodedEvent>(e => explosionSources.Add(e.Source)))
                {
                    _healthService.ApplyDamage(BulletHit("hit-chain-start", BarrelId, 30));

                    Assert.That(barrelA.IsDestroyed, Is.True);
                    Assert.That(barrelB.IsDestroyed, Is.True);
                    Assert.That(_healthService.Read(ZombieId).CurrentHealth, Is.EqualTo(20));
                    Assert.That(explosionSources, Is.EquivalentTo(new[] { BarrelId, secondBarrelId }));
                }
            }
        }

        [Test]
        public void Dispose_UnregistersPropFromHealthService()
        {
            var crate = new DestructiblePropLogic(CrateId, 30, false, 0f, 0, _healthService, _eventBus);
            crate.Register();
            crate.Dispose();

            DamageResult result = _healthService.ApplyDamage(BulletHit("hit-disposed", CrateId, 10));
            Assert.That(result.Accepted, Is.False);
            Assert.That(result.RejectionReason, Is.EqualTo(DamageRejectionReason.MissingTarget));
        }

        private static DamageRequest BulletHit(string hitId, EntityId target, int amount)
        {
            return new DamageRequest(
                new HitId(hitId),
                PlayerId,
                target,
                amount,
                5f,
                DamageCause.Bullet,
                canInterrupt: false);
        }

        private sealed class ManualHealthClock : IHealthClock
        {
            public float Now { get; set; }
        }
    }
}
