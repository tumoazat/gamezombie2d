using System.Collections.Generic;
using NUnit.Framework;
using GameZombie.Domain.Combat;
using GameZombie.Domain.Events;
using GameZombie.Domain.Health;

namespace GameZombie.Tests.Unit
{
    public sealed class CombatServiceTests
    {
        private static readonly EntityId Player = new EntityId("player");
        private static readonly EntityId Zombie = new EntityId("zombie.walker");

        private ManualCombatClock _clock;
        private HealthService _healthService;
        private HitResolver _hitResolver;
        private CombatService _combatService;

        private WeaponDefinition _pistol;
        private WeaponDefinition _shotgun;

        [SetUp]
        public void SetUp()
        {
            _clock = new ManualCombatClock();
            ManualHealthClock healthClock = new ManualHealthClock();
            _healthService = new HealthService(healthClock);
            _hitResolver = new HitResolver();
            _combatService = new CombatService(_healthService, _hitResolver, _clock);

            _healthService.Register(Zombie, 200);

            _pistol = new WeaponDefinition(
                new WeaponId("weapon.pistol"),
                new ItemId("item.weapon.pistol"),
                "Service Pistol",
                fireRate: 2.0f, // 2 shots/sec -> interval = 0.5s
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
                fireRate: 1.0f, // 1 shot/sec -> interval = 1.0s
                magazineSize: 6,
                damage: 15,
                staggerAmount: 12.0f,
                range: 8.0f,
                spread: 0.25f,
                reloadDuration: 0.4f, // 0.4s per shell
                ammoType: AmmoType.ShotgunShell,
                fireMode: FireMode.PelletSpread,
                reloadType: ReloadType.PerShell,
                pelletsPerShot: 6);
        }

        [Test]
        public void Firing_ConsumesAmmo_AndRespectsFireRateInterval()
        {
            _combatService.InitializeWeapon(Player, _pistol, initialMagazineAmmo: 10, initialReserveAmmo: 20);
            _clock.Now = 0.0f;

            // 1st shot at T = 0.0s
            FireResult shot1 = _combatService.TryFire(new FireCommand(Player, _pistol));
            Assert.That(shot1.Success, Is.True);
            Assert.That(shot1.RemainingMagazineAmmo, Is.EqualTo(9));
            Assert.That(_combatService.GetMagazineAmmo(Player, _pistol.Id), Is.EqualTo(9));

            // Immediate 2nd shot at T = 0.0s should be blocked by cooldown
            FireResult shot2 = _combatService.TryFire(new FireCommand(Player, _pistol));
            Assert.That(shot2.Success, Is.False);
            Assert.That(shot2.RejectionReason, Is.EqualTo(FireRejectionReason.Cooldown));
            Assert.That(shot2.RemainingMagazineAmmo, Is.EqualTo(9)); // ammo not consumed

            // Advance clock to T = 0.3s (still within 0.5s interval)
            _clock.Now = 0.3f;
            FireResult shot3 = _combatService.TryFire(new FireCommand(Player, _pistol));
            Assert.That(shot3.Success, Is.False);
            Assert.That(shot3.RejectionReason, Is.EqualTo(FireRejectionReason.Cooldown));
            Assert.That(shot3.RemainingMagazineAmmo, Is.EqualTo(9));

            // Advance clock to T = 0.5s (fire interval elapsed)
            _clock.Now = 0.5f;
            FireResult shot4 = _combatService.TryFire(new FireCommand(Player, _pistol));
            Assert.That(shot4.Success, Is.True);
            Assert.That(shot4.RemainingMagazineAmmo, Is.EqualTo(8));

            // Deplete magazine to 0
            _combatService.SetAmmo(Player, _pistol.Id, magazineAmmo: 0, reserveAmmo: 20);
            _clock.Now = 1.5f;
            FireResult emptyShot = _combatService.TryFire(new FireCommand(Player, _pistol));
            Assert.That(emptyShot.Success, Is.False);
            Assert.That(emptyShot.RejectionReason, Is.EqualTo(FireRejectionReason.OutOfAmmo));
        }

        [Test]
        public void Reloading_FillsMagazineProperly()
        {
            _combatService.InitializeWeapon(Player, _pistol, initialMagazineAmmo: 2, initialReserveAmmo: 20);

            // Full magazine reload should add 8 rounds (10 - 2) and deduct from reserve
            ReloadResult result = _combatService.TryReload(new ReloadCommand(Player, _pistol));

            Assert.That(result.Success, Is.True);
            Assert.That(result.AmmoAdded, Is.EqualTo(8));
            Assert.That(result.NewMagazineAmmo, Is.EqualTo(10));
            Assert.That(result.RemainingReserveAmmo, Is.EqualTo(12));
            Assert.That(_combatService.GetMagazineAmmo(Player, _pistol.Id), Is.EqualTo(10));
            Assert.That(_combatService.GetReserveAmmo(Player, _pistol.Id), Is.EqualTo(12));

            // Reload when already full should be rejected
            ReloadResult fullResult = _combatService.TryReload(new ReloadCommand(Player, _pistol));
            Assert.That(fullResult.Success, Is.False);
            Assert.That(fullResult.RejectionReason, Is.EqualTo(ReloadRejectionReason.MagazineFull));

            // Reload when reserve has fewer rounds than magazine capacity
            _combatService.SetAmmo(Player, _pistol.Id, magazineAmmo: 4, reserveAmmo: 3);
            ReloadResult partialResult = _combatService.TryReload(new ReloadCommand(Player, _pistol));
            Assert.That(partialResult.Success, Is.True);
            Assert.That(partialResult.AmmoAdded, Is.EqualTo(3));
            Assert.That(partialResult.NewMagazineAmmo, Is.EqualTo(7));
            Assert.That(partialResult.RemainingReserveAmmo, Is.EqualTo(0));

            // Reload when reserve is empty should be rejected
            ReloadResult emptyResult = _combatService.TryReload(new ReloadCommand(Player, _pistol));
            Assert.That(emptyResult.Success, Is.False);
            Assert.That(emptyResult.RejectionReason, Is.EqualTo(ReloadRejectionReason.NoReserveAmmo));
        }

        [Test]
        public void ShotgunShellReload_IncrementsCorrectly()
        {
            _combatService.InitializeWeapon(Player, _shotgun, initialMagazineAmmo: 2, initialReserveAmmo: 10);

            // 1st shell reload
            ReloadResult shell1 = _combatService.TryReload(new ReloadCommand(Player, _shotgun));
            Assert.That(shell1.Success, Is.True);
            Assert.That(shell1.AmmoAdded, Is.EqualTo(1));
            Assert.That(shell1.NewMagazineAmmo, Is.EqualTo(3));
            Assert.That(shell1.RemainingReserveAmmo, Is.EqualTo(9));
            Assert.That(_combatService.GetMagazineAmmo(Player, _shotgun.Id), Is.EqualTo(3));

            // 2nd shell reload
            ReloadResult shell2 = _combatService.TryReload(new ReloadCommand(Player, _shotgun));
            Assert.That(shell2.Success, Is.True);
            Assert.That(shell2.AmmoAdded, Is.EqualTo(1));
            Assert.That(shell2.NewMagazineAmmo, Is.EqualTo(4));
            Assert.That(shell2.RemainingReserveAmmo, Is.EqualTo(8));
            Assert.That(_combatService.GetMagazineAmmo(Player, _shotgun.Id), Is.EqualTo(4));

            // Load 2 more shells to fill magazine to capacity (6)
            _combatService.TryReload(new ReloadCommand(Player, _shotgun)); // 5
            _combatService.TryReload(new ReloadCommand(Player, _shotgun)); // 6
            Assert.That(_combatService.GetMagazineAmmo(Player, _shotgun.Id), Is.EqualTo(6));
            Assert.That(_combatService.GetReserveAmmo(Player, _shotgun.Id), Is.EqualTo(6));

            // 5th attempt when magazine is full
            ReloadResult fullShell = _combatService.TryReload(new ReloadCommand(Player, _shotgun));
            Assert.That(fullShell.Success, Is.False);
            Assert.That(fullShell.RejectionReason, Is.EqualTo(ReloadRejectionReason.MagazineFull));
        }

        [Test]
        public void DamageRequest_IncludesProperHitZoneCalculation_AndUniqueHitId()
        {
            // Base damage = 20
            // Body: 1.0x -> 20
            HitCandidate bodyHit = new HitCandidate(Player, Zombie, HitZone.Body);
            HitResolution bodyRes = _hitResolver.Resolve(bodyHit, _pistol);
            Assert.That(bodyRes.Status, Is.EqualTo(HitResolutionStatus.Accepted));
            Assert.That(bodyRes.Damage, Is.EqualTo(20));
            Assert.That(bodyRes.DamageRequest.Amount, Is.EqualTo(20));
            Assert.That(bodyRes.DamageRequest.HitId.IsValid, Is.True);

            // Head: 1.5x -> 30
            HitCandidate headHit = new HitCandidate(Player, Zombie, HitZone.Head);
            HitResolution headRes = _hitResolver.Resolve(headHit, _pistol);
            Assert.That(headRes.Status, Is.EqualTo(HitResolutionStatus.Accepted));
            Assert.That(headRes.Damage, Is.EqualTo(30));
            Assert.That(headRes.DamageRequest.Amount, Is.EqualTo(30));
            Assert.That(headRes.DamageRequest.HitId.IsValid, Is.True);

            // Weakpoint: 2.5x -> 50
            HitCandidate weakpointHit = new HitCandidate(Player, Zombie, HitZone.WeakPoint);
            HitResolution weakpointRes = _hitResolver.Resolve(weakpointHit, _pistol);
            Assert.That(weakpointRes.Status, Is.EqualTo(HitResolutionStatus.Accepted));
            Assert.That(weakpointRes.Damage, Is.EqualTo(50));
            Assert.That(weakpointRes.DamageRequest.Amount, Is.EqualTo(50));
            Assert.That(weakpointRes.DamageRequest.HitId.IsValid, Is.True);

            // Distinct HitIds prevent duplicate rejection between separate pellets / shots
            Assert.That(bodyRes.HitId, Is.Not.EqualTo(headRes.HitId));
            Assert.That(headRes.HitId, Is.Not.EqualTo(weakpointRes.HitId));

            // Verify DamageRequests apply to HealthService without duplicate rejections
            DamageResult healthDam1 = _healthService.ApplyDamage(bodyRes.DamageRequest);
            DamageResult healthDam2 = _healthService.ApplyDamage(headRes.DamageRequest);
            DamageResult healthDam3 = _healthService.ApplyDamage(weakpointRes.DamageRequest);

            Assert.That(healthDam1.Accepted, Is.True);
            Assert.That(healthDam2.Accepted, Is.True);
            Assert.That(healthDam3.Accepted, Is.True);
            // 200 - 20 - 30 - 50 = 100
            Assert.That(_healthService.Read(Zombie).CurrentHealth, Is.EqualTo(100));

            // Duplicate submission of identical HitId is correctly rejected by HealthService
            DamageResult dupDam = _healthService.ApplyDamage(weakpointRes.DamageRequest);
            Assert.That(dupDam.Accepted, Is.False);
            Assert.That(dupDam.RejectionReason, Is.EqualTo(DamageRejectionReason.DuplicateHit));
            Assert.That(_healthService.Read(Zombie).CurrentHealth, Is.EqualTo(100));
        }

        [Test]
        public void TryFire_WithTargetCandidate_OrchestratesHitResolutionAndHealthService()
        {
            _combatService.InitializeWeapon(Player, _pistol, initialMagazineAmmo: 10, initialReserveAmmo: 20);

            // Weakpoint hit via TryFire
            HitCandidate candidate = new HitCandidate(Player, Zombie, HitZone.WeakPoint);
            FireCommand command = new FireCommand(Player, _pistol, candidate);

            FireResult result = _combatService.TryFire(command);

            Assert.That(result.Success, Is.True);
            Assert.That(result.RemainingMagazineAmmo, Is.EqualTo(9));
            Assert.That(result.HitResolutions.Count, Is.EqualTo(1));
            Assert.That(result.HitResolutions[0].Damage, Is.EqualTo(50));
            Assert.That(result.DamageResults.Count, Is.EqualTo(1));
            Assert.That(result.DamageResults[0].Accepted, Is.True);
            Assert.That(result.DamageResults[0].AmountApplied, Is.EqualTo(50));
            Assert.That(_healthService.Read(Zombie).CurrentHealth, Is.EqualTo(150));
        }

        [Test]
        public void HitResolver_BlockedOrInvulnerableTarget_ProducesNoDamageRequest()
        {
            HitCandidate blockedCandidate = new HitCandidate(
                default(HitId), Player, Zombie, HitZone.Head, distance: 5f, isBlocked: true, isWeakPoint: false);

            HitResolution res = _hitResolver.Resolve(blockedCandidate, _pistol);

            Assert.That(res.Status, Is.EqualTo(HitResolutionStatus.Blocked));
            Assert.That(res.Damage, Is.Zero);
            Assert.That(res.DamageRequest.HitId.IsValid, Is.False);

            // Invulnerable target runtime data
            TargetRuntimeData invulnerableData = new TargetRuntimeData(resistance: 0f, isInvulnerable: true);
            HitCandidate normalCandidate = new HitCandidate(Player, Zombie, HitZone.Head);
            HitResolution invulRes = _hitResolver.Resolve(normalCandidate, _pistol, invulnerableData);

            Assert.That(invulRes.Status, Is.EqualTo(HitResolutionStatus.Blocked));
            Assert.That(invulRes.Damage, Is.Zero);
        }

        [Test]
        public void HitResolver_TargetResistance_ReducesDamage()
        {
            // Base 20 damage on Body (1.0x). 25% resistance => 15 damage
            TargetRuntimeData armoredData = new TargetRuntimeData(resistance: 0.25f, isInvulnerable: false);
            HitCandidate candidate = new HitCandidate(Player, Zombie, HitZone.Body);

            HitResolution res = _hitResolver.Resolve(candidate, _pistol, armoredData);

            Assert.That(res.Status, Is.EqualTo(HitResolutionStatus.Accepted));
            Assert.That(res.Damage, Is.EqualTo(15));
            Assert.That(res.DamageRequest.Amount, Is.EqualTo(15));
        }

        [Test]
        public void Shotgun_MultiPelletBlast_EmitsUniqueHitIdsAndAppliesDamage()
        {
            _combatService.InitializeWeapon(Player, _shotgun, initialMagazineAmmo: 6, initialReserveAmmo: 12);

            // 6 pellets hitting Zombie
            List<HitCandidate> pellets = new List<HitCandidate>();
            for (int i = 0; i < 6; i++)
            {
                pellets.Add(new HitCandidate(Player, Zombie, HitZone.Body));
            }

            FireCommand blastCommand = new FireCommand(Player, _shotgun, pellets);
            FireResult result = _combatService.TryFire(blastCommand);

            Assert.That(result.Success, Is.True);
            Assert.That(result.RemainingMagazineAmmo, Is.EqualTo(5));
            Assert.That(result.HitResolutions.Count, Is.EqualTo(6));

            HashSet<HitId> seenHitIds = new HashSet<HitId>();
            for (int i = 0; i < result.HitResolutions.Count; i++)
            {
                HitResolution pelletRes = result.HitResolutions[i];
                Assert.That(pelletRes.Status, Is.EqualTo(HitResolutionStatus.Accepted));
                Assert.That(pelletRes.Damage, Is.EqualTo(15));
                Assert.That(seenHitIds.Add(pelletRes.HitId), Is.True, "Each pellet must have a unique HitId.");
            }

            // 6 pellets * 15 damage = 90 damage. Target started with 200 health -> 110 health remaining
            Assert.That(_healthService.Read(Zombie).CurrentHealth, Is.EqualTo(110));
        }

        [Test]
        public void CombatService_WithReserveAmmoProvider_RequestsConsumptionFromProvider()
        {
            MockAmmoProvider provider = new MockAmmoProvider();
            provider.SetReserve(Player, AmmoType.Handgun, 30);

            CombatService customService = new CombatService(_healthService, _hitResolver, _clock, provider);
            customService.InitializeWeapon(Player, _pistol, initialMagazineAmmo: 3, initialReserveAmmo: 0);

            ReloadResult reloadRes = customService.TryReload(new ReloadCommand(Player, _pistol));

            Assert.That(reloadRes.Success, Is.True);
            Assert.That(reloadRes.AmmoAdded, Is.EqualTo(7));
            Assert.That(reloadRes.NewMagazineAmmo, Is.EqualTo(10));
            Assert.That(provider.GetReserveAmmo(Player, AmmoType.Handgun), Is.EqualTo(23));
        }

        [Test]
        public void CombatService_CancelReload_ResetsReloadingState()
        {
            _combatService.InitializeWeapon(Player, _pistol, initialMagazineAmmo: 2, initialReserveAmmo: 20);
            _combatService.TryReload(new ReloadCommand(Player, _pistol));

            Assert.That(_combatService.IsReloading(Player, _pistol.Id), Is.True);

            bool cancelled = _combatService.CancelReload(Player, _pistol.Id);
            Assert.That(cancelled, Is.True);
            Assert.That(_combatService.IsReloading(Player, _pistol.Id), Is.False);
        }

        [Test]
        public void CombatService_PublishesWeaponFiredAndHitResolvedEvents_OnlyForCommittedResults()
        {
            EventBus eventBus = new EventBus();
            CombatService busCombat = new CombatService(_healthService, _hitResolver, _clock, null, eventBus);
            busCombat.InitializeWeapon(Player, _shotgun, initialMagazineAmmo: 2, initialReserveAmmo: 6);

            List<WeaponFiredEvent> busFireEvents = new List<WeaponFiredEvent>();
            List<CombatHitResolvedEvent> busHitEvents = new List<CombatHitResolvedEvent>();
            List<WeaponFiredEvent> directFireEvents = new List<WeaponFiredEvent>();
            List<CombatHitResolvedEvent> directHitEvents = new List<CombatHitResolvedEvent>();

            busCombat.WeaponFired += e => directFireEvents.Add(e);
            busCombat.HitResolved += e => directHitEvents.Add(e);

            using (eventBus.Subscribe<WeaponFiredEvent>(e => busFireEvents.Add(e)))
            using (eventBus.Subscribe<CombatHitResolvedEvent>(e => busHitEvents.Add(e)))
            {
                // 1. Successful shot with one accepted hit and one blocked hit
                _clock.Now = 0f;
                List<HitCandidate> candidates = new List<HitCandidate>
                {
                    new HitCandidate(Player, Zombie, HitZone.Head),
                    new HitCandidate(default(HitId), Player, Zombie, HitZone.Body, isBlocked: true)
                };
                FireResult result = busCombat.TryFire(new FireCommand(Player, _shotgun, candidates));
                Assert.That(result.Success, Is.True);

                Assert.That(busFireEvents.Count, Is.EqualTo(1));
                Assert.That(directFireEvents.Count, Is.EqualTo(1));
                Assert.That(busFireEvents[0].AmmoType, Is.EqualTo(AmmoType.ShotgunShell));
                Assert.That(busFireEvents[0].FireMode, Is.EqualTo(FireMode.PelletSpread));
                Assert.That(busFireEvents[0].RemainingMagazineAmmo, Is.EqualTo(1));

                Assert.That(busHitEvents.Count, Is.EqualTo(2));
                Assert.That(directHitEvents.Count, Is.EqualTo(2));
                Assert.That(busHitEvents[0].DamageAccepted, Is.True);
                Assert.That(busHitEvents[0].Resolution.Status, Is.EqualTo(HitResolutionStatus.Accepted));
                Assert.That(busHitEvents[1].DamageAccepted, Is.False);
                Assert.That(busHitEvents[1].Resolution.Status, Is.EqualTo(HitResolutionStatus.Blocked));

                // 2. Rejected shot on cooldown must NOT emit WeaponFiredEvent
                FireResult cooldownReject = busCombat.TryFire(new FireCommand(Player, _shotgun));
                Assert.That(cooldownReject.Success, Is.False);
                Assert.That(busFireEvents.Count, Is.EqualTo(1));
                Assert.That(directFireEvents.Count, Is.EqualTo(1));
            }
        }

        private sealed class MockAmmoProvider : IReserveAmmoProvider
        {
            private readonly Dictionary<(EntityId, AmmoType), int> _ammo = new Dictionary<(EntityId, AmmoType), int>();

            public void SetReserve(EntityId entity, AmmoType ammoType, int amount)
            {
                _ammo[(entity, ammoType)] = amount;
            }

            public int GetReserveAmmo(EntityId entity, AmmoType ammoType)
            {
                return _ammo.TryGetValue((entity, ammoType), out int val) ? val : 0;
            }

            public int ConsumeAmmo(EntityId entity, AmmoType ammoType, int requestedAmount)
            {
                int current = GetReserveAmmo(entity, ammoType);
                int consumed = System.Math.Min(current, requestedAmount);
                _ammo[(entity, ammoType)] = current - consumed;
                return consumed;
            }
        }

        private sealed class ManualCombatClock : ICombatClock
        {
            public float Now { get; set; }
        }

        private sealed class ManualHealthClock : IHealthClock
        {
            public float Now { get; set; }
        }
    }
}
