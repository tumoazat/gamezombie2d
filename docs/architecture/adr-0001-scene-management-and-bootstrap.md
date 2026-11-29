# ADR-0001: Scene Management and Bootstrap Lifetime

## Status

Accepted

## Date

2026-09-09

## Engine Compatibility

| Field | Value |
|---|---|
| **Engine** | Unity 6.5 |
| **Domain** | Core / Scene Management |
| **Knowledge Risk** | HIGH — pinned version is beyond the local knowledge cutoff |
| **References Consulted** | `docs/engine-reference/unity/VERSION.md`; Unity official Unity 6 manual references |
| **Post-Cutoff APIs Used** | None intentionally; use a thin adapter around Unity scene APIs |
| **Verification Required** | Verify lifecycle ordering, async scene activation, duplicate service prevention, and restart behavior in the Unity 6.5 project |

## ADR Dependencies

| Field | Value |
|---|---|
| **Depends On** | None |
| **Enables** | ADR-0002 event architecture; ADR-0003 save/checkpoint; stage progression implementation |
| **Blocks** | Foundation and Core gameplay scenes until accepted |
| **Ordering Note** | Accept before implementing stage transitions or persistent gameplay services. |

## Context

### Problem Statement

The MVP has a main menu, three stages, safe rooms/checkpoints, death/restart flow,
and persistent gameplay services. Without an explicit bootstrap and scene boundary,
input, event subscriptions, save state, and data catalogs can be duplicated or
initialized in the wrong order.

### Constraints

- Unity 6.5 is the pinned engine version and version-specific lifecycle behavior must
  be verified in the project.
- The game is a small solo MVP with no networked session authority.
- Stage transitions must preserve approved player state without preserving transient
  combat objects.
- Restart after death must stop active combat simulation and restore a known checkpoint.
- The architecture must support keyboard/mouse and gamepad from the first playable slice.

### Requirements

- One persistent bootstrap owns service composition and initialization order.
- A stage scene owns stage-local enemies, pickups, routes, and presentation bindings.
- Persistent services must survive stage transitions without duplicate instances.
- Stage loading must expose a completion point before gameplay input is re-enabled.
- Save/checkpoint restoration must occur before the stage becomes interactive.
- Scene code must call domain interfaces rather than create hidden cross-system coupling.

## Decision

Use a **persistent Bootstrap scene plus one active stage scene**. The Bootstrap scene
contains `GameBootstrap` and the persistent service composition root. Stage scenes are
loaded one at a time through `ISceneLoader`; they contain only stage-local content and
scene adapters.

```text
Bootstrap Scene (persistent)
  GameBootstrap
    -> DataCatalog
    -> EventBus
    -> InputGateway
    -> SaveService
    -> Inventory / Progression / Combat services
    -> SceneLoader

Active Stage Scene (replaceable)
  StageContext
    -> Player composition
    -> Enemies and encounters
    -> Pickups and locked routes
    -> Camera and stage presentation
```

`GameBootstrap` is the only composition root. It validates that a single instance
exists, initializes services in the architecture order, and publishes `GameReady`
only after the active stage and checkpoint state are restored. Scene-local objects
register with the existing services during `StageContext.Initialize()` and unregister
when the stage is unloaded.

### Stage Transition Protocol

1. `ProgressionService` commits the stage transition intent.
2. Input gateway enters `TransitionLocked`; no new gameplay commands are accepted.
3. Stage-local systems stop spawning and combat simulation is drained.
4. `SaveService` writes a checkpoint if the transition requires one.
5. `SceneLoader` unloads the old stage and loads the new stage.
6. `StageContext` validates required references and registers stage-local entities.
7. `SaveService` restores approved state for the new stage.
8. Presentation binds to the new stage context.
9. Input returns to gameplay and `StageReady` is published.

### Restart Protocol

1. `HealthService` publishes `PlayerDied`.
2. Combat and enemy simulation enter a stopped state.
3. The failure UI offers restart or return to menu.
4. Restart unloads/reloads the active stage through `SceneLoader`.
5. `SaveService` restores the last committed checkpoint.
6. Stage-local transient objects are recreated; persistent inventory/progression is
   restored from the checkpoint snapshot.

### Key Interfaces

```csharp
public interface ISceneLoader
{
    Task<StageLoadResult> LoadStageAsync(StageId stageId, CancellationToken token);
    Task UnloadActiveStageAsync(CancellationToken token);
    StageId? ActiveStage { get; }
}

public interface IGameBootstrap
{
    BootstrapState State { get; }
    Task InitializeAsync(CancellationToken token);
    event Action<GameReadyEvent> GameReady;
}

public interface IStageContext
{
    StageId StageId { get; }
    void Initialize(StageInitializationData data);
    void Shutdown();
}
```

The interfaces use domain types. `Scene`, `MonoBehaviour`, and Unity async-operation
types remain inside the Unity adapter implementing `ISceneLoader`.

## Alternatives Considered

### Alternative 1: One scene containing all three stages

- **Description**: Keep all content in one scene and enable/disable stage sections.
- **Pros**: Simple initial loading; no transition API.
- **Cons**: Larger scene state, more accidental cross-stage references, harder reset,
  worse iteration and memory control.
- **Rejection Reason**: Conflicts with the compact but distinct three-stage structure
  and makes transient-state cleanup less reliable.

### Alternative 2: Every stage owns its own persistent service instances

- **Description**: Each stage scene creates its own input, inventory, save, and event services.
- **Pros**: Local ownership appears simple at first.
- **Cons**: Duplicate subscriptions, lost inventory, inconsistent state, and difficult
  checkpoint restoration.
- **Rejection Reason**: Violates the architecture principle that persistent state has one owner.

### Alternative 3: Persistent Bootstrap plus replaceable stage scene (chosen)

- **Description**: Persistent services live in Bootstrap; stage-local content is loaded
  and unloaded through a single scene loader.
- **Pros**: Clear lifecycle, testable boundaries, predictable restart, and safe state ownership.
- **Cons**: Requires explicit initialization protocol and Unity lifecycle verification.
- **Selection Reason**: Best fit for the MVP's stage progression, save boundary, and
  low-complexity service composition.

## Consequences

### Positive

- One authoritative initialization order.
- Stage transitions can preserve only approved state.
- Restart reliably recreates transient combat state.
- Scene-local content can be tested and iterated independently.
- Event and save ADRs get a stable lifecycle boundary.

### Negative

- Bootstrap composition becomes an important piece of Foundation code.
- Async load failure and cancellation need explicit handling.
- Developers must avoid placing persistent services in stage scenes.

### Risks

- **Unity lifecycle mismatch:** verify actual Unity 6.5 ordering in a test scene.
- **Duplicate registration:** add development assertions for duplicate service and event registration.
- **Partially loaded stage:** keep input locked until `StageReady` and fail closed on validation errors.
- **Save during transition:** serialize only after transition intent is committed and before unload.

## GDD Requirements Addressed

| GDD System | Requirement | How This ADR Addresses It |
|---|---|---|
| `player-controller.md` | Stage flow activates doors, checkpoints, and exit points. | StageContext owns stage-local interactions while ProgressionService remains persistent. |
| `player-controller.md` | Save/checkpoint restores state after death or transition. | SaveService is a persistent service and restoration occurs before input unlock. |
| `combat-shooting.md` | Combat stops on death and does not create new actions. | Restart protocol stops combat before stage reload and keeps input locked. |
| `systems-index.md` | Stage progression and objectives control the three-stage structure. | SceneLoader and ProgressionService define the stage transition boundary. |
| `systems-index.md` | Save and Checkpoint stores stage progress, inventory, and upgrades. | Persistent services own state while stage objects remain transient. |

## Performance Implications

- **CPU**: Scene transitions are infrequent; no per-frame cost beyond one bootstrap state check and normal service updates.
- **Memory**: Only the active stage's transient content is resident in the MVP; verify actual unload behavior in Unity 6.5.
- **Load Time**: Loading may create a short transition; show a minimal transition screen and keep input disabled until ready.
- **Network**: None for the MVP.

## Migration Plan

The project has no gameplay runtime architecture to migrate. Create the Bootstrap
scene and `SceneLoader` adapter first, then move any future persistent services out of
stage scenes. Add lifecycle assertions before adding more stage content.

## Validation Criteria

- A play-mode test loads Bootstrap once and asserts that a second bootstrap is rejected.
- A stage transition preserves inventory, upgrades, and objective state.
- A stage transition destroys stage-local enemies, pickups, and transient projectiles.
- A death/restart cycle restores the latest checkpoint and does not duplicate event listeners.
- Input remains locked until `StageReady` and resumes exactly once.
- A failed or cancelled load leaves the game in a recoverable menu/error state.
- Unity 6.5 project verification confirms the chosen scene-loading lifecycle and no deprecated API is used.

## Related Decisions

- `docs/architecture/architecture.md`
- Future ADR-0002: Typed Event Architecture
- Future ADR-0003: Save and Checkpoint Schema
- `design/gdd/systems-index.md`
