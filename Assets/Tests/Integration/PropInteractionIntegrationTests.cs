using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using GameZombie.Domain.Combat;
using GameZombie.Domain.Environment;
using GameZombie.Domain.Events;
using GameZombie.Domain.Health;
using GameZombie.Domain.Inventory;
using GameZombie.Presentation;
using DomainEntityId = GameZombie.Domain.Health.EntityId;

namespace GameZombie.Tests.Integration
{
    [TestFixture]
    public sealed class PropInteractionIntegrationTests
    {
        private readonly List<UnityEngine.Object> _createdObjects = new List<UnityEngine.Object>();
        private ManualClock _clock;
        private HealthService _healthService;
        private EventBus _eventBus;
        private ItemCatalog _catalog;
        private InventoryService _inventoryService;

        [SetUp]
        public void SetUp()
        {
            _clock = new ManualClock();
            _healthService = new HealthService(_clock);
            _eventBus = new EventBus();

            _catalog = new ItemCatalog();
            _catalog.Register(new ItemDefinition(new ItemId("ammo.handgun"), "Handgun Ammo", ItemCategory.Ammo, maxStack: 120));
            _catalog.Register(new ItemDefinition(new ItemId("medkit.small"), "Small Medkit", ItemCategory.Consumable, maxStack: 5));
            _inventoryService = new InventoryService(_catalog, slotCapacity: 2);
        }

        [TearDown]
        public void TearDown()
        {
            _eventBus?.Clear();
            for (int i = _createdObjects.Count - 1; i >= 0; i--)
            {
                if (_createdObjects[i] != null)
                {
                    UnityEngine.Object.DestroyImmediate(_createdObjects[i]);
                }
            }
            _createdObjects.Clear();
        }

        [Test]
        public void ExplosiveBarrel_DetonatesViaPhysics2DOverlapCircle_DamagesNearbyActorsAndSpawnsVfx()
        {
            Sprite impactSprite = CreateDummySprite("VFX_Impact_Test");
            Sprite explosionSprite = CreateDummySprite("VFX_Explosion_Test");
            GameObject vfxGo = CreateGameObject("VfxSystem");
            VfxPresenter vfx = vfxGo.AddComponent<VfxPresenter>();
            vfx.SetSprites(null, null, null, new[] { impactSprite }, Array.Empty<Sprite>(), null);
            vfx.SetExplosionSprites(new[] { explosionSprite });
            vfx.Bind(_eventBus);

            GameObject playerGo = CreateActorWithCollider("Player", Vector3.zero, out _);
            PlayerPresenter player = playerGo.AddComponent<PlayerPresenter>();
            InvokePrivateMethod(player, "Awake");
            _healthService.Register(player.EntityId, 100);

            GameObject nearZombieGo = CreateActorWithCollider("NearZombie", new Vector3(2.0f, 0f, 0f), out _);
            ZombiePresenter nearZombie = nearZombieGo.AddComponent<ZombiePresenter>();
            InvokePrivateMethod(nearZombie, "Awake");
            _healthService.Register(nearZombie.EntityId, 80);

            GameObject farCrateGo = CreateActorWithCollider("FarCrate", new Vector3(8.0f, 0f, 0f), out _);
            DestructibleProp farCrate = farCrateGo.AddComponent<DestructibleProp>();
            farCrate.Configure(maxHealth: 30, isExplosive: false);
            farCrate.Bind(_healthService, _eventBus, vfx);

            GameObject barrelGo = CreateActorWithCollider("Prop_Toxic_Barrel", new Vector3(0.5f, 0f, 0f), out _);
            barrelGo.AddComponent<SpriteRenderer>();
            DestructibleProp barrel = barrelGo.AddComponent<DestructibleProp>();
            barrel.Configure(maxHealth: 30, isExplosive: true, explosionRadius: 3.0f, explosionDamage: 60);
            barrel.Bind(_healthService, _eventBus, vfx);

            PropExplodedEvent? exploded = null;
            using (_eventBus.Subscribe<PropExplodedEvent>(e => exploded = e))
            {
                // First hit: non-lethal -> spawns hit impact VFX only, does not detonate
                DamageResult firstHit = _healthService.ApplyDamage(new DamageRequest(
                    new HitId("shot-barrel-1"),
                    player.EntityId,
                    barrel.EntityId,
                    amount: 10,
                    staggerAmount: 2f,
                    DamageCause.Bullet,
                    canInterrupt: false));

                Assert.That(firstHit.Accepted, Is.True);
                Assert.That(firstHit.Killed, Is.False);
                Assert.That(vfx.ActiveVfxCount, Is.EqualTo(1));
                Assert.That(exploded.HasValue, Is.False);

                // Second hit: lethal -> spawns impact VFX + triggers Physics2D explosion & explosion VFX
                DamageResult lethalHit = _healthService.ApplyDamage(new DamageRequest(
                    new HitId("shot-barrel-2"),
                    player.EntityId,
                    barrel.EntityId,
                    amount: 20,
                    staggerAmount: 5f,
                    DamageCause.Bullet,
                    canInterrupt: false));

                Assert.That(lethalHit.Accepted, Is.True);
                Assert.That(lethalHit.Killed, Is.True);

                // Nearby player & zombie inside 3.0m radius take 60 damage; far crate at 8.0m stays full HP
                Assert.That(_healthService.Read(player.EntityId).CurrentHealth, Is.EqualTo(40));
                Assert.That(_healthService.Read(nearZombie.EntityId).CurrentHealth, Is.EqualTo(20));
                Assert.That(_healthService.Read(farCrate.EntityId).CurrentHealth, Is.EqualTo(30));

                Assert.That(exploded.HasValue, Is.True);
                Assert.That(exploded.Value.AffectedTargetCount, Is.EqualTo(2));
                Assert.That(vfx.ActiveVfxCount, Is.EqualTo(3)); // 2 hit impacts + 1 explosion VFX
                Assert.That(barrel == null, Is.True, "Explosive barrel should destroy itself on death when _destroyOnDeath is true.");
            }
        }

        [Test]
        public void WoodenCrate_NonExplosiveWithRubbleSprite_SwapsSpriteAndDisablesColliderOnDeath()
        {
            Sprite intactSprite = CreateDummySprite("Crate_Intact");
            Sprite rubbleSprite = CreateDummySprite("Crate_Rubble");

            GameObject crateGo = CreateActorWithCollider("Prop_WoodenCrate", Vector3.zero, out BoxCollider2D crateCollider);
            SpriteRenderer sr = crateGo.AddComponent<SpriteRenderer>();
            sr.sprite = intactSprite;

            DestructibleProp crate = crateGo.AddComponent<DestructibleProp>();
            crate.Configure(maxHealth: 30, isExplosive: false, explosionRadius: 3.0f, explosionDamage: 60);
            crate.SetDestructionPresentation(rubbleSprite, destroyOnDeath: false);
            crate.Bind(_healthService, _eventBus);

            _healthService.ApplyDamage(new DamageRequest(
                new HitId("shot-crate-1"),
                new DomainEntityId("entity.player"),
                crate.EntityId,
                amount: 10,
                staggerAmount: 2f,
                DamageCause.Bullet,
                canInterrupt: false));

            Assert.That(_healthService.Read(crate.EntityId).CurrentHealth, Is.EqualTo(20));
            Assert.That(crateCollider.enabled, Is.True);

            _healthService.ApplyDamage(new DamageRequest(
                new HitId("shot-crate-2"),
                new DomainEntityId("entity.player"),
                crate.EntityId,
                amount: 25,
                staggerAmount: 2f,
                DamageCause.Bullet,
                canInterrupt: false));

            Assert.That(crate != null, Is.True);
            Assert.That(crate.IsDestroyed, Is.True);
            Assert.That(sr.sprite, Is.EqualTo(rubbleSprite));
            Assert.That(crateCollider.enabled, Is.False);
        }

        [Test]
        public void LootCrateProp_TryInteract_RespectsInventoryCapacityAndDestroysAfterSuccess()
        {
            GameObject playerGo = CreateGameObject("Player");
            PlayerPresenter player = playerGo.AddComponent<PlayerPresenter>();
            InvokePrivateMethod(player, "Awake");

            GameObject crateGo = CreateGameObject("Prop_Ammo_Canister");
            crateGo.AddComponent<BoxCollider2D>().isTrigger = true;
            LootCrateProp lootCrate = crateGo.AddComponent<LootCrateProp>();
            lootCrate.Configure("ammo.handgun", amount: 24, collectOnTriggerEnter: true, destroyOnCollect: true);
            lootCrate.Bind(_inventoryService, _catalog, _eventBus, _healthService);

            // Fill both inventory slots with medkits (maxStack = 5) so ammo cannot fit yet
            Assert.That(_inventoryService.TryAdd(new ItemId("medkit.small"), 10), Is.True);
            Assert.That(lootCrate.TryInteract(player.EntityId, player), Is.False);
            Assert.That(lootCrate != null, Is.True, "Crate must remain uncollected when inventory is full.");
            Assert.That(lootCrate.IsCollected, Is.False);

            // Consume 5 medkits to free one slot, then collect
            Assert.That(_inventoryService.TryConsume(new ItemId("medkit.small"), 5), Is.True);
            Assert.That(lootCrate.TryInteract(player.EntityId, player), Is.True);
            Assert.That(_inventoryService.GetTotalAmount(new ItemId("ammo.handgun")), Is.EqualTo(24));
            Assert.That(lootCrate == null, Is.True, "Ammo canister should destroy itself after successful pickup.");
        }

        [Test]
        public void LootCrateProp_OnTriggerEnter2D_GrantsLootWhenPlayerStepsIntoTrigger()
        {
            GameObject playerGo = CreateActorWithCollider("Player", new Vector3(10f, 0f, 0f), out BoxCollider2D playerCollider);
            PlayerPresenter player = playerGo.AddComponent<PlayerPresenter>();
            InvokePrivateMethod(player, "Awake");

            GameObject crateGo = CreateGameObject("Prop_Military_SupplyCrate");
            crateGo.transform.position = new Vector3(10f, 0f, 0f);
            BoxCollider2D trigger = crateGo.AddComponent<BoxCollider2D>();
            trigger.isTrigger = true;
            trigger.size = new Vector2(2f, 2f);

            LootCrateProp supplyCrate = crateGo.AddComponent<LootCrateProp>();
            supplyCrate.Configure("ammo.handgun", amount: 24, collectOnTriggerEnter: true, destroyOnCollect: false);
            supplyCrate.Bind(_inventoryService, _catalog, _eventBus, _healthService);

            // Confirm colliders overlap in 2D physics bounds and trigger callback processes pickup in EditMode
            Physics2D.SyncTransforms();
            Assert.That(trigger.bounds.Intersects(playerCollider.bounds), Is.True);
            InvokePrivateMethod(supplyCrate, "OnTriggerEnter2D", playerCollider);

            Assert.That(supplyCrate.IsCollected, Is.True);
            Assert.That(_inventoryService.GetTotalAmount(new ItemId("ammo.handgun")), Is.EqualTo(24));
            Assert.That(trigger.enabled, Is.False);
        }

        private GameObject CreateGameObject(string name)
        {
            GameObject go = new GameObject(name);
            _createdObjects.Add(go);
            return go;
        }

        private GameObject CreateActorWithCollider(string name, Vector3 position, out BoxCollider2D collider)
        {
            GameObject go = CreateGameObject(name);
            go.transform.position = position;
            collider = go.AddComponent<BoxCollider2D>();
            collider.size = new Vector2(1f, 1f);
            collider.isTrigger = false;
            return go;
        }

        private Sprite CreateDummySprite(string name)
        {
            Texture2D tex = new Texture2D(16, 16);
            tex.name = name + "_Tex";
            _createdObjects.Add(tex);

            Sprite sprite = Sprite.Create(tex, new Rect(0, 0, 16, 16), new Vector2(0.5f, 0.5f), 16f);
            sprite.name = name;
            _createdObjects.Add(sprite);
            return sprite;
        }

        private static void InvokePrivateMethod(object target, string methodName, params object[] args)
        {
            MethodInfo method = target.GetType().GetMethod(
                methodName,
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            Assert.That(method, Is.Not.Null, $"Expected method '{methodName}' on '{target.GetType().Name}'.");
            method.Invoke(target, args);
        }

        private sealed class ManualClock : IHealthClock
        {
            public float Now { get; set; }
        }
    }
}
