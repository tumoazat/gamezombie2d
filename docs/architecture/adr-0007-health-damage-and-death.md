# ADR-0007: Health, Damage, and Death Ownership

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
| **References Consulted** | `docs/engine-reference/unity/VERSION.md`; `docs/architecture/architecture.md`; current gameplay GDDs |
| **Post-Cutoff APIs Used** | None in the domain contract; Unity-specific lifecycle code stays in adapters |
| **Verification Required** | Verify Unity 6.5 lifecycle, serialization, Play Mode test behavior, and scene composition before implementation |

## ADR Dependencies

| Field | Value |
|---|---|
| **Depends On** | ADR-0001: Scene Management and Bootstrap Lifetime; ADR-0002: Typed Event Architecture |
| **Enables** | Combat hit resolution, Enemy AI, Boss Encounter, Loot and Progression |
| **Blocks** | Damage, healing, death, enemy attack, boss damage, and player fail-state implementation |
| **Ordering Note** | Health ownership must be accepted before Combat and Enemy AI define their final damage integration contracts. |

## Context

### Problem Statement

Player, zombies, soldiers, and bosses all need shared health, damage, healing,
immunity, stagger, and death rules. Without a single owner, Combat, AI, and
presentation code can mutate HP independently and produce inconsistent death,
duplicate damage, loot, or checkpoint behavior.

### Constraints

- The MVP supports player, zombie, soldier, and boss actors through one contract.
- Gameplay logic must be testable without scenes.
- Combat must not own health, inventory, loot, or rewards.
- Death must be deterministic and must stop further gameplay actions.
- Damage and healing must be safe at boundary values.
- The first game must avoid an ECS/DOTS requirement for basic actor health.

### Requirements

- One authoritative service owns current and maximum HP.
- Damage requests identify source, target, cause, amount, stagger, and a unique hit.
- Immunity is checked before damage is committed.
- A hit cannot apply damage twice to the same target.
- Healing is clamped and cannot revive a dead entity in the MVP.
- Death is resolved exactly once and emits a typed event after mutation succeeds.
- The result is usable by HUD, VFX, audio, AI, loot, progression, and save systems.

## Decision

Use a plain C# `HealthService` as the sole authority for health mutation. Unity
components and scene objects adapt into this service but do not own the health rules.

Combat and hit-resolution systems calculate the damage result, then submit a
`DamageRequest`. Enemy AI submits attack results through the same contract. The
`HealthService` validates immunity and entity state, applies the accepted mutation,
and publishes `DamageApplied` or `EntityDied` through ADR-0002's event bus.

The service owns damage immunity windows and exposes an explicit request for the
player dodge module or another gameplay mechanic to begin immunity. A transient
hurt reaction is reported in the damage result and event payload; Player Controller
maps it to its `Hurt` state without writing HP itself.

```text
Combat / Enemy Attack
        |
        | DamageRequest
        v
HealthService
  | validate state, immunity, HitId
  | mutate HP / death state
  v
DamageResult
        |
        +--> DamageApplied --> HUD / VFX / Audio / AI
        +--> EntityDied    --> Loot / Progression / Save / AI
```

### Key Interfaces

```csharp
public interface IHealthService
{
    DamageResult ApplyDamage(DamageRequest request);
    bool TryHeal(HealRequest request);
    bool TryBeginImmunity(EntityId entity, ImmunityRequest request);
    HealthSnapshot Read(EntityId entity);
}
```

`DamageRequest` contains at least:

```text
HitId
Source
Target
Amount
StaggerAmount
DamageCause
CanInterrupt
```

The service must enforce these invariants:

- An entity in `Dead` state cannot receive damage or healing.
- A request with `Amount <= 0` is rejected without mutation.
- Active immunity is checked before HP is changed.
- A `HitId` can be committed at most once for one target.
- HP is always clamped to `[0, MaxHealth]`.
- If lethal damage and stagger occur together, `Death` wins.
- `DamageApplied` and `EntityDied` publish only after successful mutation.
- The service does not decide loot, rewards, animation, UI, or audio.

### Ownership Boundaries

| Concern | Owner |
|---|---|
| Current/max HP | `HealthService` |
| Damage calculation, hit zone, critical, falloff | Combat / Hit Resolver |
| Attack intent | Enemy AI |
| Dodge immunity request | Player / Dodge module |
| Stagger reaction | Enemy AI / actor state |
| Death event | `HealthService` |
| Loot after death | Loot system |
| Checkpoint restart | Save / Stage system |
| HUD, VFX, and audio feedback | Presentation systems |

## Alternatives Considered

### Alternative 1: Health on every actor `MonoBehaviour`

- **Description**: Each player, zombie, boss, and soldier prefab owns its own HP logic.
- **Pros**: Fast to prototype and visually local in Unity.
- **Cons**: Duplicates rules and makes shared edge cases drift between actor types.
- **Rejection Reason**: Conflicts with the testable domain-layer architecture and creates inconsistent death behavior.

### Alternative 2: Combat writes directly to HP

- **Description**: Combat and enemy attack scripts modify target health fields directly.
- **Pros**: Short call path for shooting prototypes.
- **Cons**: Couples every damage source to every actor and breaks ownership of healing, immunity, and death.
- **Rejection Reason**: Violates the architecture rule that Combat requests damage but does not mutate HP.

### Alternative 3: ECS/DOTS health pipeline

- **Description**: Represent all health and damage as ECS components and systems.
- **Pros**: Scales well for very large actor counts and data-oriented simulation.
- **Cons**: Adds conversion, debugging, authoring, and integration cost before the MVP needs it.
- **Rejection Reason**: The current scope and active-zombie budget do not justify making DOTS a foundation dependency.

## Consequences

### Positive

- One deterministic health contract works for all actor categories.
- Combat, AI, loot, and presentation remain independently testable.
- Duplicate damage and post-death actions have explicit safeguards.
- Future hit-resolution and Enemy AI ADRs can depend on a stable interface.

### Negative

- The service needs explicit runtime registration for every health-bearing entity.
- Hit IDs and immunity ownership add data and lifecycle bookkeeping.
- Some actor-specific reactions must be expressed as events or adapters instead of direct calls.

### Risks

- **Risk**: A stale hit-ID cache could grow or reject a valid later hit.
  **Mitigation**: Scope deduplication to an accepted projectile/attack lifetime and test cleanup.
- **Risk**: Player dodge and health immunity can become unsynchronized.
  **Mitigation**: Use explicit begin-immunity requests with duration and reason, and test the complete dodge window.
- **Risk**: Subscribers may trigger duplicate loot or progression on repeated death events.
  **Mitigation**: Make death transition one-way and publish `EntityDied` exactly once.

## GDD Requirements Addressed

| GDD System | Requirement | How This ADR Addresses It |
|---|---|---|
| `player-controller.md` | HP, hurt, short immunity, and death are separate from movement/input ownership. | `HealthService` owns HP and immunity; Player Controller consumes the result and maps hurt/death to its state machine. |
| `player-controller.md` | Damage during dodge is ignored during the immunity window. | Dodge requests a bounded immunity window from `HealthService`. |
| `combat-shooting.md` | Combat does not own health or damage mutation. | Combat submits `DamageRequest`; only `HealthService` mutates HP. |
| `combat-shooting.md` | Stagger and death have deterministic priority. | `DamageResult` resolves lethal damage before stagger and returns the committed outcome. |
| `combat-shooting.md` | A projectile cannot damage the same collider repeatedly. | `HitId` deduplication is mandatory at the health boundary. |
| `enemy-ai-zombies.md` | HP reaching zero enters `Death`, releases threat, and stops damage. | `EntityDied` is emitted once and consumers disable further attack behavior. |
| `enemy-ai-zombies.md` | Health/Damage owns death resolution and damage immunity. | Ownership is explicit in the service boundary. |
| `systems-index.md` | Shared Health, Damage, and Death foundation system. | One domain service serves player, zombie, soldier, and boss actors. |

## Performance Implications

- **CPU**: O(1) validation and mutation per accepted damage/heal request; no per-frame polling required.
- **Memory**: Small runtime snapshot per health-bearing entity plus bounded hit-ID tracking.
- **Load Time**: Health definitions and actor registrations are validated during bootstrap.
- **Network**: None for the MVP.

## Migration Plan

1. Define domain records: `EntityId`, `DamageRequest`, `DamageResult`, `HealRequest`, `HealthSnapshot`, and `ImmunityRequest`.
2. Implement a plain C# `HealthService` with NUnit tests for invariants and edge cases.
3. Add Unity adapters for actor registration and lifecycle cleanup.
4. Route player dodge immunity through the service.
5. Route Combat and Enemy AI damage through `ApplyDamage`.
6. Subscribe HUD, feedback, loot, progression, and save consumers to committed events.
7. Remove any direct HP writes from actor, weapon, and enemy scripts.

## Validation Criteria

- NUnit tests cover damage, healing, immunity, death, and duplicate `HitId` handling.
- A dead entity rejects subsequent damage and healing.
- Lethal damage publishes exactly one `EntityDied` event.
- Damage during the dodge immunity window is rejected without HP mutation.
- Healing clamps to `MaxHealth` and does not revive dead entities.
- Simultaneous lethal damage and stagger resolves to `Death`.
- Play Mode validation confirms player death locks gameplay input.
- Combat and Enemy AI contain no direct writes to health state.

## Related Decisions

- `docs/architecture/adr-0001-scene-management-and-bootstrap.md`
- `docs/architecture/adr-0002-typed-event-architecture.md`
- `docs/architecture/adr-0003-save-and-checkpoint-schema.md`
- `docs/architecture/architecture.md`
- `design/gdd/player-controller.md`
- `design/gdd/combat-shooting.md`
- `design/gdd/enemy-ai-zombies.md`
- `design/gdd/systems-index.md`
