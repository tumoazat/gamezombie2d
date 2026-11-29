using System;
using System.Collections.Generic;
using NUnit.Framework;
using GameZombie.Domain.Combat;
using GameZombie.Domain.Events;
using GameZombie.Domain.Health;
using GameZombie.Domain.Input;
using GameZombie.Domain.Player;

namespace GameZombie.Tests.Integration
{
    [TestFixture]
    public sealed class GameplayLoopIntegrationTests
    {
        private static readonly EntityId PlayerId = new EntityId("entity.player");
        private static readonly EntityId ZombieId = new EntityId("entity.zombie.walker");

        private ManualIntegrationClock _clock;
        private EventBus _eventBus;
        private HealthService _healthService;
        private HitResolver _hitResolver;
        private CombatService _combatService;
        private PlayerMotor _playerMotor;
        private MockInputSource _inputSource;
        private InputGateway _inputGateway;
        private HealthEventBusBridge _healthEventBridge;

        private WeaponDefinition _pistol;
        private WeaponDefinition _shotgun;

        [SetUp]
        public void SetUp()
        {
            _clock = new ManualIntegrationClock();
            _eventBus = new EventBus();
            _healthService = new HealthService(_clock);
            _hitResolver = new HitResolver();
            _combatService = new CombatService(_healthService, _hitResolver, _clock);

            _playerMotor = new PlayerMotor(
                new PlayerMotorConfig
                {
                    BaseMoveSpeed = 4.0f,
                    AimMoveSpeedMultiplier = 0.65f,
                    DodgeSpeed = 8.5f,
                    DodgeDuration = 0.35f,
                    DodgeCooldown = 0.75f
                },
                _clock,
                Vector2D.Zero);

            _inputSource = new MockInputSource();
            _inputGateway = new InputGateway(_inputSource);
            _healthEventBridge = new HealthEventBusBridge(_healthService, _eventBus);

            _healthService.Register(PlayerId, 100);
            _healthService.Register(ZombieId, 100);

            _pistol = new WeaponDefinition(
                new WeaponId("weapon.pistol"),
                new ItemId("item.weapon.pistol"),
                "Service Pistol",
                fireRate: 2.0f, // 0.5s interval
                magazineSize: 10,
                damage: 20,
                staggerAmount: 5.0f,
                range: 15.0f,
                spread: 0.05f,
                reloadDuration: 1.2f,
                ammoType: AmmoType.Handgun,
                fireMode: FireMode.Semi,
                reloadType: ReloadType.Magazine);

            _shotgun = new WeaponDefinition(
                new WeaponId("weapon.shotgun"),
                new ItemId("item.weapon.shotgun"),
                "Pump Shotgun",
                fireRate: 1.0f, // 1.0s interval
                magazineSize: 6,
                damage: 15,
                staggerAmount: 12.0f,
                range: 8.0f,
                spread: 0.25f,
                reloadDuration: 0.4f,
                ammoType: AmmoType.ShotgunShell,
                fireMode: FireMode.PelletSpread,
                reloadType: ReloadType.PerShell,
                pelletsPerShot: 6);

            _combatService.InitializeWeapon(PlayerId, _pistol, initialMagazineAmmo: 10, initialReserveAmmo: 30);
            _combatService.InitializeWeapon(PlayerId, _shotgun, initialMagazineAmmo: 6, initialReserveAmmo: 18);
        }

        [TearDown]
        public void TearDown()
        {
            _healthEventBridge?.Dispose();
            _eventBus?.Clear();
        }

        [Test]
        public void CombatLoop_PlayerInputsMoveAndFire_UpdatesMotor_FiresWeapon_AppliesDamage_AndPublishesToEventBus()
        {
            // 1. Setup observers on EventBus
            List<DamageAppliedEvent> damageEvents = new List<DamageAppliedEvent>();
            List<EntityDiedEvent> deathEvents = new List<EntityDiedEvent>();

            using (_eventBus.Subscribe<DamageAppliedEvent>(e => damageEvents.Add(e)))
            using (_eventBus.Subscribe<EntityDiedEvent>(e => deathEvents.Add(e)))
            {
                // 2. Player Input: Move Right (1, 0), Aim Up (0, 1), Fire Pressed & Held
                _clock.Advance(0.1f);
                _inputSource.SetFrame(new GameplayInputFrame(
                    moveDirection: new Vector2D(1f, 0f),
                    aimDirection: new Vector2D(0f, 1f),
                    firePressed: true,
                    fireHeld: true,
                    dodgePressed: false,
                    reloadPressed: false,
                    interactPressed: false,
                    quickSlotSelect: 0,
                    activeDevice: InputDeviceType.KeyboardMouse));

                GameplayInputFrame frame = _inputGateway.ReadFrame();
                Assert.That(frame.FirePressed, Is.True);
                Assert.That(frame.MoveDirection.X, Is.EqualTo(1f));
                Assert.That(frame.AimDirection.Y, Is.EqualTo(1f));

                // 3. PlayerMotor updates position, facing, and state
                _playerMotor.Tick(frame);

                // AimMoveSpeedMultiplier = 0.65, BaseMoveSpeed = 4.0, dt = 0.1 -> deltaX = 0.26
                Assert.That(_playerMotor.Position.X, Is.EqualTo(0.26f).Within(0.001f));
                Assert.That(_playerMotor.Position.Y, Is.EqualTo(0f).Within(0.001f));
                Assert.That(_playerMotor.FacingDirection.X, Is.EqualTo(0f).Within(0.001f));
                Assert.That(_playerMotor.FacingDirection.Y, Is.EqualTo(1f).Within(0.001f));
                Assert.That(_playerMotor.CurrentState, Is.EqualTo(PlayerActionState.Shooting));

                // 4. CombatService fires weapon -> consumes ammo -> HitResolver generates unique HitId
                HitCandidate hitCandidate = new HitCandidate(PlayerId, ZombieId, HitZone.Head);
                FireCommand command = new FireCommand(PlayerId, _pistol, hitCandidate);

                FireResult fireResult = _combatService.TryFire(command);

                Assert.That(fireResult.Success, Is.True);
                Assert.That(fireResult.RemainingMagazineAmmo, Is.EqualTo(9));
                Assert.That(_combatService.GetMagazineAmmo(PlayerId, _pistol.Id), Is.EqualTo(9));
                Assert.That(fireResult.HitResolutions.Count, Is.EqualTo(1));

                HitResolution hitRes = fireResult.HitResolutions[0];
                Assert.That(hitRes.Status, Is.EqualTo(HitResolutionStatus.Accepted));
                Assert.That(hitRes.HitId.IsValid, Is.True);
                // Head shot: 20 base * 1.5 multiplier = 30 damage
                Assert.That(hitRes.Damage, Is.EqualTo(30));

                // 5. HealthService receives damage -> decreases target HP -> fires DamageApplied event
                Assert.That(fireResult.DamageResults.Count, Is.EqualTo(1));
                DamageResult damResult = fireResult.DamageResults[0];
                Assert.That(damResult.Accepted, Is.True);
                Assert.That(damResult.AmountApplied, Is.EqualTo(30));
                Assert.That(damResult.Killed, Is.False);

                HealthSnapshot zombieSnapshot = _healthService.Read(ZombieId);
                Assert.That(zombieSnapshot.CurrentHealth, Is.EqualTo(70)); // 100 - 30
                Assert.That(zombieSnapshot.State, Is.EqualTo(HealthState.Alive));

                // 6. EventBus delivers events to test observers
                Assert.That(damageEvents.Count, Is.EqualTo(1));
                Assert.That(damageEvents[0].Request.HitId, Is.EqualTo(hitRes.HitId));
                Assert.That(damageEvents[0].Request.Target, Is.EqualTo(ZombieId));
                Assert.That(damageEvents[0].Request.Source, Is.EqualTo(PlayerId));
                Assert.That(damageEvents[0].AmountApplied, Is.EqualTo(30));
                Assert.That(damageEvents[0].RemainingHealth, Is.EqualTo(70));
                Assert.That(deathEvents.Count, Is.EqualTo(0));
            }
        }

        [Test]
        public void CombatLoop_LethalDamage_DecreasesHpToZero_PublishesEntityDied_AndRejectsFurtherDamage()
        {
            List<DamageAppliedEvent> damageEvents = new List<DamageAppliedEvent>();
            List<EntityDiedEvent> deathEvents = new List<EntityDiedEvent>();

            using (_eventBus.Subscribe<DamageAppliedEvent>(e => damageEvents.Add(e)))
            using (_eventBus.Subscribe<EntityDiedEvent>(e => deathEvents.Add(e)))
            {
                // Zombie at 30 HP
                _healthService.ApplyDamage(new DamageRequest(
                    new HitId("prep-hit"), PlayerId, ZombieId, 70, 0f, DamageCause.Bullet, false));
                damageEvents.Clear();

                Assert.That(_healthService.Read(ZombieId).CurrentHealth, Is.EqualTo(30));

                // Lethal weakpoint shot (20 base * 2.5 = 50 damage > 30 HP)
                HitCandidate weakpointHit = new HitCandidate(PlayerId, ZombieId, HitZone.WeakPoint);
                FireCommand lethalCommand = new FireCommand(PlayerId, _pistol, weakpointHit);

                FireResult lethalResult = _combatService.TryFire(lethalCommand);

                Assert.That(lethalResult.Success, Is.True);
                Assert.That(lethalResult.DamageResults[0].Killed, Is.True);
                Assert.That(lethalResult.DamageResults[0].AmountApplied, Is.EqualTo(30));

                HealthSnapshot deadZombie = _healthService.Read(ZombieId);
                Assert.That(deadZombie.CurrentHealth, Is.EqualTo(0));
                Assert.That(deadZombie.State, Is.EqualTo(HealthState.Dead));

                // Both DamageApplied and EntityDied events published to EventBus
                Assert.That(damageEvents.Count, Is.EqualTo(1));
                Assert.That(damageEvents[0].RemainingHealth, Is.EqualTo(0));
                Assert.That(deathEvents.Count, Is.EqualTo(1));
                Assert.That(deathEvents[0].Entity, Is.EqualTo(ZombieId));
                Assert.That(deathEvents[0].Killer, Is.EqualTo(PlayerId));
                Assert.That(deathEvents[0].Cause, Is.EqualTo(DamageCause.Bullet));

                // Subsequent shot on dead zombie: must be rejected with Dead reason and zero duplicate death events
                _clock.Advance(0.6f); // advance past pistol cooldown
                FireResult overkillResult = _combatService.TryFire(new FireCommand(PlayerId, _pistol, weakpointHit));

                Assert.That(overkillResult.Success, Is.True);
                Assert.That(overkillResult.DamageResults.Count, Is.EqualTo(1));
                Assert.That(overkillResult.DamageResults[0].Accepted, Is.False);
                Assert.That(overkillResult.DamageResults[0].RejectionReason, Is.EqualTo(DamageRejectionReason.Dead));

                // Invariant: no duplicate death event delivered
                Assert.That(deathEvents.Count, Is.EqualTo(1));
                Assert.That(damageEvents.Count, Is.EqualTo(1));
                Assert.That(_healthService.Read(ZombieId).CurrentHealth, Is.EqualTo(0));
            }
        }

        [Test]
        public void CombatLoop_ZeroDuplicateDamage_IdenticalHitIdIsStrictlyRejected()
        {
            List<DamageAppliedEvent> damageEvents = new List<DamageAppliedEvent>();

            using (_eventBus.Subscribe<DamageAppliedEvent>(e => damageEvents.Add(e)))
            {
                HitId explicitHitId = new HitId("hit_deterministic_unique_001");
                HitCandidate candidate = new HitCandidate(explicitHitId, PlayerId, ZombieId, HitZone.Body);

                // Process initial hit: 20 damage
                HitResolution resolution1 = _hitResolver.Resolve(candidate, _pistol);
                DamageResult result1 = _healthService.ApplyDamage(resolution1.DamageRequest);

                Assert.That(result1.Accepted, Is.True);
                Assert.That(result1.AmountApplied, Is.EqualTo(20));
                Assert.That(_healthService.Read(ZombieId).CurrentHealth, Is.EqualTo(80));
                Assert.That(damageEvents.Count, Is.EqualTo(1));

                // Duplicate attack attempt with the EXACT SAME HitId (e.g. network glitch or duplicated physics trigger)
                HitResolution resolutionDuplicate = _hitResolver.Resolve(candidate, _pistol);
                DamageResult resultDuplicate = _healthService.ApplyDamage(resolutionDuplicate.DamageRequest);

                // Must be rejected as DuplicateHit
                Assert.That(resultDuplicate.Accepted, Is.False);
                Assert.That(resultDuplicate.RejectionReason, Is.EqualTo(DamageRejectionReason.DuplicateHit));
                Assert.That(resultDuplicate.AmountApplied, Is.EqualTo(0));

                // Invariant: Zombie health must remain strictly at 80, and zero duplicate events dispatched
                Assert.That(_healthService.Read(ZombieId).CurrentHealth, Is.EqualTo(80));
                Assert.That(damageEvents.Count, Is.EqualTo(1));
            }
        }

        [Test]
        public void CombatLoop_ShotgunMultiPelletSpread_GeneratesUniqueHitIds_AllPelletsInflictDamageWithoutDuplicateRejection()
        {
            List<DamageAppliedEvent> damageEvents = new List<DamageAppliedEvent>();

            using (_eventBus.Subscribe<DamageAppliedEvent>(e => damageEvents.Add(e)))
            {
                // Shotgun has 6 pellets per blast (15 damage each)
                List<HitCandidate> pellets = new List<HitCandidate>();
                for (int i = 0; i < 6; i++)
                {
                    pellets.Add(new HitCandidate(PlayerId, ZombieId, HitZone.Body));
                }

                FireCommand shotgunCommand = new FireCommand(PlayerId, _shotgun, pellets);
                FireResult result = _combatService.TryFire(shotgunCommand);

                Assert.That(result.Success, Is.True);
                Assert.That(result.RemainingMagazineAmmo, Is.EqualTo(5));
                Assert.That(result.HitResolutions.Count, Is.EqualTo(6));
                Assert.That(result.DamageResults.Count, Is.EqualTo(6));

                // Verify every single pellet received a unique HitId
                HashSet<HitId> seenHitIds = new HashSet<HitId>();
                for (int i = 0; i < result.HitResolutions.Count; i++)
                {
                    HitResolution pelletRes = result.HitResolutions[i];
                    Assert.That(pelletRes.Status, Is.EqualTo(HitResolutionStatus.Accepted));
                    Assert.That(seenHitIds.Add(pelletRes.HitId), Is.True, $"Pellet {i} did not have a unique HitId.");

                    DamageResult damRes = result.DamageResults[i];
                    Assert.That(damRes.Accepted, Is.True, $"Pellet {i} was incorrectly rejected as duplicate.");
                    Assert.That(damRes.AmountApplied, Is.EqualTo(15));
                }

                // Total damage applied: 6 * 15 = 90. Zombie remaining health: 100 - 90 = 10.
                Assert.That(_healthService.Read(ZombieId).CurrentHealth, Is.EqualTo(10));
                Assert.That(damageEvents.Count, Is.EqualTo(6));
            }
        }

        [Test]
        public void CombatLoop_PlayerDodging_GrantsImmunity_RejectsIncomingDamage()
        {
            List<DamageAppliedEvent> damageEvents = new List<DamageAppliedEvent>();

            using (_eventBus.Subscribe<DamageAppliedEvent>(e => damageEvents.Add(e)))
            {
                // Player triggers dodge
                _clock.Advance(0.01f);
                _inputSource.SetFrame(new GameplayInputFrame(
                    moveDirection: new Vector2D(1f, 0f),
                    aimDirection: Vector2D.Zero,
                    firePressed: false,
                    fireHeld: false,
                    dodgePressed: true,
                    reloadPressed: false,
                    interactPressed: false,
                    quickSlotSelect: 0,
                    activeDevice: InputDeviceType.KeyboardMouse));

                _playerMotor.Tick(_inputGateway.ReadFrame());

                Assert.That(_playerMotor.CurrentState, Is.EqualTo(PlayerActionState.Dodging));

                // Dodge begins temporary immunity in health system for dodge duration
                bool immunityGranted = _healthService.TryBeginImmunity(
                    PlayerId,
                    new ImmunityRequest(0.35f, ImmunityReason.Dodge));
                Assert.That(immunityGranted, Is.True);

                // Zombie attempts to damage player during dodge
                DamageRequest zombieAttack = new DamageRequest(
                    HitResolver.GenerateHitId(),
                    ZombieId,
                    PlayerId,
                    amount: 25,
                    staggerAmount: 5f,
                    cause: DamageCause.Melee,
                    canInterrupt: false);

                DamageResult attackResult = _healthService.ApplyDamage(zombieAttack);

                // Damage must be rejected by immunity
                Assert.That(attackResult.Accepted, Is.False);
                Assert.That(attackResult.RejectionReason, Is.EqualTo(DamageRejectionReason.Immune));
                Assert.That(_healthService.Read(PlayerId).CurrentHealth, Is.EqualTo(100));
                Assert.That(damageEvents.Count, Is.EqualTo(0));

                // Advance clock past dodge duration
                _clock.Advance(0.4f);
                Assert.That(_healthService.Read(PlayerId).IsImmune, Is.False);

                // Zombie attacks again after immunity has expired
                DamageRequest postDodgeAttack = new DamageRequest(
                    HitResolver.GenerateHitId(),
                    ZombieId,
                    PlayerId,
                    amount: 25,
                    staggerAmount: 5f,
                    cause: DamageCause.Melee,
                    canInterrupt: false);

                DamageResult postDodgeResult = _healthService.ApplyDamage(postDodgeAttack);

                Assert.That(postDodgeResult.Accepted, Is.True);
                Assert.That(postDodgeResult.AmountApplied, Is.EqualTo(25));
                Assert.That(_healthService.Read(PlayerId).CurrentHealth, Is.EqualTo(75));
                Assert.That(damageEvents.Count, Is.EqualTo(1));
            }
        }

        [Test]
        public void CombatLoop_InputGatewayLocked_SuppressesMovementAndFiring()
        {
            _inputGateway.SetInputLocked(true);
            Assert.That(_inputGateway.IsLocked, Is.True);

            _inputSource.SetFrame(new GameplayInputFrame(
                moveDirection: new Vector2D(1f, 1f),
                aimDirection: new Vector2D(1f, 0f),
                firePressed: true,
                fireHeld: true,
                dodgePressed: false,
                reloadPressed: false,
                interactPressed: false,
                quickSlotSelect: 0,
                activeDevice: InputDeviceType.KeyboardMouse));

            GameplayInputFrame frame = _inputGateway.ReadFrame();

            // When locked, gateway returns empty frame
            Assert.That(frame.MoveDirection, Is.EqualTo(Vector2D.Zero));
            Assert.That(frame.AimDirection, Is.EqualTo(Vector2D.Zero));
            Assert.That(frame.FirePressed, Is.False);

            _playerMotor.Tick(frame);
            Assert.That(_playerMotor.Position, Is.EqualTo(Vector2D.Zero));
            Assert.That(_playerMotor.Velocity, Is.EqualTo(Vector2D.Zero));
            Assert.That(_playerMotor.CurrentState, Is.EqualTo(PlayerActionState.Exploring));
            Assert.That(_combatService.GetMagazineAmmo(PlayerId, _pistol.Id), Is.EqualTo(10));
        }

        [Test]
        public void CombatLoop_EventBus_SupportsMultipleSubscribersAndCleanUnsubscribe()
        {
            int observer1Count = 0;
            int observer2Count = 0;

            IDisposable sub1 = _eventBus.Subscribe<DamageAppliedEvent>(_ => observer1Count++);
            IDisposable sub2 = _eventBus.Subscribe<DamageAppliedEvent>(_ => observer2Count++);

            // Fire 1 shot: both observers receive the event
            _combatService.TryFire(new FireCommand(PlayerId, _pistol, new HitCandidate(PlayerId, ZombieId, HitZone.Body)));

            Assert.That(observer1Count, Is.EqualTo(1));
            Assert.That(observer2Count, Is.EqualTo(1));

            // Dispose sub1: sub2 continues receiving events, sub1 stops
            sub1.Dispose();

            _clock.Advance(0.6f); // advance past cooldown
            _combatService.TryFire(new FireCommand(PlayerId, _pistol, new HitCandidate(PlayerId, ZombieId, HitZone.Body)));

            Assert.That(observer1Count, Is.EqualTo(1));
            Assert.That(observer2Count, Is.EqualTo(2));

            sub2.Dispose();
        }

        // ---------------- Helpers & Test Doubles ----------------

        private sealed class HealthEventBusBridge : IDisposable
        {
            private readonly IHealthService _healthService;
            private readonly IEventBus _eventBus;

            public HealthEventBusBridge(IHealthService healthService, IEventBus eventBus)
            {
                _healthService = healthService ?? throw new ArgumentNullException(nameof(healthService));
                _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));

                _healthService.DamageApplied += OnDamageApplied;
                _healthService.EntityDied += OnEntityDied;
                _healthService.HealthHealed += OnHealthHealed;
            }

            private void OnDamageApplied(DamageAppliedEvent evt) => _eventBus.Publish(evt);
            private void OnEntityDied(EntityDiedEvent evt) => _eventBus.Publish(evt);
            private void OnHealthHealed(HealthHealedEvent evt) => _eventBus.Publish(evt);

            public void Dispose()
            {
                _healthService.DamageApplied -= OnDamageApplied;
                _healthService.EntityDied -= OnEntityDied;
                _healthService.HealthHealed -= OnHealthHealed;
            }
        }

        private sealed class MockInputSource : IInputSource
        {
            private GameplayInputFrame _frame = GameplayInputFrame.Empty;

            public bool IsConnected { get; set; } = true;

            public void SetFrame(GameplayInputFrame frame) => _frame = frame;

            public GameplayInputFrame Poll() => _frame;
        }

        private sealed class ManualIntegrationClock : ICombatClock, IHealthClock, IPlayerClock
        {
            public float Now { get; private set; }
            public float DeltaTime { get; private set; } = 0.1f;

            public void Advance(float delta)
            {
                DeltaTime = delta;
                Now += delta;
            }
        }
    }
}
