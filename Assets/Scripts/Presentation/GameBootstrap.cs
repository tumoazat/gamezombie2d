using UnityEngine;
using GameZombie.Domain.Events;
using GameZombie.Domain.Health;
using GameZombie.Domain.Combat;
using GameZombie.Domain.Inventory;
using GameZombie.Domain.AI;
using GameZombie.Domain.Environment;

namespace GameZombie.Presentation
{
    /// <summary>
    /// Foundation Game Bootstrap strictly implementing ADR-0001:
    /// - Manages domain services lifetime
    /// - Initializes EventBus, HealthService, InventoryService, CombatService, AttackTokenBucket
    /// - Preserves service boundaries and injects into scene presenters
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class GameBootstrap : MonoBehaviour
    {
        public static GameBootstrap Instance { get; private set; }

        public EventBus EventBus { get; private set; }
        public HealthService HealthService { get; private set; }
        public ItemCatalog ItemCatalog { get; private set; }
        public InventoryService InventoryService { get; private set; }
        public CraftingAndUpgradeService CraftingAndUpgradeService { get; private set; }
        public ExtractionAndSessionLoopLogic ExtractionSessionService { get; private set; }
        public CombatService CombatService { get; private set; }
        public AttackTokenBucket AttackTokenBucket { get; private set; }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);

            Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 0;

            InitializeServices();
        }

        private void OnDestroy()
        {
            if (HealthService != null)
            {
                HealthService.DamageApplied -= HandleDamageApplied;
                HealthService.EntityDied -= HandleEntityDied;
                HealthService.HealthHealed -= HandleHealthHealed;
            }

            if (Instance == this)
            {
                EventBus?.Clear();
                Instance = null;
            }
        }

        private void InitializeServices()
        {
            // 1. Foundation: EventBus
            EventBus = new EventBus();

            // 2. Health & Clock
            UnityPlayerClock playerClock = GetComponent<UnityPlayerClock>() ?? gameObject.AddComponent<UnityPlayerClock>();
            HealthService = new HealthService(playerClock);
            HealthService.DamageApplied += HandleDamageApplied;
            HealthService.EntityDied += HandleEntityDied;
            HealthService.HealthHealed += HandleHealthHealed;

            // 3. Inventory & Items (ADR-0005 stable data catalog)
            ItemCatalog = new ItemCatalog();
            PopulateItemCatalog(ItemCatalog);
            CraftingAndUpgradeService.EnsurePhase4CatalogItems(ItemCatalog);
            ExtractionAndSessionLoopLogic.EnsureEscapeKeyCatalogItem(ItemCatalog);
            InventoryService = new InventoryService(ItemCatalog, 12);
            CraftingAndUpgradeService = new CraftingAndUpgradeService(EventBus);
            ExtractionSessionService = new ExtractionAndSessionLoopLogic("gate.final_escape.01", EventBus);

            // 4. Combat & Weapons (ADR-0008 hit resolution)
            HitResolver hitResolver = new HitResolver();
            CombatService = new CombatService(HealthService, hitResolver, playerClock, InventoryService, EventBus);

            // 5. Enemy AI (ADR-0009 attack token bucket)
            AttackTokenBucket = new AttackTokenBucket();

            Debug.Log("[GameBootstrap] All domain services successfully initialized.");
        }

        private void HandleDamageApplied(DamageAppliedEvent evt) => EventBus?.Publish(evt);

        private void HandleEntityDied(EntityDiedEvent evt)
        {
            if (evt.Entity.Value == "entity.player")
            {
                ExtractionSessionService?.NotifyPlayerDied(evt.Entity);
            }

            EventBus?.Publish(evt);
        }

        private void HandleHealthHealed(HealthHealedEvent evt) => EventBus?.Publish(evt);

        private static void PopulateItemCatalog(ItemCatalog catalog)
        {
            catalog.Register(new ItemDefinition(new ItemId("ammo.handgun"), "Handgun Ammo", ItemCategory.Ammo, 120));
            catalog.Register(new ItemDefinition(new ItemId("ammo.shotgun"), "Shotgun Shells", ItemCategory.Ammo, 40));
            catalog.Register(new ItemDefinition(new ItemId("ammo.smg"), "SMG Ammo", ItemCategory.Ammo, 150));
            catalog.Register(new ItemDefinition(new ItemId("ammo.rifle"), "Rifle Ammo", ItemCategory.Ammo, 60));
            catalog.Register(new ItemDefinition(new ItemId("medkit.small"), "Small Medkit", ItemCategory.Consumable, 5));
            catalog.Register(new ItemDefinition(new ItemId("mat.scrap_metal"), "Scrap Metal", ItemCategory.Material, 99));
        }
    }
}
