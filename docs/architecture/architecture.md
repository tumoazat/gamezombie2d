# Dark Anime Pixel Zombie Survival — Master Architecture

## Document Status

- Version: 1.0-draft
- Last Updated: 2026-09-09
- Engine: Unity 6.5
- Language: C#
- GDDs Covered: game concept, Player Controller, Combat and Shooting, Enemy AI: Zombies
- Systems Index: `design/gdd/systems-index.md`
- Architecture Status: Draft — Foundation ADRs still required
- Technical Director Sign-Off: Pending — Task/subagent tool unavailable in this runtime

## Architecture Constraints and Knowledge Gaps

Unity 6.5 is pinned but is beyond the reliable model knowledge cutoff. The local
reference library currently contains only `VERSION.md`; `breaking-changes.md`,
`deprecated-apis.md`, `current-best-practices.md`, and module references are not
present. This blueprint therefore prefers stable Unity concepts and isolates
engine-specific code behind adapters. Any package, API signature, or workflow
decision must be verified against Unity's official Unity 6.5 documentation before
implementation.

Known risk domains:

- **HIGH:** Input System package version and action-map workflow.
- **HIGH:** Scene loading, lifecycle, and serialization behavior in Unity 6.5.
- **HIGH:** 2D rendering and pixel-perfect camera configuration.
- **MEDIUM:** Runtime UI choice and input integration.
- **MEDIUM:** Addressables and asset loading; defer until content volume requires it.

## Architecture Principles

1. **Data owns tuning; systems own rules.** Weapon, enemy, item, recipe, and upgrade
   values live in data assets or plain runtime data, while gameplay services apply rules.
2. **Gameplay logic is testable without scenes.** Damage, cooldown, inventory,
   progression, and formulas use plain C# domain objects where practical.
3. **Presentation observes gameplay.** UI, VFX, audio, hit flashes, and camera shake
   react to events and do not become the source of combat truth.
4. **One-way dependencies.** Lower layers never call feature or presentation layers.
5. **MVP scope is protected.** New content cannot require a new cross-cutting system
   without an ADR; cut crafting recipes before expanding the architecture.

## Technical Requirements Baseline

Extracted from 3 gameplay GDDs plus the systems index. Requirements from systems
whose GDDs are not written yet remain provisional and must be added when those GDDs
are authored.

| Req ID | Source | Requirement | Domain |
|---|---|---|---|
| TR-player-001 | player-controller | Keyboard/mouse and gamepad provide independent movement and aim. | Input |
| TR-player-002 | player-controller | Movement, dodge, hurt, interaction, and death are explicit states. | Core |
| TR-player-003 | player-controller | Dodge has cooldown, short invulnerability, and configurable tuning. | Core |
| TR-player-004 | player-controller | Interaction is range- and availability-gated. | Gameplay |
| TR-player-005 | player-controller | Input loss stops movement and cannot create unintended actions. | Input |
| TR-player-006 | player-controller | Controller formulas and state transitions are NUnit-testable. | Testing |
| TR-combat-001 | combat-shooting | Weapon data defines fire rate, magazine, ammo type, damage, range, spread, and recoil. | Data |
| TR-combat-002 | combat-shooting | Hit resolution supports hit zones, criticals, falloff, resistance, stagger, and weak points. | Combat |
| TR-combat-003 | combat-shooting | Hitscan and projectile weapons share a common hit-result contract. | Combat |
| TR-combat-004 | combat-shooting | Reloading supports magazine reloads and per-shell shotgun reloads. | Combat |
| TR-combat-005 | combat-shooting | Ammo is split into magazine and reserve state and persists at checkpoints. | State |
| TR-combat-006 | combat-shooting | One projectile cannot apply repeated damage to the same collider unintentionally. | Combat |
| TR-combat-007 | combat-shooting | Combat feedback communicates shot, hit zone, damage result, kill, and blocked hit. | Presentation |
| TR-combat-008 | combat-shooting | Damage, reload, penetration, ammo, and fire interval have NUnit coverage. | Testing |
| TR-ai-001 | enemy-ai-zombies | Zombie behavior has explicit perception, pursuit, attack, stagger, and death states. | AI |
| TR-ai-002 | enemy-ai-zombies | Active zombie count, tick rate, and simulation tier are budgeted. | Performance |
| TR-ai-003 | enemy-ai-zombies | Attack tokens and escape-arc rules prevent unfair simultaneous attacks. | Fairness |
| TR-ai-004 | enemy-ai-zombies | Zombie formulas handle boundary values without invalid output. | Testing |
| TR-foundation-001 | systems-index | Stable item, weapon, ammo, enemy, and recipe IDs are shared across systems. | Data |
| TR-foundation-002 | systems-index | Scene, checkpoint, event, and save boundaries are defined before coding. | Foundation |
| TR-platform-001 | technical-preferences | MVP targets 60 FPS / 16.6 ms on the primary platform. | Performance |
| TR-platform-002 | technical-preferences | UI and critical flows support keyboard/mouse and gamepad without hover-only actions. | UX |

## System Layer Map

```text
PLATFORM
  Unity adapters, Input System adapter, scene/persistence adapters, platform settings

FOUNDATION
  GameBootstrap, service lifetime, event bus, time source, save boundary,
  data catalog, Player Controller, Health/Damage, Camera, Pixel Art Pipeline

CORE
  Combat/Shooting, Enemy AI, Loot/Pickups, Inventory/Equipment,
  Resource Economy, Input command routing

FEATURE
  Gun Upgrades, Trimmed Crafting, Stage Progression, Locked Routes,
  Boss Encounter, Government Cleanup Force

PRESENTATION
  HUD/Menus, Combat Feedback, Audio/Music, camera feedback, story presentation
```

The systems index assigns Save and Checkpoint and Lightweight Story Delivery to
Polish. This architecture treats their runtime boundaries as Foundation/Feature
contracts while their content and polish remain later-phase work.

## Module Ownership

| Module | Owns | Exposes | Consumes |
|---|---|---|---|
| `GameBootstrap` | Startup order and service composition | `Initialize()`, readiness event | Platform adapters, data catalog |
| `InputGateway` | Device actions and disconnect safety | `GameplayInputFrame`, action events | Unity input adapter |
| `PlayerMotor` | Position, velocity, movement state, dodge state | Movement state and command methods | Input, collision adapter |
| `PlayerStateMachine` | Player action state and eligibility (`Exploring`, `Hurt`, `Dead`, etc.) | State transitions, action gates | Input, HealthService, InteractionCoordinator |
| `InteractionCoordinator` | Interaction target selection and session lifecycle | Start/progress/cancel/complete events | PlayerStateMachine, target registry, InputGateway |
| `HealthService` | HP, invulnerability, death | `DamageResult`, health events | Damage requests |
| `CombatService` | Fire/reload/hit resolution orchestration | Fire commands, hit results | Weapon data, health, projectiles |
| `EnemyBrain` | Perception and state transitions | Intent/attack requests | Player read model, navigation adapter |
| `InventoryService` | Carried items, ammo, equipment | Query/mutate commands | Item catalog, loot events |
| `EconomyService` | Drop and cost rules | Reward and affordability queries | Stage context, inventory |
| `ProgressionService` | Objectives, gates, stage completion | Objective events | Combat, loot, interaction |
| `SaveService` | Save schema and checkpoint snapshots | Save/load commands | Approved state providers |
| `EventBus` | Typed gameplay event delivery | Subscribe/publish | No gameplay ownership |
| `HudPresenter` | UI display state | View-model updates | Events and read models |
| `FeedbackPresenter` | VFX/audio/camera feedback | Feedback commands | Events and presentation data |

### Dependency Rules

- `CombatService` may request damage through `HealthService`; it may not mutate HP.
- `InventoryService` owns ammo counts; `CombatService` requests consumption and receives
  a success/failure result.
- `EnemyBrain` emits attack intent; a combat/damage resolver validates range, timing,
  and target state before applying damage.
- Presentation modules subscribe to events and never become authoritative for state.
- Feature modules depend on Core contracts, not on Unity scene objects directly.

## Data Model

Authoring data uses ScriptableObject assets for stable, designer-tunable definitions:

- `WeaponDefinition`: weapon ID, ammo type, fire mode, damage profile, range, reload,
  spread, recoil, and feedback references.
- `EnemyDefinition`: enemy ID, health, movement, perception, attack, stagger, and
  simulation-tier values.
- `ItemDefinition`: item ID, category, stack rules, display data, and persistence flags.
- `RecipeDefinition`: recipe ID, inputs, outputs, station requirement, and MVP availability.
- `UpgradeDefinition`: upgrade ID, target weapon, modifier type, cost, and cap.

Runtime state uses serializable plain data records keyed by stable IDs. Asset references
are not used as save-file identity. Save data must contain a schema version and tolerate
missing optional fields when content changes.

## Data Flow

### Frame Update

```text
Device input
  -> InputGateway
  -> PlayerMotor / CombatService commands
  -> domain state changes
  -> typed gameplay events
  -> HUD + VFX + Audio + Camera feedback
```

Input is sampled once per frame into an immutable command snapshot. Simulation code
consumes the snapshot; presentation reads resulting state/events. No background thread
is required for the MVP gameplay loop.

### Combat Event Flow

```text
FireCommand
  -> CombatService validates player state and ammo
  -> Projectile/Hitscan adapter produces HitCandidate
  -> HitResolver calculates damage/stagger/weakpoint result
  -> HealthService applies result
  -> DamageApplied / EntityDied / WeaponFired events
  -> HUD, VFX, audio, loot, progression
```

### Save / Load

```text
CheckpointReached
  -> SaveService requests snapshots from approved providers
  -> SaveData { schemaVersion, stage, objectives, inventory, equipment, upgrades }
  -> platform persistence adapter

Load
  -> validate schema and IDs
  -> restore foundation state
  -> restore inventory/equipment
  -> restore stage/objective state
  -> publish GameRestored
```

### Initialization Order

1. Platform and time adapters.
2. Data catalog and configuration validation.
3. Event bus and save service.
4. Input gateway and scene context.
5. Player, health, combat, inventory, and enemy services.
6. Progression and feature services.
7. HUD, audio, VFX, and camera presenters.

## API Boundaries

Contracts below are domain-level C# interfaces. Unity-specific types stay inside
adapters or scene composition code.

```csharp
public interface IInputGateway
{
    GameplayInputFrame ReadFrame();
    event Action<InputDeviceStatus> DeviceStatusChanged;
}

public interface IHealthService
{
    DamageResult ApplyDamage(DamageRequest request);
    bool TryHeal(HealRequest request);
    HealthSnapshot Read(EntityId entity);
}

public interface ICombatService
{
    FireResult TryFire(FireCommand command);
    ReloadResult TryReload(ReloadCommand command);
}

public interface IInventoryService
{
    bool TryConsume(ItemId itemId, int amount);
    bool TryAdd(ItemId itemId, int amount);
    InventorySnapshot Read();
}

public interface IProgressionService
{
    ObjectiveState ReadObjective(ObjectiveId id);
    bool TryComplete(ObjectiveId id, ObjectiveCompletion completion);
}

public interface ISaveService
{
    SaveResult WriteCheckpoint(CheckpointId checkpointId);
    LoadResult RestoreCheckpoint(CheckpointId checkpointId);
}
```

Invariants:

- Entity IDs and item IDs are stable and validated before use.
- A dead entity cannot issue new gameplay commands.
- Inventory mutation is atomic: failed consumption produces no partial mutation.
- Damage is applied at most once per accepted hit event.
- Presentation events describe a committed result; they cannot commit gameplay state.

## ADR Audit and Required Decisions

`ADR-0001` is now Accepted. The following decisions are required before
implementation begins:

### Foundation — must accept before coding

1. **Scene management and bootstrap lifetime** — persistent services, scene loading,
   stage transitions, and restart behavior.
2. **Typed event architecture** — event bus versus direct interfaces and event lifetime.
3. **Save/checkpoint schema** — serialized state, versioning, migration, and platform storage.
4. **Input abstraction** — Input System action maps, device switching, disconnect behavior,
   and the domain input contract.
5. **Data asset and stable-ID strategy** — ScriptableObject authoring, validation, and
   runtime lookup for weapons, items, enemies, recipes, and upgrades.
6. **2D rendering and pixel camera rules** — pixel scale, camera framing, sorting, and
   readability budget.

### Core — required before relevant systems

7. **Health, damage, and death ownership** — shared HP, immunity, healing, death,
   duplicate-hit protection, and actor-state boundaries (`ADR-0007`).
8. **Combat hit-resolution contract** — hitscan/projectile unification, hit zones,
   penetration, and damage ownership (`ADR-0008`).
9. **Enemy simulation budget** — active cap, tick tiers, attack tokens, and fairness rules (`ADR-0009`).
10. **Player interaction and state contract** — interaction eligibility, cancellation,
    completion, and explicit player action states (`ADR-0010`).
11. **Inventory/economy ownership** — atomic item transactions, stack limits, and reward flow (`ADR-0011`).

### Later / defer

12. Runtime UI implementation choice and screen composition.
13. Addressables/content catalog adoption.
14. Audio routing and VFX pooling details.

## Traceability Snapshot

| Requirement Group | Architecture Coverage | ADR Needed |
|---|---|---|
| Player input and movement | InputGateway, PlayerMotor, API contracts | ADR-0004 |
| Player interaction and state | PlayerStateMachine, InteractionCoordinator, target contract | ADR-0010 |
| Health, damage, and death | HealthService, DamageRequest, death flow | ADR-0007 |
| Combat and damage | CombatService, HitResolver, hit flow | ADR-0008 |
| Enemy simulation/fairness | EnemyBrain boundary and budgets | ADR-0009 |
| Inventory/economy ownership | InventoryService, EconomyService, atomic transactions | ADR-0011 |
| Stable gameplay data | Data Model and catalog boundary | ADR-0005 |
| Save/checkpoint | SaveService and versioned schema | ADR-0003 |
| Scene/bootstrap lifecycle | Initialization order | ADR-0001 |
| Event communication | EventBus and dependency rules | ADR-0002 |
| Pixel readability/performance | Platform budgets and rendering boundary | ADR-0006 |

Current coverage is architectural only; ADR-0001 is accepted, while the remaining
Foundation requirements still need Accepted ADR coverage. The next architecture review
must verify every Foundation requirement against those decisions.

| ADR | Decision | Status |
|---|---|---|
| ADR-0001 | Scene management and bootstrap lifetime | Accepted |
| ADR-0002 | Typed event architecture | Accepted |
| ADR-0003 | Save and checkpoint schema | Accepted |
| ADR-0004 | Input abstraction and device adaptation | Accepted |
| ADR-0005 | Stable data IDs and runtime data catalog | Accepted |
| ADR-0006 | Pixel rendering and camera readability | Accepted |
| ADR-0007 | Health, damage, and death ownership | Accepted |
| ADR-0008 | Combat hit-resolution contract | Accepted |
| ADR-0009 | Enemy AI simulation and fairness | Accepted |
| ADR-0010 | Player interaction and state contract | Accepted |
| ADR-0011 | Inventory and economy ownership | Accepted |

## Open Questions

| ID | Question | Priority | Resolution |
|---|---|---|---|
| QQ-001 | Which Unity 6.5 Input System package/API version is pinned? | High | ADR-0004 + official docs |
| QQ-002 | Which primary platform is used for the 60 FPS budget? | High | Technical preferences update |
| QQ-003 | Are stages separate scenes or one scene with additive rooms? | High | ADR-0001 |
| QQ-004 | Is runtime HUD UI Toolkit or uGUI for the MVP? | Medium | UX/ADR decision |
| QQ-005 | What player-facing persistence is required between the three stages? | Medium | ADR-0003 + Save GDD |

## Handoff

This blueprint is ready to drive Foundation and Core ADR implementation planning,
but gameplay implementation should wait until the relevant Proposed ADRs are
reviewed and accepted. The next architecture step is to review ADR-0011, then run
`/test-setup` and `/ux-design` before the next `/architecture-review`.
