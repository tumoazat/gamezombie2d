# ADR-0010: Player Interaction and State Contract

## Status

Accepted

## Date

2026-09-10

## Engine Compatibility

| Field | Value |
|---|---|
| **Engine** | Unity 6.5 |
| **Domain** | Core / Input / Gameplay |
| **Knowledge Risk** | HIGH — pinned version is beyond the local knowledge cutoff |
| **References Consulted** | `docs/engine-reference/unity/VERSION.md`; ADR-0001; ADR-0004; ADR-0007; `design/gdd/player-controller.md`; `docs/architecture/architecture.md` |
| **Post-Cutoff APIs Used** | None in the domain contract; Unity trigger/proximity queries remain adapters |
| **Verification Required** | Verify Unity 6.5 trigger/query behavior and Play Mode lifecycle during implementation |

## ADR Dependencies

| Field | Value |
|---|---|
| **Depends On** | ADR-0001: Scene Management and Bootstrap Lifetime; ADR-0004: Input Abstraction and Device Adaptation; ADR-0007: Health, Damage, and Death Ownership |
| **Enables** | Loot/Pickup, Locked Routes, Crafting stations, Checkpoints, Stage Progression, and HUD interaction prompts |
| **Blocks** | Player interaction implementation and any gameplay object that consumes the shared `Interact` command |
| **Ordering Note** | Target-specific actions remain owned by their systems; this ADR defines only player eligibility, state transitions, and interaction lifecycle. |

## Context

### Problem Statement

The Player Controller GDD uses one `Interact` action for doors, pickups, craft
stations, checkpoints, and exits. It also defines movement, aiming, shooting,
reloading, dodging, hurt, interacting, and death states. Without a shared state and
eligibility contract, every interactable can implement different range, availability,
cancellation, and post-death behavior.

### Constraints

- Keyboard/mouse and gamepad must use the same domain command from ADR-0004.
- Interaction must be range- and availability-gated.
- The player must not auto-pick important items.
- Damage, dodge, death, and scene locks can interrupt an interaction.
- The player must never interact, dodge, craft, open a door, or pick up an item after `Dead` begins.
- Target systems own their data, action semantics, stage progression, and reward intent; InventoryService owns inventory mutation.
- Gameplay logic must be testable without Unity scene objects.

### Requirements

- Define a single player state contract for action eligibility.
- Resolve the nearest eligible target deterministically.
- Use `InteractionRange = 1.5` units as the MVP default, configurable by data.
- Begin interaction only from `Exploring` and only when the target is available.
- Cancel safely on damage, death, target invalidation, range loss, input lock, or scene transition.
- Complete the target action exactly once and emit typed lifecycle events.
- Preserve the existing `Hurt`, `Dodging`, and `Dead` ownership boundaries.

## Decision

Use a domain-level `PlayerStateMachine` and `InteractionCoordinator` at the Player
Controller boundary. `InputGateway` supplies `InteractPressed`; the coordinator
queries registered interaction targets and starts a short interaction session only
when the player is eligible.

The coordinator owns eligibility and session lifecycle. The target owns the actual
effect: a pickup requests Inventory mutation, a door requests route progression, a
craft station opens its UI, and an exit requests Stage completion.

```text
GameplayInputFrame.InteractPressed
              |
              v
PlayerStateMachine ---- Health/Damage result
              |
              v
InteractionCoordinator
  - find eligible target
  - range/availability/state checks
  - begin / progress / cancel / complete
              |
              v
IInteractionTarget
  - PickupTarget -> Inventory
  - DoorTarget -> Progression / Route
  - CraftTarget -> Crafting UI
  - ExitTarget -> Stage Flow
```

### Player State Contract

```text
Exploring -> Aiming | Interacting | Hurt | Dead
Aiming    -> Exploring | Shooting | Dodging | Hurt | Dead
Shooting  -> Aiming | Reloading | Dodging | Hurt | Dead
Reloading -> Aiming | Dodging | Hurt | Dead
Dodging   -> Exploring | Aiming | Hurt | Dead
Hurt      -> Exploring | Dead
Interacting -> Exploring | Hurt | Dead | StageComplete
Dead      -> Restart | LoadCheckpoint
```

The state machine owns action eligibility, not HP. `HealthService` remains the
authority for HP, immunity, and death. A committed death result forces `Dead` and
cancels any interaction session before other actions are evaluated.

### Interaction Eligibility

```text
CanInteract(Player, Target) =
    PlayerState == Exploring
    AND Distance(Player, Target) <= InteractionRange
    AND Target.IsAvailable
    AND InputGateway gameplay lock is clear
    AND Player is not Dead, Hurt, or Dodging
```

When multiple targets are eligible, choose the smallest distance; resolve equal
distances by stable target ID. The selected target is presented through the HUD but
is not automatically activated until `InteractPressed` is received.

### Interaction Lifecycle

```text
None
  -> Started(target)
  -> Progressing
  -> Completed(target)

Started / Progressing
  -> Cancelled(reason)
```

Cancellation reasons include `Damaged`, `Died`, `OutOfRange`, `TargetUnavailable`,
`InputLocked`, `SceneUnloading`, and `PlayerStateChanged`. Cancellation never consumes
the target item or partially commits the target action. Completion is idempotent: one
session can produce at most one `InteractionCompleted` event.

### Key Interfaces

```csharp
public interface IInteractionCoordinator
{
    InteractionTarget? FindEligibleTarget(PlayerReadModel player);
    InteractionStartResult TryStart(InteractCommand command);
    void Tick(InteractionTickContext context);
    void Cancel(InteractionCancelReason reason);
}

public interface IInteractionTarget
{
    TargetId Id { get; }
    bool IsAvailable { get; }
    float InteractionRange { get; }
    InteractionResult Complete(InteractionContext context);
}
```

Targets do not receive raw Unity input and cannot bypass the coordinator's state,
range, or availability checks.

## Alternatives Considered

### Alternative 1: Every interactable polls input independently

- **Description**: Doors, pickups, stations, and exits each read input and distance directly.
- **Pros**: Simple local prototype code.
- **Cons**: Duplicated range checks, inconsistent priority, stale input, and post-death actions.
- **Rejection Reason**: Breaks the shared Player Controller contract and makes interaction behavior inconsistent.

### Alternative 2: Trigger zones automatically activate targets

- **Description**: Entering a trigger immediately opens, picks up, or activates the target.
- **Pros**: Low input complexity and fast pickup flow.
- **Cons**: Violates intentional pickup, creates accidental door/craft actions, and behaves poorly under crowd pressure.
- **Rejection Reason**: The GDD requires deliberate interaction with important objects.

### Alternative 3: Interaction state owned by each target

- **Description**: The target changes the player's state while performing its action.
- **Pros**: Target-specific animations are easy to keep local.
- **Cons**: Targets can conflict over Hurt, Dead, input locks, and cancellation ownership.
- **Rejection Reason**: Player action state must have one owner; target systems only own their result.

## Consequences

### Positive

- One interaction rule works for doors, pickups, crafting, checkpoints, and exits.
- State, range, availability, cancellation, and completion are unit-testable without scenes.
- Target systems retain ownership of action semantics, progression, crafting rules, and reward intent; InventoryService commits carried-state mutations.
- Death and damage can cancel interaction deterministically.

### Negative

- Interactable objects must register stable IDs and implement the target contract.
- Short interaction animations require explicit progress/cancellation handling.
- HUD needs a read model for the selected target and cancellation feedback.

### Risks

- **Risk**: Target registration becomes stale after scene unload.
  **Mitigation**: Bind registration lifetime to `StageContext` and dispose targets on scene shutdown.
- **Risk**: A target becomes unavailable between selection and completion.
  **Mitigation**: Revalidate availability and range at completion; cancel without partial mutation.
- **Risk**: Input buffer triggers an interaction after the player is hurt or dead.
  **Mitigation**: Expire buffered commands on state change, input lock, and death.

## GDD Requirements Addressed

| GDD System | Requirement | How This ADR Addresses It |
|---|---|---|
| `player-controller.md` | One button interacts with doors, items, craft stations, and exits. | `InteractCommand` is routed through one coordinator and target contract. |
| `player-controller.md` | Interaction is range- and availability-gated. | `CanInteract` requires both distance and `Target.IsAvailable`. |
| `player-controller.md` | Important items are not auto-picked. | Selection only previews a target; activation requires `InteractPressed`. |
| `player-controller.md` | Interaction cancels on damage or invalidation without consuming items. | Session cancellation reasons are explicit and completion is the only commit point. |
| `player-controller.md` | No interaction after `Dead`. | Death force-cancels the session and blocks all further commands. |
| `player-controller.md` | Player states and transitions are explicit. | `PlayerStateMachine` owns the state contract and eligibility rules. |
| `systems-index.md` | Level Interaction and Locked Routes depend on Player Controller. | Door/route targets consume completed interactions without owning player state. |
| `systems-index.md` | Loot/Pickup and Stage Progression need a stable interaction boundary. | Pickup and exit targets implement the same lifecycle contract. |

## Performance Implications

- **CPU**: Target selection is bounded by registered nearby candidates; use a spatial query or maintained nearby set rather than scanning every scene object.
- **Memory**: One player interaction session plus stable target registration per active scene.
- **Load Time**: Stage-local target registration is validated during scene readiness.
- **Network**: None for the MVP.

## Migration Plan

1. Define player state, interaction command, target, session, result, and cancellation records.
2. Implement `PlayerStateMachine` and `InteractionCoordinator` as plain C# domain code.
3. Add NUnit tests for eligibility, nearest-target tie-breaking, cancellation, and one-time completion.
4. Add a StageContext-bound target registry and Unity adapter for proximity queries.
5. Implement one pickup, one door, and one exit using the target contract.
6. Connect HealthService damage/death events and InputGateway locks.
7. Add HUD target prompt and debug output for selected target/session state.

## Validation Criteria

- An unavailable or out-of-range target cannot start an interaction.
- The nearest eligible target wins; equal distances use stable ID ordering.
- Important pickups do not activate without `InteractPressed`.
- Damage, death, input lock, scene unload, and range loss cancel the session safely.
- A cancelled interaction does not consume an item or complete a route.
- A completed interaction emits exactly one completion event.
- `Dead` blocks interact, dodge, craft, pickup, door, and exit actions.
- Player state transitions and interaction formulas pass NUnit tests without scenes.
- Play Mode tests confirm target registration cleanup during stage unload.

## Related Decisions

- `docs/architecture/adr-0001-scene-management-and-bootstrap.md`
- `docs/architecture/adr-0002-typed-event-architecture.md`
- `docs/architecture/adr-0004-input-abstraction.md`
- `docs/architecture/adr-0007-health-damage-and-death.md`
- `docs/architecture/architecture.md`
- `design/gdd/player-controller.md`
- `design/gdd/systems-index.md`
