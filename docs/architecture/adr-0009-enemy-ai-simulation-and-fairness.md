# ADR-0009: Enemy AI Simulation Budget and Fairness

## Status

Accepted

## Date

2026-09-10

## Engine Compatibility

| Field | Value |
|---|---|
| **Engine** | Unity 6.5 |
| **Domain** | AI / Navigation / Core Scripting |
| **Knowledge Risk** | HIGH — pinned version is beyond the local knowledge cutoff |
| **References Consulted** | `docs/engine-reference/unity/VERSION.md`; `docs/architecture/architecture.md`; ADR-0001; ADR-0002; ADR-0007; ADR-0008; `design/gdd/enemy-ai-zombies.md` |
| **Post-Cutoff APIs Used** | None intentionally; navigation and physics queries remain adapter concerns |
| **Verification Required** | Verify Unity 6.5 navigation/query behavior, Physics2D visibility checks, and profiler results on the primary target |

## ADR Dependencies

| Field | Value |
|---|---|
| **Depends On** | ADR-0001: Scene Management and Bootstrap Lifetime; ADR-0002: Typed Event Architecture; ADR-0006: Pixel Rendering and Camera Readability; ADR-0007: Health, Damage, and Death Ownership; ADR-0008: Combat Hit Resolution Contract |
| **Enables** | Combat encounters, Stage Progression, Boss Encounter, Government Cleanup Force, and encounter tuning |
| **Blocks** | Final zombie behavior implementation and any encounter claiming a fixed active-zombie or attack-token budget |
| **Ordering Note** | Movement/navigation is kept behind adapters; this ADR fixes simulation and fairness contracts independently of the eventual navigation implementation. |

## Context

### Problem Statement

The MVP needs enough zombies to create pressure while remaining readable and within
the 60 FPS budget. Unbounded full-rate AI would waste CPU and allow several enemies
to attack simultaneously, producing unfair unavoidable damage. The game therefore
needs an explicit simulation budget and a deterministic fairness layer.

### Constraints

- MVP has three zombie roles: slow, fast, and tank.
- Only a small number of zombies may prepare or perform attacks simultaneously.
- The player must retain a dynamic escape arc of at least 60 degrees in normal MVP encounters.
- Zombies outside the camera may chase or reposition but cannot begin an attack.
- New visible zombies need a readable delay before they may attack.
- AI cannot secretly increase movement speed to compensate for difficulty.
- Movement may be smoother than decision updates; decision frequency is the budgeted work.
- Health, damage, loot, and rewards remain owned by their respective systems.

### Requirements

- Use `Full`, `Throttled`, `Sleeping`, and `Dead` simulation tiers.
- Budget decision ticks at 10–15 Hz for Full and 3–5 Hz for Throttled.
- Default MVP attack tokens to 2, with a hard pre-playtest maximum of 3.
- Allow no more than one fast zombie to hold an attack token at a time.
- Deny new attack tokens when the player's escape arc would fall below 60 degrees.
- Require at least 0.75 seconds of visible presence before a new zombie can attack.
- Release tokens and threat sectors immediately on death or cancelled telegraph.

## Decision

Use an `EnemyBrain` domain module with two separate layers:

1. **Simulation layer** selects the update tier and decision tick for each zombie.
2. **Behavior/fairness layer** owns state transitions, pressure sectors, attack-token
   allocation, telegraph eligibility, and anti-stuck rules.

Navigation, collision, camera visibility, and Unity timing are accessed through
adapters. The AI does not depend directly on a scene object or a specific navigation
package.

```text
Player Read Model + Camera Bounds + Encounter Budget
                         |
                         v
                 EnemyBrain Scheduler
             /        |          \
          Full     Throttled    Sleeping
             \        |          /
              Behavior State Machine
                         |
              Pressure / Token Allocator
                         |
              Telegraph -> Active -> Recovery
                         |
       AttackIntent / StateChanged / DeathNotification
```

### Simulation Tiers

| Tier | Decision rate | Allowed behavior |
|---|---:|---|
| `Full` | 10–15 Hz | Full perception, reposition, token requests, attack state updates |
| `Throttled` | 3–5 Hz | Reduced perception and repositioning; no new attack without eligibility checks |
| `Sleeping` | 0–1 Hz | No pathfinding or attack; wakes on player proximity, damage, or encounter activation |
| `Dead` | 0 Hz | No behavior; releases token, sector, and blocking collision |

Movement interpolation may run separately from decision ticks, but it must not create
new attack decisions between scheduled ticks.

### Fairness Rules

- `maxAttackTokens = baseTokens + encounterBonus`; MVP defaults to `2` and does not exceed `3` before playtest evidence.
- `maxFastZombieTokens = 1` in the MVP.
- A zombie must be inside camera bounds, have a valid target, and have been visible for at least `0.75s` before entering `Telegraph`.
- A zombie outside camera bounds may chase or reposition but cannot enter `Telegraph` or `Active`.
- Token requests are ranked by distance, role priority, time waiting, and current pressure sector; ties resolve deterministically by stable entity ID.
- When the player's predicted escape arc is below `60°`, deny tokens from the blocked side and force at least one nearby zombie to `Reposition`.
- Zombies without tokens may approach, hold a sector, or reposition; they may not form a solid blocking wall.
- `Telegraph -> Active` validates target and phase again; invalid targets cancel the attack and release the token.
- `Active` commits one attack result through the Combat/Health contracts; `Recovery` prevents immediate token reacquisition.

### Key Interfaces

```csharp
public interface IEnemyBrain
{
    void Tick(EnemyTickContext context);
    EnemyIntent ReadIntent(EntityId enemy);
    void ApplyHitReaction(HitReaction reaction);
}

public interface IAttackTokenAllocator
{
    bool TryAcquire(AttackRequest request, out AttackToken token);
    void Release(AttackToken token, TokenReleaseReason reason);
}
```

The AI owns behavior state, simulation tier, token requests/releases, pressure-sector
intent, and role behavior. It consumes player read state, collision queries, camera
visibility, combat hit reactions, spawn configuration, and tuning data. It emits
state changes, attack telegraph/active windows, death notifications, and debug budget data.

## Alternatives Considered

### Alternative 1: Full-rate AI for every active zombie

- **Description**: Every zombie runs perception, pathfinding, and attack decisions every frame.
- **Pros**: Simple mental model and immediately responsive behavior.
- **Cons**: Poor scalability, unnecessary CPU cost, and no fairness control over simultaneous attacks.
- **Rejection Reason**: Conflicts with the 60 FPS target and the MVP's readable-pressure pillar.

### Alternative 2: Pure distance-based throttling without attack tokens

- **Description**: Reduce updates for distant zombies but let every nearby zombie attack when ready.
- **Pros**: Easy to implement and improves raw CPU cost.
- **Cons**: Does not prevent attack stacking, camera-hidden attacks, or escape-arc collapse.
- **Rejection Reason**: Performance alone does not guarantee fair combat.

### Alternative 3: Scripted attack waves only

- **Description**: Encounters pre-author every attack timing and position.
- **Pros**: Maximum control over fairness and performance.
- **Cons**: Breaks reactive zombie behavior, replayability, and the intended pressure/reposition loop.
- **Rejection Reason**: Keep scripted sequencing for special encounters, not the baseline zombie system.

## Consequences

### Positive

- AI cost is explicit and profileable by tier and active cap.
- Attack fairness is a contract instead of an emergent accident.
- Navigation implementation can change without rewriting behavior ownership.
- Debug overlays can expose states, tokens, sectors, and simulation tier before final art exists.

### Negative

- Token allocation and escape-arc calculation add encounter bookkeeping.
- Lower tick rates can make distant zombies feel less responsive if wake rules are weak.
- Camera bounds become part of attack eligibility and must be tested with different resolutions.

### Risks

- **Risk**: Token priority starves one zombie role.
  **Mitigation**: Include wait time and role priority in deterministic scoring and expose it in debug data.
- **Risk**: Escape-arc estimation is inaccurate around walls or narrow corridors.
  **Mitigation**: Use collision queries plus a conservative safety bonus; reduce pressure when uncertain.
- **Risk**: Large spawn counts still exceed the frame budget.
  **Mitigation**: Enforce an active cap, profile Full-tier counts, and move distant actors to Sleeping.
- **Risk**: A state transition at a reduced tick misses a player dodge or death.
  **Mitigation**: Revalidate target/death state at Telegraph and Active boundaries through authoritative services.

## GDD Requirements Addressed

| GDD System | Requirement | How This ADR Addresses It |
|---|---|---|
| `enemy-ai-zombies.md` | Explicit perception, pursuit, attack, stagger, and death states. | Behavior state machine is separate from simulation tier and has explicit transition gates. |
| `enemy-ai-zombies.md` | Active count, tick rate, and simulation tier are budgeted. | Full/Throttled/Sleeping tiers and encounter active cap define the budget. |
| `enemy-ai-zombies.md` | Attack tokens and escape arcs prevent unfair simultaneous attacks. | Token allocator, fast-zombie limit, and 60° escape-arc rule are mandatory. |
| `enemy-ai-zombies.md` | Zombies outside camera cannot attack. | Camera visibility is required before Telegraph and Active. |
| `enemy-ai-zombies.md` | New visible zombies receive readable delay. | `visibleSpawnDelay` is fixed at a minimum of 0.75 seconds. |
| `enemy-ai-zombies.md` | Death releases threat and stops further damage. | Dead tier releases tokens/sectors and delegates damage stop to ADR-0007. |
| `combat-shooting.md` | AI reacts to hit/stagger while Combat owns damage calculation. | AI consumes hit reactions and changes behavior state without calculating damage. |
| `systems-index.md` | Enemy AI is a Core system supporting Combat and Stage Flow. | EnemyBrain exposes intent and events through stable domain interfaces. |

## Performance Implications

- **CPU**: Full-tier decision work is bounded by active cap and 10–15 Hz; Throttled actors run at 3–5 Hz; Sleeping actors perform no pathfinding.
- **Memory**: Per-actor state, token/sector membership, and bounded debug data.
- **Load Time**: Role and simulation tuning are validated through the data catalog.
- **Network**: None for the MVP.

## Migration Plan

1. Define simulation tiers, behavior states, attack-token records, and `EnemyTickContext`.
2. Implement deterministic token allocation and escape-arc calculations as plain C# code.
3. Add an adapter for player read state, camera visibility, collision queries, and navigation.
4. Implement one slow zombie with debug overlay before adding fast and tank roles.
5. Connect ADR-0008 hit reactions and ADR-0007 death results.
6. Add profiler instrumentation for Full-tier count, decision time, token usage, and visible attack starts.
7. Validate the budget on the primary platform before increasing active cap or encounter bonus.

## Validation Criteria

- NUnit tests cover token limits, fast-zombie limit, tie-breaking, escape-arc floor, tick tiers, and wake/sleep transitions.
- A zombie outside camera bounds cannot enter `Telegraph` or `Active`.
- A newly visible zombie cannot request an attack token before `0.75s`.
- No encounter grants more than two default attack tokens or three pre-playtest.
- Fewer than 60° of escape arc denies pressure from the blocked side and triggers repositioning.
- Stagger during `Telegraph` cancels the attack and releases its token.
- Death releases token/sector state exactly once and prevents further attack intent.
- Full-tier AI and encounter pressure remain within the 60 FPS / 16.6 ms target on the primary platform.
- Debug overlay exposes behavior state, simulation tier, token holder, sector, and distance.

## Related Decisions

- `docs/architecture/adr-0001-scene-management-and-bootstrap.md`
- `docs/architecture/adr-0002-typed-event-architecture.md`
- `docs/architecture/adr-0006-pixel-rendering-and-camera-readability.md`
- `docs/architecture/adr-0007-health-damage-and-death.md`
- `docs/architecture/adr-0008-combat-hit-resolution.md`
- `docs/architecture/architecture.md`
- `design/gdd/enemy-ai-zombies.md`
- `design/gdd/combat-shooting.md`
- `design/gdd/systems-index.md`
