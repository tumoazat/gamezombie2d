# ADR-0011: Inventory and Economy Ownership

## Status

Accepted

## Date

2026-09-10

## Engine Compatibility

| Field | Value |
|---|---|
| **Engine** | Unity 6.5 |
| **Domain** | Core / Data / Gameplay |
| **Knowledge Risk** | HIGH — pinned version is beyond the local knowledge cutoff |
| **References Consulted** | `docs/engine-reference/unity/VERSION.md`; ADR-0003; ADR-0005; ADR-0010; `docs/architecture/architecture.md`; `design/gdd/systems-index.md` |
| **Post-Cutoff APIs Used** | None in the domain contract; Unity asset and scene adapters remain outside the service |
| **Verification Required** | Verify Unity 6.5 asset inclusion, scene-local target lifetime, and save provider lifecycle before implementation |

## ADR Dependencies

| Field | Value |
|---|---|
| **Depends On** | ADR-0001: Scene Management and Bootstrap Lifetime; ADR-0002: Typed Event Architecture; ADR-0003: Save and Checkpoint Schema; ADR-0005: Stable Data IDs and Runtime Data Catalog; ADR-0010: Player Interaction and State Contract |
| **Enables** | Loot/Pickup, Gun Upgrade, Trimmed Crafting, Resource Economy, HUD inventory, and checkpoint providers |
| **Blocks** | Inventory, equipment, ammo, loot reward, upgrade-cost, and crafting transaction implementation |
| **Ordering Note** | Economy calculates offers and costs; only InventoryService commits carried-state mutations. Target interactions use ADR-0010 and never mutate inventory directly. |

## Context

### Problem Statement

Ammo, healing items, materials, weapon parts, equipped weapons, and upgrades are
shared by Combat, Loot, Crafting, Gun Upgrade, Stage Progression, and Save. If those
systems mutate quantities independently, failed pickups or crafts can partially consume
resources, ammo can desynchronize from the weapon, and checkpoint data can disagree
with runtime state.

### Constraints

- Stable item and weapon IDs come from ADR-0005.
- Checkpoints use explicit providers and atomic restore from ADR-0003.
- Combat owns fire/reload timing but Inventory owns carried ammo quantities.
- Loot, Crafting, and Upgrade systems must not write inventory fields directly.
- MVP scope requires small, explicit stacks and no unlimited storage.
- Failed transactions must have no partial mutation.
- Economy must tune scarcity without embedding stage-specific rules in InventoryService.

### Requirements

- One service owns carried items, magazine/reserve ammo, equipment, and upgrade materials.
- Add, consume, equip, reload, and transfer operations are atomic.
- Stack limits, capacity, and item category rules are validated from catalog data.
- Economy can calculate drops, costs, affordability, and rewards without mutating state.
- Pickup, craft, and upgrade flows commit through one transaction boundary.
- Save providers can snapshot and restore inventory/equipment deterministically.
- Committed changes publish typed events; failed changes publish no success event.

## Decision

Use `InventoryService` as the sole owner of carried runtime state and
`EconomyService` as a read/calculation layer for costs, drops, rewards, and stage
scarcity. All mutations use an atomic transaction plan validated against the current
inventory snapshot and ADR-0005's read-only catalog.

```text
Loot / Craft / Upgrade / Combat / Interaction
                    |
                    | command or transaction request
                    v
              InventoryService
       validate all operations, then commit atomically
                    |
        InventoryChanged / EquipmentChanged
                    |
             HUD / Save / Progression

Stage context + catalog + tuning data
                    |
                    v
              EconomyService
       calculates drops, costs, rewards, affordability
                    |
              transaction proposal only
```

### Ownership Boundaries

| Concern | Owner |
|---|---|
| Carried item quantities and stacks | `InventoryService` |
| Magazine and reserve ammo quantities | `InventoryService` |
| Equipped weapon and selected equipment | `InventoryService` / Equipment sub-boundary |
| Fire cadence, reload animation, and weapon readiness | `CombatService` |
| Drop tables, stage scarcity, costs, and reward calculations | `EconomyService` |
| Pickup target and interaction eligibility | Loot target + ADR-0010 coordinator |
| Craft/upgrade rules | Crafting / Upgrade services |
| Durable snapshot DTOs | Inventory/Equipment save providers coordinated by `SaveService` |
| HUD inventory display | `HudPresenter` |

### Atomic Transaction Contract

```csharp
public interface IInventoryService
{
    InventorySnapshot Read();
    InventoryTransactionResult Apply(InventoryTransaction transaction);
    bool TryEquip(ItemId itemId);
    bool TryReload(AmmoType ammoType, int amount);
}

public interface IEconomyService
{
    RewardPlan CalculateReward(EncounterContext context);
    CostResult CalculateCost(CostRequest request);
    AffordabilityResult CheckAffordable(Cost cost, InventorySnapshot inventory);
}
```

An `InventoryTransaction` contains a list of additions, removals, ammo changes,
equipment changes, and optional reason metadata. `InventoryService` performs the
following sequence:

1. Validate every operation, ID, quantity, category, stack, capacity, and prerequisite.
2. Build a prospective snapshot without changing live state.
3. Reject the entire transaction if any operation fails.
4. Commit all operations as one mutation.
5. Publish typed committed events after the mutation succeeds.

There is no partial success. A pickup, craft, or upgrade either commits completely or
leaves inventory unchanged.

### Ammo and Equipment Rules

- `CombatService` requests ammo consumption or reload; it does not edit ammo fields.
- Magazine and reserve ammo are separate quantities and use the weapon's ammo type ID.
- Reload operations validate magazine capacity, reserve availability, and weapon identity.
- Equipping an item validates ownership, category, and unlock state before changing the equipped ID.
- An equipped weapon is represented by stable ID plus runtime state, never by a scene reference.
- Heavy ammo and special weapons use the same transaction boundary with stricter catalog limits.

### Economy Rules

- `EconomyService` is deterministic for the same stage context, encounter seed, and catalog version.
- Drop and reward calculations return plans; they do not call `TryAdd` directly.
- The consumer submits the plan through `InventoryService` after the interaction or encounter is committed.
- If capacity prevents a reward, the result is explicit (`RejectedCapacity`, `PartialNotAllowed`, or `DeferredByDesign`); silent loss is forbidden.
- MVP keeps crafting recipes deliberately small; adding recipes cannot require a new inventory mutation path.

## Alternatives Considered

### Alternative 1: Every system mutates inventory directly

- **Description**: Combat, Loot, Crafting, and Upgrades each edit quantities on their own.
- **Pros**: Minimal calls for the first prototype.
- **Cons**: Partial mutation, duplicated validation, and save/runtime desynchronization.
- **Rejection Reason**: Violates atomic transaction and single ownership requirements.

### Alternative 2: EconomyService owns inventory state

- **Description**: Drops, costs, and carried quantities live in one economy module.
- **Pros**: Centralized scarcity logic.
- **Cons**: Couples physical possession, equipment, and ammo state to stage balancing and makes combat queries awkward.
- **Rejection Reason**: Economy calculates rules; it should not own player equipment or carried state.

### Alternative 3: ScriptableObject assets hold mutable runtime inventory

- **Description**: Runtime systems mutate item or weapon definition assets directly.
- **Pros**: Easy Inspector visibility during early prototyping.
- **Cons**: Shared asset state leaks between actors/sessions and cannot represent save-specific quantities safely.
- **Rejection Reason**: ADR-0005 requires read-only definitions and plain runtime state keyed by stable IDs.

## Consequences

### Positive

- Pickups, crafting, upgrades, ammo, and save state use one transaction boundary.
- Failed actions cannot consume only part of their inputs.
- Economy tuning remains independent from carried-state ownership.
- Inventory snapshots become deterministic and straightforward to test.

### Negative

- Every mutation requires an explicit transaction and validation result.
- UI and gameplay systems must handle capacity and rejection outcomes.
- Runtime state needs careful migration when item categories or stack rules change.

### Risks

- **Risk**: Two systems calculate a reward and commit it twice.
  **Mitigation**: Use a unique reward/transaction ID and reject duplicate committed IDs.
- **Risk**: A save is captured during a multi-step mutation.
  **Mitigation**: SaveService snapshots only after the transaction commit boundary.
- **Risk**: Inventory capacity creates confusing reward loss.
  **Mitigation**: Expose explicit rejection/deferred results and show feedback through HUD.

## GDD Requirements Addressed

| GDD System | Requirement | How This ADR Addresses It |
|---|---|---|
| `systems-index.md` | Inventory tracks items, ammo, equipment, parts, healing, and upgrade materials. | InventoryService owns all carried quantities and equipped IDs. |
| `systems-index.md` | Resource Economy controls ammo, materials, healing, costs, and scarcity. | EconomyService calculates deterministic plans without owning inventory state. |
| `systems-index.md` | Loot/Pickup supplies ammo, healing, materials, and weapon parts. | Pickup targets submit atomic additions through InventoryService. |
| `systems-index.md` | Gun Upgrade spends collected parts. | Upgrade service submits a remove-input/add-result transaction. |
| `systems-index.md` | Trimmed Crafting consumes inputs and creates outputs. | Crafting uses the same all-or-nothing transaction boundary. |
| `systems-index.md` | Save/Checkpoint stores inventory, upgrades, and equipment. | Dedicated providers expose deterministic snapshots coordinated by SaveService. |
| `combat-shooting.md` | Magazine and reserve ammo are separate; reload is explicit. | Inventory owns both quantities while Combat owns reload command timing. |
| `player-controller.md` | Player deliberately picks up items and uses interaction targets. | ADR-0010 target completion submits a transaction; no auto-pickup mutation is allowed. |
| `adr-0005-stable-data-ids-and-catalog.md` | Runtime state uses stable IDs and read-only definitions. | Transactions reference catalog IDs and never mutate definition assets. |

## Performance Implications

- **CPU**: Transactions are bounded by the small MVP inventory; validation is proportional to operation count, not scene size.
- **Memory**: Runtime quantities are compact ID/count records; definitions remain shared and read-only.
- **Load Time**: Inventory restore validates IDs and stack rules against the catalog.
- **Network**: None for the MVP.

## Migration Plan

1. Define runtime records for inventory stacks, ammo state, equipment, transaction, and result codes.
2. Implement atomic `InventoryService.Apply` and NUnit tests for success, rejection, capacity, and duplicate transaction IDs.
3. Implement `EconomyService` reward/cost calculations without mutation.
4. Add pickup, reload, craft, and upgrade adapters one at a time through transactions.
5. Add Inventory/Equipment save providers to ADR-0003's snapshot pipeline.
6. Remove direct quantity writes from Combat, Loot, Crafting, Upgrade, and UI code.

## Validation Criteria

- A transaction with one invalid operation commits nothing.
- Duplicate transaction or reward IDs are rejected.
- Magazine and reserve ammo remain separate and conserve total quantity through reloads.
- Capacity and stack limits produce explicit rejection results without silent loss.
- Equipment cannot reference an unowned or invalid item ID.
- Economy calculations are deterministic for identical stage context and catalog version.
- Pickup, crafting, and upgrade flows commit exactly once through InventoryService.
- Save/restore round-trip preserves quantities, equipment, and stable IDs.
- No presentation or target code mutates inventory state directly.

## Related Decisions

- `docs/architecture/adr-0001-scene-management-and-bootstrap.md`
- `docs/architecture/adr-0002-typed-event-architecture.md`
- `docs/architecture/adr-0003-save-and-checkpoint-schema.md`
- `docs/architecture/adr-0005-stable-data-ids-and-catalog.md`
- `docs/architecture/adr-0010-player-interaction-and-state-contract.md`
- `docs/architecture/architecture.md`
- `design/gdd/systems-index.md`
- `design/gdd/combat-shooting.md`
- `design/gdd/player-controller.md`
