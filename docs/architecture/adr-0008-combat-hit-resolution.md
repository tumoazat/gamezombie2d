# ADR-0008: Combat Hit Resolution Contract

## Status

Accepted

## Date

2026-09-09

## Engine Compatibility

| Field | Value |
|---|---|
| **Engine** | Unity 6.5 |
| **Domain** | Core / Physics / Scripting |
| **Knowledge Risk** | HIGH — pinned version is beyond the local knowledge cutoff |
| **References Consulted** | `docs/engine-reference/unity/VERSION.md`; `docs/architecture/architecture.md`; ADR-0007; `design/gdd/combat-shooting.md` |
| **Post-Cutoff APIs Used** | None in the domain contract; Unity raycast/collision adapters remain isolated |
| **Verification Required** | Verify Unity 6.5 Physics2D query behavior, trigger filtering, layer masks, and projectile collision timing before implementation |

## ADR Dependencies

| Field | Value |
|---|---|
| **Depends On** | ADR-0001: Scene Management and Bootstrap Lifetime; ADR-0002: Typed Event Architecture; ADR-0005: Stable Data IDs and Runtime Data Catalog; ADR-0007: Health, Damage, and Death Ownership |
| **Enables** | Enemy AI damage integration, Boss Encounter, Government Cleanup Force, Combat Feedback, and weapon upgrade effects |
| **Blocks** | Final Combat and Shooting implementation and any system that applies weapon damage |
| **Ordering Note** | The resolver must produce a domain result before `HealthService` receives a `DamageRequest`; it must never mutate HP directly. |

## Context

### Problem Statement

The game supports both hitscan and projectile weapons, multiple hit zones, critical
damage, distance falloff, resistance, stagger, weak points, shotgun pellets, and
penetration. If each weapon or prefab implements these rules independently, damage
behavior will diverge and repeated projectile collisions can create duplicate damage.

### Constraints

- Combat must preserve manual aiming and readable feedback.
- Hitscan and projectile weapons need one shared result contract.
- Combat does not own health, inventory, loot, rewards, or enemy state transitions.
- No friendly fire is required for the MVP.
- Shotgun multi-pellet and rifle penetration must remain bounded and deterministic.
- All tuning values come from validated data assets, not controller or prefab constants.

### Requirements

- Resolve the first valid target on a shot path unless penetration is explicitly enabled.
- Support body, head, and special weak-point hit zones.
- Apply critical, upgrade, resistance, and distance-falloff modifiers in a fixed order.
- Produce stagger information without directly changing enemy state.
- Produce a unique `HitId` for each logical hit and target pair.
- Prevent walls and invalid layers from receiving gameplay damage.
- Convert the result into ADR-0007's `DamageRequest`.

## Decision

Use one engine-agnostic `HitResolver` behind `CombatService`. Engine adapters create
`HitCandidate` records from Physics2D raycasts, overlap queries, or projectile
collisions. The resolver applies the weapon and target data rules and returns a
`HitResolution` for each accepted target. `CombatService` then submits the resulting
`DamageRequest` to `HealthService`.

```text
FireCommand
    |
    v
CombatService validates weapon state and ammo
    |
    v
Projectile / Hitscan Adapter
    |
    v
HitCandidate(s)
    |
    v
HitResolver
  - target filtering
  - hit zone / weak point
  - critical and upgrade modifiers
  - distance falloff / resistance
  - stagger / penetration
    |
    v
HitResolution
    |
    v
DamageRequest(HitId, Source, Target, Amount, StaggerAmount)
    |
    v
HealthService (ADR-0007)
```

### Resolution Order

```text
BaseDamage
  -> HitZoneMultiplier
  -> CriticalMultiplier
  -> UpgradeMultiplier
  -> DistanceFalloff
  -> TargetResistance
  -> clamp at zero
  -> StaggerAmount
```

The result is rejected as `Blocked` when the candidate is behind a wall, outside a
valid damage layer, in an invulnerable boss phase, or already processed for the same
logical hit and target. A blocked result can still produce feedback but never submits
a damage request.

### Key Interfaces

```csharp
public interface IHitResolver
{
    HitResolution Resolve(HitCandidate candidate, WeaponRuntimeData weapon,
        TargetRuntimeData target);
}

public readonly record struct HitCandidate(
    HitId HitId,
    EntityId Source,
    EntityId Target,
    HitZone HitZone,
    float Distance,
    bool IsBlocked,
    bool IsWeakPoint);

public readonly record struct HitResolution(
    HitId HitId,
    EntityId Source,
    EntityId Target,
    HitResolutionStatus Status,
    int Damage,
    float StaggerAmount,
    HitZone HitZone,
    bool IsCritical,
    bool IsWeakPoint,
    bool CanPenetrate);
```

The resolver is pure with respect to gameplay state: it reads runtime data and
returns a result. It does not write HP, consume ammo, award loot, or publish death.

### Projectile and Penetration Rules

- A projectile owns one logical `HitId` and tracks targets it has already processed.
- ADR-0007 remains the final duplicate-damage safeguard at the health boundary.
- Without penetration, the first valid target ends the projectile's damage path.
- With penetration, each target receives a reduced result and is added to the projectile's hit set.
- Walls and non-damageable colliders stop the path unless the weapon explicitly supports wall penetration.
- A shotgun pellet has a distinct pellet hit identity but shares the parent shot context for feedback and damage caps.
- A target can receive multiple pellets from one shotgun blast, subject to the weapon's configured total-damage cap.

### Ownership Boundaries

| Concern | Owner |
|---|---|
| Fire cadence and weapon readiness | `CombatService` |
| Ammo consumption | `InventoryService` through a command/result contract |
| Raycast/projectile collision query | Unity engine adapter |
| Hit zone and damage calculation | `HitResolver` |
| HP, immunity, and death mutation | `HealthService` |
| Stagger state transition | Target actor / Enemy AI |
| Loot and kill-chain rewards | Loot / Progression systems |
| Hit markers and impact feedback | HUD / Feedback presenters |

## Alternatives Considered

### Alternative 1: Separate hitscan and projectile damage pipelines

- **Description**: Each weapon family owns its own collision and damage formula.
- **Pros**: Local implementation and quick first prototype.
- **Cons**: Critical, resistance, stagger, weak-point, and duplicate-hit behavior drift between weapon types.
- **Rejection Reason**: Violates the shared hit-result requirement and makes balancing inconsistent.

### Alternative 2: Physics callbacks directly apply damage

- **Description**: `OnTriggerEnter2D` or raycast callbacks call target health methods directly.
- **Pros**: Minimal code between collision and damage.
- **Cons**: Couples Unity physics callbacks to gameplay state and makes blocked/penetrating hits difficult to reason about.
- **Rejection Reason**: Prevents pure formula tests and risks repeated damage from persistent contacts.

### Alternative 3: Event-only hit resolution

- **Description**: Collision adapters publish hit events and subscribers decide damage independently.
- **Pros**: Loose coupling between collision and consumers.
- **Cons**: Multiple subscribers could interpret the same hit differently or mutate state twice.
- **Rejection Reason**: Events report committed results; they are not a substitute for one authoritative resolver.

## Consequences

### Positive

- Hitscan and projectile weapons share one deterministic damage contract.
- Formula tests do not require Unity scenes or physics simulation.
- Health ownership remains consistent with ADR-0007.
- Penetration, shotgun caps, weak points, and blocked hits are explicit and tunable.

### Negative

- Engine adapters need a stable mapping from colliders to entity IDs and hit zones.
- Shotgun pellets and penetration require bounded per-shot bookkeeping.
- Boss phase immunity and special weak points need target runtime data rather than hard-coded weapon logic.

### Risks

- **Risk**: Physics query ordering differs across adapters.
  **Mitigation**: Sort candidates by distance and apply deterministic layer/zone priority before resolving.
- **Risk**: Pellet aggregation allows shotgun burst damage to exceed intended balance.
  **Mitigation**: Enforce per-shot and per-target caps in weapon runtime data and test them.
- **Risk**: A projectile can remain in contact across multiple frames.
  **Mitigation**: Track target `HitId`s in the projectile and rely on HealthService deduplication as a second guard.
- **Risk**: Boss phase changes during a projectile flight.
  **Mitigation**: Resolve against target state at collision time and return `Blocked` when that phase is immune.

## GDD Requirements Addressed

| GDD System | Requirement | How This ADR Addresses It |
|---|---|---|
| `combat-shooting.md` | Hitscan and projectile weapons share behavior. | Both adapters produce `HitCandidate`; one `HitResolver` produces `HitResolution`. |
| `combat-shooting.md` | Body, head, and weak-point hit zones. | `HitZone` and `IsWeakPoint` are part of the candidate and result contracts. |
| `combat-shooting.md` | Critical, falloff, resistance, stagger, and penetration. | Fixed resolution order and explicit result fields define the shared rules. |
| `combat-shooting.md` | No wall damage and no repeated projectile damage. | Candidate filtering, projectile hit sets, and ADR-0007 `HitId` validation enforce both rules. |
| `combat-shooting.md` | Shotgun pellet behavior and distance cap. | Pellet identities and per-shot/per-target caps are explicit. |
| `combat-shooting.md` | Combat does not own health or rewards. | The resolver only returns a result; Health, Inventory, Loot, and Progression remain separate owners. |
| `enemy-ai-zombies.md` | AI receives damage/stagger payload and decides state reaction. | Combat sends the resolved result to Health and typed events; AI consumes the committed outcome. |
| `systems-index.md` | Combat and Shooting is a Core system. | The contract sits between input/weapon adapters and Foundation health services. |

## Performance Implications

- **CPU**: One deterministic resolution per accepted candidate; avoid allocations in per-shot paths.
- **Memory**: Bounded target-hit set per active projectile and temporary candidate/result records.
- **Load Time**: Weapon and target modifiers are validated through ADR-0005's catalog.
- **Network**: None for the MVP.

## Migration Plan

1. Define `HitId`, `HitCandidate`, `HitResolution`, `HitZone`, and status enums.
2. Implement the pure resolver and NUnit tests for every formula and boundary.
3. Add a Physics2D adapter for hitscan and projectile candidates.
4. Connect `CombatService` to ammo consumption and ADR-0007 `ApplyDamage`.
5. Add weak-point, boss immunity, penetration, and shotgun cap data to validated definitions.
6. Route committed hit/damage results to HUD, Feedback, AI, Loot, and Progression events.
7. Remove direct damage calls from weapon, projectile, and enemy presentation scripts.

## Validation Criteria

- NUnit tests cover hit zones, criticals, falloff, resistance, stagger, penetration, and blocked hits.
- Hitscan and projectile inputs with equivalent candidates produce equivalent domain results.
- A wall or invalid layer produces `Blocked` and no `DamageRequest`.
- A non-penetrating projectile damages only the first valid target.
- A penetrating projectile applies reduced damage once per target.
- A shotgun blast respects configured pellet and total-damage caps.
- A boss immune phase produces feedback without HP mutation.
- `HitId` remains stable from candidate creation through `HealthService`.
- No Combat or projectile code writes HP directly.

## Related Decisions

- `docs/architecture/adr-0001-scene-management-and-bootstrap.md`
- `docs/architecture/adr-0002-typed-event-architecture.md`
- `docs/architecture/adr-0005-stable-data-ids-and-catalog.md`
- `docs/architecture/adr-0007-health-damage-and-death.md`
- `docs/architecture/architecture.md`
- `design/gdd/combat-shooting.md`
- `design/gdd/enemy-ai-zombies.md`
