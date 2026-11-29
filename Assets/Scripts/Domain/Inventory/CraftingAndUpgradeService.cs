using System;
using System.Collections.Generic;
using GameZombie.Domain.Combat;
using GameZombie.Domain.Events;
using GameZombie.Domain.Health;

namespace GameZombie.Domain.Inventory
{
    public enum WeaponAttachmentType
    {
        Suppressor = 1,
        Magazine = 2,
        RedDot = 3,
        Scope = 4
    }

    public enum CraftRejectionReason
    {
        None = 0,
        InvalidRecipe = 1,
        InvalidInventory = 2,
        InsufficientScrap = 3,
        InventoryFull = 4
    }

    public enum MedkitRejectionReason
    {
        None = 0,
        InvalidEntity = 1,
        InvalidServices = 2,
        EntityDead = 3,
        AlreadyFullHealth = 4,
        NoMedkitInInventory = 5
    }

    public enum UpgradeRejectionReason
    {
        None = 0,
        InvalidWeapon = 1,
        InvalidInventory = 2,
        AlreadyInstalled = 3,
        MaxTierReached = 4,
        InsufficientMaterials = 5
    }

    public readonly struct CraftRecipeDefinition
    {
        public CraftRecipeDefinition(
            string recipeId,
            string displayName,
            int scrapCost,
            ItemId outputItemId,
            int outputAmount)
        {
            if (string.IsNullOrWhiteSpace(recipeId))
            {
                throw new ArgumentException("RecipeId cannot be empty.", nameof(recipeId));
            }

            if (scrapCost <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(scrapCost), "ScrapCost must be positive.");
            }

            if (!outputItemId.IsValid)
            {
                throw new ArgumentException("OutputItemId must be valid.", nameof(outputItemId));
            }

            if (outputAmount <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(outputAmount), "OutputAmount must be positive.");
            }

            RecipeId = recipeId.Trim();
            DisplayName = string.IsNullOrWhiteSpace(displayName) ? RecipeId : displayName;
            ScrapCost = scrapCost;
            OutputItemId = outputItemId;
            OutputAmount = outputAmount;
        }

        public string RecipeId { get; }
        public string DisplayName { get; }
        public int ScrapCost { get; }
        public ItemId OutputItemId { get; }
        public int OutputAmount { get; }
    }

    public readonly struct CraftResult
    {
        public CraftResult(
            bool success,
            CraftRejectionReason rejectionReason,
            string recipeId,
            ItemId outputItemId,
            int outputAmount,
            int scrapConsumed,
            int remainingScrap)
        {
            Success = success;
            RejectionReason = rejectionReason;
            RecipeId = recipeId ?? string.Empty;
            OutputItemId = outputItemId;
            OutputAmount = outputAmount;
            ScrapConsumed = scrapConsumed;
            RemainingScrap = remainingScrap;
        }

        public bool Success { get; }
        public CraftRejectionReason RejectionReason { get; }
        public string RecipeId { get; }
        public ItemId OutputItemId { get; }
        public int OutputAmount { get; }
        public int ScrapConsumed { get; }
        public int RemainingScrap { get; }

        public static CraftResult Successful(
            string recipeId,
            ItemId outputItemId,
            int outputAmount,
            int scrapConsumed,
            int remainingScrap)
        {
            return new CraftResult(
                true,
                CraftRejectionReason.None,
                recipeId,
                outputItemId,
                outputAmount,
                scrapConsumed,
                remainingScrap);
        }

        public static CraftResult Rejected(
            CraftRejectionReason reason,
            string recipeId = "",
            int remainingScrap = 0,
            ItemId outputItemId = default)
        {
            return new CraftResult(
                false,
                reason,
                recipeId,
                outputItemId,
                0,
                0,
                remainingScrap);
        }
    }

    public readonly struct ItemCraftedEvent
    {
        public ItemCraftedEvent(
            string recipeId,
            ItemId outputItemId,
            int outputAmount,
            int scrapConsumed,
            int remainingScrap)
        {
            RecipeId = recipeId ?? string.Empty;
            OutputItemId = outputItemId;
            OutputAmount = outputAmount;
            ScrapConsumed = scrapConsumed;
            RemainingScrap = remainingScrap;
        }

        public string RecipeId { get; }
        public ItemId OutputItemId { get; }
        public int OutputAmount { get; }
        public int ScrapConsumed { get; }
        public int RemainingScrap { get; }
    }

    public readonly struct MedkitUseResult
    {
        public MedkitUseResult(
            bool success,
            MedkitRejectionReason rejectionReason,
            int amountHealed,
            int currentHealth,
            int remainingMedkits)
        {
            Success = success;
            RejectionReason = rejectionReason;
            AmountHealed = amountHealed;
            CurrentHealth = currentHealth;
            RemainingMedkits = remainingMedkits;
        }

        public bool Success { get; }
        public MedkitRejectionReason RejectionReason { get; }
        public int AmountHealed { get; }
        public int CurrentHealth { get; }
        public int RemainingMedkits { get; }

        public static MedkitUseResult Successful(
            int amountHealed,
            int currentHealth,
            int remainingMedkits)
        {
            return new MedkitUseResult(
                true,
                MedkitRejectionReason.None,
                amountHealed,
                currentHealth,
                remainingMedkits);
        }

        public static MedkitUseResult Rejected(
            MedkitRejectionReason reason,
            int currentHealth = 0,
            int remainingMedkits = 0)
        {
            return new MedkitUseResult(
                false,
                reason,
                0,
                currentHealth,
                remainingMedkits);
        }
    }

    public readonly struct MedkitUsedEvent
    {
        public MedkitUsedEvent(
            EntityId entity,
            int amountHealed,
            int currentHealth,
            int remainingMedkits)
        {
            Entity = entity;
            AmountHealed = amountHealed;
            CurrentHealth = currentHealth;
            RemainingMedkits = remainingMedkits;
        }

        public EntityId Entity { get; }
        public int AmountHealed { get; }
        public int CurrentHealth { get; }
        public int RemainingMedkits { get; }
    }

    public readonly struct WeaponUpgradeResult
    {
        public WeaponUpgradeResult(
            bool success,
            UpgradeRejectionReason rejectionReason,
            WeaponAttachmentType attachment,
            int newTier,
            int scrapConsumed,
            bool partItemConsumed,
            WeaponDefinition upgradedWeapon)
        {
            Success = success;
            RejectionReason = rejectionReason;
            Attachment = attachment;
            NewTier = newTier;
            ScrapConsumed = scrapConsumed;
            PartItemConsumed = partItemConsumed;
            UpgradedWeapon = upgradedWeapon;
        }

        public bool Success { get; }
        public UpgradeRejectionReason RejectionReason { get; }
        public WeaponAttachmentType Attachment { get; }
        public int NewTier { get; }
        public int ScrapConsumed { get; }
        public bool PartItemConsumed { get; }
        public WeaponDefinition UpgradedWeapon { get; }

        public static WeaponUpgradeResult Successful(
            WeaponAttachmentType attachment,
            int newTier,
            int scrapConsumed,
            bool partItemConsumed,
            WeaponDefinition upgradedWeapon)
        {
            return new WeaponUpgradeResult(
                true,
                UpgradeRejectionReason.None,
                attachment,
                newTier,
                scrapConsumed,
                partItemConsumed,
                upgradedWeapon);
        }

        public static WeaponUpgradeResult Rejected(
            UpgradeRejectionReason reason,
            WeaponAttachmentType attachment,
            int currentTier = 1,
            WeaponDefinition currentWeapon = null)
        {
            return new WeaponUpgradeResult(
                false,
                reason,
                attachment,
                currentTier,
                0,
                false,
                currentWeapon);
        }
    }

    public readonly struct WeaponAttachmentInstalledEvent
    {
        public WeaponAttachmentInstalledEvent(
            EntityId owner,
            WeaponId weaponId,
            WeaponAttachmentType attachment,
            int newTier,
            WeaponDefinition upgradedWeapon)
        {
            Owner = owner;
            WeaponId = weaponId;
            Attachment = attachment;
            NewTier = newTier;
            UpgradedWeapon = upgradedWeapon;
        }

        public EntityId Owner { get; }
        public WeaponId WeaponId { get; }
        public WeaponAttachmentType Attachment { get; }
        public int NewTier { get; }
        public WeaponDefinition UpgradedWeapon { get; }
    }

    /// <summary>
    /// Pure C# Domain Service implementing:
    /// - Trimmed Field Crafting (Medkit + 3 Ammo recipes) with strict ADR-0011 atomic inventory semantics
    /// - Quick-Heal Small Medkit (+35 HP clamped to MaxHealth via IHealthService)
    /// - Workbench Gun Attachment Upgrades (Suppressor, Magazine, RedDot, Scope)
    /// </summary>
    public sealed class CraftingAndUpgradeService
    {
        public static readonly ItemId ScrapMetalId = new ItemId("mat.scrap_metal");
        public static readonly ItemId GunpowderId = new ItemId("mat.gunpowder");
        public static readonly ItemId HerbId = new ItemId("mat.herb");
        public static readonly ItemId SmallMedkitId = new ItemId("medkit.small");
        public static readonly ItemId HandgunAmmoId = new ItemId("ammo.handgun");
        public static readonly ItemId ShotgunAmmoId = new ItemId("ammo.shotgun");
        public static readonly ItemId SmgAmmoId = new ItemId("ammo.smg");
        public static readonly ItemId RifleAmmoId = new ItemId("ammo.rifle");
        public static readonly ItemId SuppressorPartId = new ItemId("part.suppressor");
        public static readonly ItemId MagazinePartId = new ItemId("part.extended_mag");
        public static readonly ItemId RedDotPartId = new ItemId("part.red_dot");
        public static readonly ItemId ScopePartId = new ItemId("part.scope");

        public const string RecipeMedkitSmall = "craft.medkit_small";
        public const string RecipeHandgunAmmo = "craft.handgun_ammo";
        public const string RecipeShotgunAmmo = "craft.shotgun_ammo";
        public const string RecipeSmgAmmo = "craft.smg_ammo";

        public const int DefaultMedkitHealAmount = 35;

        private static readonly WeaponAttachmentType[] EmptyAttachments = Array.Empty<WeaponAttachmentType>();
        private static readonly WeaponAttachmentType[] CanonicalAttachmentOrder =
        {
            WeaponAttachmentType.Suppressor,
            WeaponAttachmentType.Magazine,
            WeaponAttachmentType.RedDot,
            WeaponAttachmentType.Scope
        };

        private readonly IEventBus _eventBus;
        private readonly Dictionary<string, CraftRecipeDefinition> _recipes;
        private readonly Dictionary<WeaponId, HashSet<WeaponAttachmentType>> _installedAttachments;

        public event Action<ItemCraftedEvent> OnItemCrafted;
        public event Action<MedkitUsedEvent> OnMedkitUsed;
        public event Action<WeaponAttachmentInstalledEvent> OnAttachmentInstalled;

        public CraftingAndUpgradeService(IEventBus eventBus = null)
        {
            _eventBus = eventBus;
            _installedAttachments = new Dictionary<WeaponId, HashSet<WeaponAttachmentType>>();
            _recipes = new Dictionary<string, CraftRecipeDefinition>(StringComparer.Ordinal)
            {
                {
                    RecipeMedkitSmall,
                    new CraftRecipeDefinition(
                        RecipeMedkitSmall,
                        "Small Medkit",
                        scrapCost: 2,
                        outputItemId: SmallMedkitId,
                        outputAmount: 1)
                },
                {
                    RecipeHandgunAmmo,
                    new CraftRecipeDefinition(
                        RecipeHandgunAmmo,
                        "Handgun Ammo x15",
                        scrapCost: 2,
                        outputItemId: HandgunAmmoId,
                        outputAmount: 15)
                },
                {
                    RecipeShotgunAmmo,
                    new CraftRecipeDefinition(
                        RecipeShotgunAmmo,
                        "Shotgun Shells x6",
                        scrapCost: 3,
                        outputItemId: ShotgunAmmoId,
                        outputAmount: 6)
                },
                {
                    RecipeSmgAmmo,
                    new CraftRecipeDefinition(
                        RecipeSmgAmmo,
                        "SMG Rounds x25",
                        scrapCost: 3,
                        outputItemId: SmgAmmoId,
                        outputAmount: 25)
                }
            };
        }

        public IReadOnlyDictionary<string, CraftRecipeDefinition> Recipes => _recipes;

        public static void EnsurePhase4CatalogItems(ItemCatalog catalog)
        {
            if (catalog == null)
            {
                return;
            }

            RegisterIfMissing(catalog, new ItemDefinition(HandgunAmmoId, "Handgun Ammo", ItemCategory.Ammo, 120));
            RegisterIfMissing(catalog, new ItemDefinition(ShotgunAmmoId, "Shotgun Shells", ItemCategory.Ammo, 40));
            RegisterIfMissing(catalog, new ItemDefinition(SmgAmmoId, "SMG Ammo", ItemCategory.Ammo, 150));
            RegisterIfMissing(catalog, new ItemDefinition(RifleAmmoId, "Rifle Ammo", ItemCategory.Ammo, 60));
            RegisterIfMissing(catalog, new ItemDefinition(SmallMedkitId, "Small Medkit", ItemCategory.Consumable, 5));
            RegisterIfMissing(catalog, new ItemDefinition(ScrapMetalId, "Scrap Metal", ItemCategory.Material, 99));
            RegisterIfMissing(catalog, new ItemDefinition(GunpowderId, "Gunpowder", ItemCategory.Material, 99));
            RegisterIfMissing(catalog, new ItemDefinition(HerbId, "Medicinal Herb", ItemCategory.Material, 99));
            RegisterIfMissing(catalog, new ItemDefinition(SuppressorPartId, "Suppressor Attachment", ItemCategory.WeaponPart, 1));
            RegisterIfMissing(catalog, new ItemDefinition(MagazinePartId, "Extended Magazine", ItemCategory.WeaponPart, 1));
            RegisterIfMissing(catalog, new ItemDefinition(RedDotPartId, "Red Dot Sight", ItemCategory.WeaponPart, 1));
            RegisterIfMissing(catalog, new ItemDefinition(ScopePartId, "Tactical Scope", ItemCategory.WeaponPart, 1));
        }

        public static ItemId GetAttachmentPartItemId(WeaponAttachmentType attachment)
        {
            switch (attachment)
            {
                case WeaponAttachmentType.Suppressor:
                    return SuppressorPartId;
                case WeaponAttachmentType.Magazine:
                    return MagazinePartId;
                case WeaponAttachmentType.RedDot:
                    return RedDotPartId;
                case WeaponAttachmentType.Scope:
                    return ScopePartId;
                default:
                    return default(ItemId);
            }
        }

        public static int GetAttachmentScrapCost(WeaponAttachmentType attachment)
        {
            switch (attachment)
            {
                case WeaponAttachmentType.Suppressor:
                    return 3;
                case WeaponAttachmentType.Magazine:
                    return 4;
                case WeaponAttachmentType.RedDot:
                    return 3;
                case WeaponAttachmentType.Scope:
                    return 4;
                default:
                    return 3;
            }
        }

        public static string ResolveAmmoRecipeForWeapon(WeaponDefinition weapon)
        {
            if (weapon != null)
            {
                if (weapon.AmmoType == AmmoType.ShotgunShell)
                {
                    return RecipeShotgunAmmo;
                }

                if (weapon.AmmoType == AmmoType.SmgRound)
                {
                    return RecipeSmgAmmo;
                }
            }

            return RecipeHandgunAmmo;
        }

        public CraftResult TryQuickCraftAmmoForWeapon(WeaponDefinition equippedWeapon, IInventoryService inventory)
        {
            string recipeId = ResolveAmmoRecipeForWeapon(equippedWeapon);
            return TryCraft(recipeId, inventory);
        }

        public bool TryGetNextUninstalledAttachment(WeaponId weaponId, out WeaponAttachmentType nextAttachment)
        {
            for (int i = 0; i < CanonicalAttachmentOrder.Length; i++)
            {
                WeaponAttachmentType candidate = CanonicalAttachmentOrder[i];
                if (!HasAttachment(weaponId, candidate))
                {
                    nextAttachment = candidate;
                    return true;
                }
            }

            nextAttachment = WeaponAttachmentType.Scope;
            return false;
        }

        public WeaponUpgradeResult TryInstallNextAttachment(
            EntityId owner,
            WeaponDefinition currentWeapon,
            IInventoryService inventory,
            CombatService combatService = null)
        {
            if (currentWeapon == null || !currentWeapon.Id.IsValid)
            {
                return WeaponUpgradeResult.Rejected(
                    UpgradeRejectionReason.InvalidWeapon,
                    WeaponAttachmentType.Suppressor,
                    1,
                    currentWeapon);
            }

            if (!TryGetNextUninstalledAttachment(currentWeapon.Id, out WeaponAttachmentType nextAttachment))
            {
                return WeaponUpgradeResult.Rejected(
                    UpgradeRejectionReason.MaxTierReached,
                    WeaponAttachmentType.Scope,
                    GetWeaponTier(currentWeapon.Id),
                    currentWeapon);
            }

            return TryInstallAttachment(owner, currentWeapon, nextAttachment, inventory, combatService);
        }

        public CraftResult TryCraft(string recipeId, IInventoryService inventory)
        {
            if (inventory == null)
            {
                return CraftResult.Rejected(CraftRejectionReason.InvalidInventory, recipeId ?? string.Empty, 0);
            }

            if (string.IsNullOrWhiteSpace(recipeId) || !_recipes.TryGetValue(recipeId.Trim(), out CraftRecipeDefinition recipe))
            {
                return CraftResult.Rejected(
                    CraftRejectionReason.InvalidRecipe,
                    recipeId ?? string.Empty,
                    inventory.GetTotalAmount(ScrapMetalId));
            }

            int availableScrap = inventory.GetTotalAmount(ScrapMetalId);
            if (availableScrap < recipe.ScrapCost || !inventory.TryConsume(ScrapMetalId, recipe.ScrapCost))
            {
                return CraftResult.Rejected(
                    CraftRejectionReason.InsufficientScrap,
                    recipe.RecipeId,
                    availableScrap,
                    recipe.OutputItemId);
            }

            if (!inventory.TryAdd(recipe.OutputItemId, recipe.OutputAmount))
            {
                // Atomic rollback: immediately refund consumed scrap metal
                inventory.TryAdd(ScrapMetalId, recipe.ScrapCost);
                return CraftResult.Rejected(
                    CraftRejectionReason.InventoryFull,
                    recipe.RecipeId,
                    inventory.GetTotalAmount(ScrapMetalId),
                    recipe.OutputItemId);
            }

            int remainingScrap = inventory.GetTotalAmount(ScrapMetalId);
            ItemCraftedEvent craftedEvent = new ItemCraftedEvent(
                recipe.RecipeId,
                recipe.OutputItemId,
                recipe.OutputAmount,
                recipe.ScrapCost,
                remainingScrap);

            OnItemCrafted?.Invoke(craftedEvent);
            _eventBus?.Publish(craftedEvent);

            return CraftResult.Successful(
                recipe.RecipeId,
                recipe.OutputItemId,
                recipe.OutputAmount,
                recipe.ScrapCost,
                remainingScrap);
        }

        public MedkitUseResult TryUseMedkit(
            EntityId entityId,
            IInventoryService inventory,
            IHealthService healthService,
            int healAmount = DefaultMedkitHealAmount)
        {
            if (!entityId.IsValid)
            {
                int count = inventory != null ? inventory.GetTotalAmount(SmallMedkitId) : 0;
                return MedkitUseResult.Rejected(MedkitRejectionReason.InvalidEntity, 0, count);
            }

            if (inventory == null || healthService == null)
            {
                int count = inventory != null ? inventory.GetTotalAmount(SmallMedkitId) : 0;
                return MedkitUseResult.Rejected(MedkitRejectionReason.InvalidServices, 0, count);
            }

            HealthSnapshot snap = healthService.Read(entityId);
            int availableMedkits = inventory.GetTotalAmount(SmallMedkitId);

            if (!snap.Entity.IsValid || snap.MaxHealth <= 0 || snap.State == HealthState.Dead || snap.CurrentHealth <= 0)
            {
                return MedkitUseResult.Rejected(MedkitRejectionReason.EntityDead, snap.CurrentHealth, availableMedkits);
            }

            if (snap.CurrentHealth >= snap.MaxHealth)
            {
                return MedkitUseResult.Rejected(MedkitRejectionReason.AlreadyFullHealth, snap.CurrentHealth, availableMedkits);
            }

            if (availableMedkits <= 0 || !inventory.TryConsume(SmallMedkitId, 1))
            {
                return MedkitUseResult.Rejected(MedkitRejectionReason.NoMedkitInInventory, snap.CurrentHealth, 0);
            }

            int effectiveHeal = Math.Max(1, healAmount);
            HealResult healRes = healthService.TryHeal(new HealRequest(entityId, entityId, effectiveHeal));
            HealthSnapshot afterSnap = healthService.Read(entityId);
            int remainingMedkits = inventory.GetTotalAmount(SmallMedkitId);

            MedkitUsedEvent usedEvent = new MedkitUsedEvent(
                entityId,
                healRes.AmountApplied,
                afterSnap.CurrentHealth,
                remainingMedkits);

            OnMedkitUsed?.Invoke(usedEvent);
            _eventBus?.Publish(usedEvent);

            return MedkitUseResult.Successful(
                healRes.AmountApplied,
                afterSnap.CurrentHealth,
                remainingMedkits);
        }

        public IReadOnlyCollection<WeaponAttachmentType> GetInstalledAttachments(WeaponId weaponId)
        {
            if (!weaponId.IsValid || !_installedAttachments.TryGetValue(weaponId, out HashSet<WeaponAttachmentType> set) || set.Count == 0)
            {
                return EmptyAttachments;
            }

            WeaponAttachmentType[] copy = new WeaponAttachmentType[set.Count];
            set.CopyTo(copy);
            return copy;
        }

        public bool HasAttachment(WeaponId weaponId, WeaponAttachmentType attachment)
        {
            return weaponId.IsValid
                && _installedAttachments.TryGetValue(weaponId, out HashSet<WeaponAttachmentType> set)
                && set.Contains(attachment);
        }

        public int GetWeaponTier(WeaponId weaponId)
        {
            if (!weaponId.IsValid || !_installedAttachments.TryGetValue(weaponId, out HashSet<WeaponAttachmentType> set))
            {
                return 1;
            }

            return 1 + set.Count;
        }

        public WeaponUpgradeResult TryInstallAttachment(
            EntityId owner,
            WeaponDefinition currentWeapon,
            WeaponAttachmentType attachment,
            IInventoryService inventory,
            CombatService combatService = null)
        {
            if (currentWeapon == null || !currentWeapon.Id.IsValid)
            {
                return WeaponUpgradeResult.Rejected(UpgradeRejectionReason.InvalidWeapon, attachment, 1, currentWeapon);
            }

            int currentTier = GetWeaponTier(currentWeapon.Id);

            if (inventory == null)
            {
                return WeaponUpgradeResult.Rejected(UpgradeRejectionReason.InvalidInventory, attachment, currentTier, currentWeapon);
            }

            if (HasAttachment(currentWeapon.Id, attachment))
            {
                return WeaponUpgradeResult.Rejected(UpgradeRejectionReason.AlreadyInstalled, attachment, currentTier, currentWeapon);
            }

            if (currentTier >= 5)
            {
                return WeaponUpgradeResult.Rejected(UpgradeRejectionReason.MaxTierReached, attachment, currentTier, currentWeapon);
            }

            ItemId partId = GetAttachmentPartItemId(attachment);
            int scrapCost = GetAttachmentScrapCost(attachment);

            bool partConsumed = false;
            int scrapConsumed = 0;

            if (partId.IsValid && inventory.GetTotalAmount(partId) > 0 && inventory.TryConsume(partId, 1))
            {
                partConsumed = true;
                scrapConsumed = 0;
            }
            else if (inventory.GetTotalAmount(ScrapMetalId) >= scrapCost && inventory.TryConsume(ScrapMetalId, scrapCost))
            {
                partConsumed = false;
                scrapConsumed = scrapCost;
            }
            else
            {
                return WeaponUpgradeResult.Rejected(
                    UpgradeRejectionReason.InsufficientMaterials,
                    attachment,
                    currentTier,
                    currentWeapon);
            }

            if (!_installedAttachments.TryGetValue(currentWeapon.Id, out HashSet<WeaponAttachmentType> installedSet))
            {
                installedSet = new HashSet<WeaponAttachmentType>();
                _installedAttachments[currentWeapon.Id] = installedSet;
            }

            installedSet.Add(attachment);
            int newTier = 1 + installedSet.Count;

            WeaponDefinition upgradedWeapon = BuildUpgradedWeapon(currentWeapon, attachment);

            if (combatService != null && owner.IsValid)
            {
                int reserve = combatService.GetReserveAmmo(owner, currentWeapon.Id);
                combatService.InitializeWeapon(owner, upgradedWeapon, upgradedWeapon.MagazineSize, reserve);
            }

            WeaponAttachmentInstalledEvent installedEvent = new WeaponAttachmentInstalledEvent(
                owner,
                currentWeapon.Id,
                attachment,
                newTier,
                upgradedWeapon);

            OnAttachmentInstalled?.Invoke(installedEvent);
            _eventBus?.Publish(installedEvent);

            return WeaponUpgradeResult.Successful(
                attachment,
                newTier,
                scrapConsumed,
                partConsumed,
                upgradedWeapon);
        }

        private static WeaponDefinition BuildUpgradedWeapon(WeaponDefinition currentWeapon, WeaponAttachmentType attachment)
        {
            float fireRate = currentWeapon.FireRate;
            int magazineSize = currentWeapon.MagazineSize;
            int damage = currentWeapon.Damage;
            float staggerAmount = currentWeapon.StaggerAmount;
            float range = currentWeapon.Range;
            float spread = currentWeapon.Spread;
            float reloadDuration = currentWeapon.ReloadDuration;

            switch (attachment)
            {
                case WeaponAttachmentType.Suppressor:
                    damage = Math.Max(currentWeapon.Damage + 1, (int)Math.Round(currentWeapon.Damage * 1.15f));
                    spread = currentWeapon.Spread * 0.75f;
                    break;
                case WeaponAttachmentType.Magazine:
                    magazineSize = Math.Max(currentWeapon.MagazineSize + 1, (int)Math.Round(currentWeapon.MagazineSize * 1.5f));
                    reloadDuration = currentWeapon.ReloadDuration * 0.8f;
                    break;
                case WeaponAttachmentType.RedDot:
                    fireRate = currentWeapon.FireRate * 1.2f;
                    spread = currentWeapon.Spread * 0.7f;
                    break;
                case WeaponAttachmentType.Scope:
                    range = currentWeapon.Range * 1.35f;
                    damage = Math.Max(currentWeapon.Damage + 1, (int)Math.Round(currentWeapon.Damage * 1.2f));
                    break;
            }

            return new WeaponDefinition(
                id: currentWeapon.Id,
                itemId: currentWeapon.ItemId,
                displayName: currentWeapon.DisplayName,
                fireRate: fireRate,
                magazineSize: magazineSize,
                damage: damage,
                staggerAmount: staggerAmount,
                range: range,
                spread: spread,
                reloadDuration: reloadDuration,
                ammoType: currentWeapon.AmmoType,
                fireMode: currentWeapon.FireMode,
                reloadType: currentWeapon.ReloadType,
                pelletsPerShot: currentWeapon.PelletsPerShot,
                burstCount: currentWeapon.BurstCount);
        }

        private static void RegisterIfMissing(ItemCatalog catalog, ItemDefinition definition)
        {
            if (!catalog.TryGet(definition.Id, out _))
            {
                catalog.Register(definition);
            }
        }
    }
}
