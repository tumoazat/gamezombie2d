# ADR-0002: Typed Event Architecture

## Status

Accepted

## Date

2026-09-09

## Engine Compatibility

| Field | Value |
|---|---|
| **Engine** | Unity 6.5 |
| **Domain** | Core / Scripting |
| **Knowledge Risk** | HIGH — pinned version is beyond the local knowledge cutoff |
| **References Consulted** | `docs/engine-reference/unity/VERSION.md`; project architecture blueprint |
| **Post-Cutoff APIs Used** | None intentionally; the domain event contract is engine-agnostic |
| **Verification Required** | Verify subscription lifetime, scene unload cleanup, and allocation behavior in Unity 6.5 play mode and profiler |

## ADR Dependencies

| Field | Value |
|---|---|
| **Depends On** | ADR-0001: Scene Management and Bootstrap Lifetime |
| **Enables** | Combat feedback, HUD, audio, loot, progression, and save event consumers |
| **Blocks** | Cross-system gameplay implementation that needs event delivery |
| **Ordering Note** | ADR-0001 must remain Accepted because event ownership follows bootstrap lifetime. |

## Context

The game has many producers and consumers: combat emits hit/death events; loot reacts
to kills; progression reacts to objectives; HUD, VFX, audio, and camera react to
committed results. Direct references between every pair would make scene reloads,
testing, and future system changes fragile.

The architecture needs communication that is explicit enough to test, does not make
presentation authoritative, and cleans up reliably when stage-local objects unload.

## Requirements

- Events must be typed and discoverable in C# code.
- Events describe committed facts, not requests that bypass system ownership.
- Subscribers must be unregisterable and scoped to a bootstrap or stage lifetime.
- Event delivery order must be deterministic within a publish call.
- A dead or unloaded stage object must not continue receiving events.
- Core domain tests must run without Unity scenes or GameObjects.
- High-frequency effects must avoid unnecessary allocations in the MVP.

## Decision

Use a small **typed in-process event bus** for committed gameplay facts, owned by the
persistent Bootstrap lifetime from ADR-0001. Domain events are immutable C# data
objects/structs. Systems publish only events for state they own. Presentation and
feature systems subscribe through explicit typed handlers.

```text
CombatService ──publishes──> DamageApplied
HealthService ──publishes──> EntityDied
ProgressionService ─publishes> ObjectiveCompleted

DamageApplied / EntityDied / ObjectiveCompleted
  ├─> HudPresenter
  ├─> FeedbackPresenter
  ├─> LootService
  └─> ProgressionService
```

### Contract

```csharp
public interface IEventBus
{
    SubscriptionToken Subscribe<TEvent>(Action<TEvent> handler);
    void Unsubscribe(SubscriptionToken token);
    void Publish<TEvent>(TEvent eventData);
}

public readonly record struct DamageAppliedEvent(
    EntityId Source,
    EntityId Target,
    int Amount,
    HitZone HitZone,
    bool IsCritical);

public readonly record struct EntityDiedEvent(
    EntityId Entity,
    EntityId? Killer,
    DeathCause Cause);
```

### Rules

1. Events are past-tense facts: `DamageApplied`, not `ApplyDamage`.
2. Commands call the owning service; events notify observers after the mutation succeeds.
3. Subscribers must retain and dispose their `SubscriptionToken` during their owner
   lifecycle (`OnEnable`/`OnDisable` or equivalent adapter boundary).
4. The bus catches no gameplay exceptions silently. In development, a handler failure
   is logged with the event type and subscriber; production policy is defined during QA.
5. Publishing is synchronous and ordered by subscription registration for the MVP.
6. Event handlers must not recursively publish unbounded chains; use progression or
   command boundaries for multi-step workflows.
7. Stage-local subscriptions are disposed during `StageContext.Shutdown()`.

### Event Categories

- **Domain events:** committed state changes (`DamageApplied`, `EntityDied`, `ItemAdded`).
- **Lifecycle events:** bootstrap/stage changes (`GameReady`, `StageReady`, `StageUnloading`).
- **Presentation events:** derived feedback requests (`PlayHitFeedback`, `PlayBossWarning`).

Domain events are authoritative. Presentation events may be derived by presenters and
must not be consumed as gameplay truth.

## Alternatives Considered

### Alternative 1: Direct system references

- **Description**: Each system holds references to every consumer it calls.
- **Pros**: Simple control flow and easy local debugging.
- **Cons**: High coupling, difficult scene cleanup, poor test isolation, and fragile
  growth as HUD/audio/loot/progression consumers increase.
- **Rejection Reason**: Conflicts with the architecture's one-way dependency rule.

### Alternative 2: Unity global messaging or string-based broadcasts

- **Description**: Broadcast event names through a global string/object message system.
- **Pros**: Low setup cost and no explicit interface list.
- **Cons**: Runtime typos, weak discoverability, unclear payload contracts, difficult
  refactoring, and hidden subscription lifetime.
- **Rejection Reason**: Not safe enough for a first game with many stateful systems.

### Alternative 3: Typed in-process event bus (chosen)

- **Description**: Typed immutable events with explicit subscription tokens and one
  persistent bus owned by Bootstrap.
- **Pros**: Strong contracts, testable outside scenes, clear ownership, and easy fan-out.
- **Cons**: Requires lifecycle discipline and can hide control flow if overused.
- **Selection Reason**: Provides decoupling without introducing networking, ECS, or a
  larger framework beyond the MVP needs.

## Consequences

### Positive

- Combat, loot, progression, HUD, audio, and VFX can evolve independently.
- Event contracts can be tested with plain C# unit tests.
- Stage unload has one cleanup boundary.
- Presentation cannot directly mutate gameplay state through event payloads.

### Negative

- Debugging requires event tracing in addition to call-stack inspection.
- Subscription leaks are possible if lifecycle cleanup is skipped.
- Synchronous handlers can create frame spikes if handlers do expensive work.

### Risks and Mitigations

- **Hidden control flow:** keep commands for state changes and document every domain event.
- **Subscription leak:** return disposable/token handles and assert zero stage subscriptions
  after `StageContext.Shutdown()`.
- **Allocation pressure:** use readonly event payloads and profile high-frequency events;
  do not publish per-frame movement events.
- **Recursive event chains:** prohibit a handler from synchronously triggering the same
  event type without an explicit guard.

## GDD Requirements Addressed

| GDD System | Requirement | How This ADR Addresses It |
|---|---|---|
| `player-controller.md` | UI, audio, VFX react to movement, shooting, hurt, dodge, and pickup results. | Presenters subscribe to committed typed events rather than owning gameplay rules. |
| `combat-shooting.md` | Each hit produces clear hit, critical, weakpoint, blocked, and kill feedback. | Combat publishes typed result events consumed by FeedbackPresenter and HUD. |
| `combat-shooting.md` | Combat does not own inventory, health, loot, or rewards. | Commands target owning services; events notify them after committed results. |
| `systems-index.md` | Event architecture is a Foundation boundary for Core and Presentation systems. | Bootstrap owns the bus and StageContext owns stage subscription cleanup. |

## Performance Implications

- **CPU**: Synchronous dispatch is predictable; handlers must remain small and defer heavy work.
- **Memory**: Typed readonly payloads reduce accidental copies; avoid per-frame event publishing.
- **Load Time**: Negligible; the bus is initialized during Bootstrap.
- **Network**: None for the MVP.

## Migration Plan

No runtime event system exists yet. Implement the bus and `SubscriptionToken` in a
plain C# assembly first. Add unit tests for ordering, unsubscribe, handler failure,
and stage cleanup. Route the first three flows through it: `DamageApplied`,
`EntityDied`, and `StageReady`.

## Validation Criteria

- Unit test confirms subscribers receive the correct typed payload.
- Unit test confirms registration order is deterministic.
- Unit test confirms unsubscribed handlers receive no further events.
- Play-mode test confirms all stage-local subscriptions are removed after unload.
- Play-mode test confirms `EntityDied` reaches HUD/VFX/loot exactly once.
- Profiler confirms no per-frame movement event allocation in the MVP.
- Unity 6.5 verification confirms no deprecated or version-specific global messaging
  API is required.

## Related Decisions

- `docs/architecture/architecture.md`
- `docs/architecture/adr-0001-scene-management-and-bootstrap.md`
- `design/gdd/player-controller.md`
- `design/gdd/combat-shooting.md`
