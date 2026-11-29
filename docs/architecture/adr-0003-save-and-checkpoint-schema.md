# ADR-0003: Save and Checkpoint Schema

## Status

Accepted

## Date

2026-09-09

## Engine Compatibility

| Field | Value |
|---|---|
| **Engine** | Unity 6.5 |
| **Domain** | Core / Persistence |
| **Knowledge Risk** | HIGH — pinned version is beyond the local knowledge cutoff |
| **References Consulted** | `docs/engine-reference/unity/VERSION.md`; project architecture blueprint |
| **Post-Cutoff APIs Used** | None intentionally; storage is isolated behind an adapter |
| **Verification Required** | Verify platform storage path, write atomicity, async behavior, and application pause/quit behavior in Unity 6.5 |

## ADR Dependencies

| Field | Value |
|---|---|
| **Depends On** | ADR-0001: Scene Management and Bootstrap Lifetime; ADR-0002: Typed Event Architecture |
| **Enables** | Save and Checkpoint system; death restart; stage transitions; vertical slice persistence |
| **Blocks** | Checkpoint stories and persistent progression implementation |
| **Ordering Note** | The schema is accepted before gameplay code writes persistent state. |

## Context

The game needs to restore a compact but meaningful state after death and between
stages: current stage, completed objectives, inventory, equipped weapons, ammo,
upgrades, and checkpoint location. Stage enemies, projectiles, temporary drops, and
presentation state should not be persisted.

The project targets multiple platforms, so the persistence mechanism must not leak
platform-specific paths into gameplay systems. Save corruption, partial writes, stale
content IDs, and future schema changes must fail safely instead of silently creating
an impossible run.

## Requirements

- Save only approved durable state, never live Unity object references.
- Use stable IDs for stages, items, weapons, upgrades, and objectives.
- Include a schema version and content/build metadata.
- Write checkpoints atomically so a failed write cannot replace the last valid save.
- Validate all IDs and bounds on load; unknown optional content is skippable, while
  unknown required content invalidates the save with a recoverable error.
- Keep one manual/automatic checkpoint slot for the MVP plus a safe backup slot.
- Save operations must not block the gameplay thread for an observable duration.
- Emit typed save lifecycle events through ADR-0002's event bus.

## Decision

Use a **versioned, ID-based DTO schema** serialized by `SaveService` and stored through
an `IStorageAdapter`. Save data is plain serializable data, not a scene, prefab,
ScriptableObject reference, or `MonoBehaviour` snapshot.

```text
Gameplay state providers
  -> SaveService collects approved snapshots
  -> SaveData DTO (schemaVersion + contentVersion + checksum)
  -> serializer
  -> temporary storage file
  -> flush/verify
  -> atomic replace of active slot
  -> backup slot retained
```

### Save Schema

```csharp
[Serializable]
public sealed class SaveData
{
    public int SchemaVersion;
    public string ContentVersion;
    public string SaveId;
    public string Checksum;
    public StageSaveData Stage;
    public ObjectiveSaveData[] Objectives;
    public InventorySaveData Inventory;
    public EquipmentSaveData Equipment;
    public UpgradeSaveData[] Upgrades;
}

[Serializable]
public sealed class StageSaveData
{
    public string StageId;
    public string CheckpointId;
    public int Attempt;
}
```

The schema uses string IDs at the persistence boundary for readability and migration.
Runtime systems may map them to validated strongly typed IDs after load. Quantities,
indices, and enum values are range-checked before state is committed.

### Persisted State

- Current stage and checkpoint ID.
- Completed objective IDs and one-way progression flags.
- Inventory item IDs and quantities.
- Equipped weapon IDs and weapon slot selection.
- Magazine/reserve ammo state where the GDD requires it.
- Accepted weapon upgrade IDs and upgrade levels.
- Schema/content metadata and checksum.

### Never Persisted

- Active zombie/enemy instances and their current path queries.
- Projectiles, hit effects, VFX, audio playback, camera shake, and UI state.
- Transient combo/kill-chain timers unless a future GDD explicitly promotes them to durable state.
- Unity scene object references, instance IDs, or serialized component graphs.

### Atomic Write Protocol

1. Collect snapshots from state providers on the main thread at a checkpoint boundary.
2. Serialize and calculate checksum.
3. Write to a temporary slot.
4. Flush and validate the temporary data.
5. Replace the active slot atomically through `IStorageAdapter`.
6. Keep the previous active save as the backup slot until the replacement is verified.
7. Publish `SaveCompleted` or `SaveFailed`.

If any step fails, the previous active slot remains authoritative. The game must never
delete the last valid save before the replacement has passed validation.

### Load Protocol

1. Read active slot and validate checksum.
2. If invalid, attempt the backup slot.
3. Check schema version and run migrations in memory.
4. Validate IDs against the current `DataCatalog`.
5. Build a complete runtime snapshot without mutating live services.
6. Commit the snapshot atomically to inventory, progression, equipment, and stage services.
7. Publish `SaveRestored` only after all providers report success.

## Key Interfaces

```csharp
public interface ISaveService
{
    SaveResult WriteCheckpoint(CheckpointId checkpointId);
    LoadResult RestoreCheckpoint(CheckpointId checkpointId);
    SaveMetadata ReadMetadata();
}

public interface ISaveStateProvider
{
    SaveProviderId Id { get; }
    object CaptureSnapshot();
    ValidationResult ValidateSnapshot(object snapshot);
    void CommitSnapshot(object snapshot);
}

public interface IStorageAdapter
{
    Task<StorageResult> WriteAtomicAsync(string slot, ReadOnlyMemory<byte> payload,
        CancellationToken token);
    Task<StorageReadResult> ReadAsync(string slot, CancellationToken token);
    Task<bool> ExistsAsync(string slot, CancellationToken token);
}
```

`SaveService` owns ordering and atomic commit. Providers own their DTO mapping and
validation rules. The storage adapter owns platform paths and file replacement details.

## Alternatives Considered

### Alternative 1: Serialize the active scene and component graph

- **Description**: Save Unity objects, scene state, or prefab graphs directly.
- **Pros**: Appears to require less DTO code initially.
- **Cons**: Brittle IDs, large files, hidden transient state, poor migration story,
  and strong coupling to Unity serialization behavior.
- **Rejection Reason**: Unsafe for checkpoint recovery and multi-platform evolution.

### Alternative 2: PlayerPrefs for all save data

- **Description**: Store each value as a separate primitive preference key.
- **Pros**: Easy small settings storage.
- **Cons**: No atomic document boundary, weak validation, poor inventory representation,
  difficult migrations, and platform-specific behavior hidden from the schema.
- **Rejection Reason**: Not suitable for a structured gameplay checkpoint.

### Alternative 3: Versioned DTO plus atomic storage adapter (chosen)

- **Description**: Serialize approved state to a versioned document and atomically replace
  the active slot through a platform adapter.
- **Pros**: Testable, migratable, inspectable, resilient to partial writes, and independent
  of scene object lifetimes.
- **Cons**: Requires explicit providers, migrations, checksums, and validation tests.
- **Selection Reason**: Best balance of reliability and MVP scope.

## Consequences

### Positive

- Death restart restores a known, deterministic checkpoint.
- Save data survives scene reloads without preserving transient combat state.
- Content IDs and schema versions make future GDD additions migratable.
- Platform storage remains replaceable and testable.

### Negative

- Every durable system must explicitly define a provider and DTO.
- Migration code must be maintained when schema versions change.
- A corrupted save may force the player back to the backup slot or menu.

### Risks and Mitigations

- **Unknown IDs:** validate against DataCatalog and report a recoverable load error.
- **Power loss during write:** temp file plus backup slot and checksum.
- **Version mismatch:** migrate older schemas; reject newer schemas with a clear message.
- **Duplicate writes:** serialize checkpoint requests through SaveService.
- **Sensitive data exposure:** do not store secrets or platform credentials in save data.

## GDD Requirements Addressed

| GDD System | Requirement | How This ADR Addresses It |
|---|---|---|
| `player-controller.md` | Checkpoint state is restored after death or stage transition. | Stage and checkpoint IDs plus approved provider snapshots are restored before input unlock. |
| `combat-shooting.md` | Save weapon, ammo, and upgrade state at checkpoints. | Equipment, ammo, and upgrade DTOs use stable IDs and validated quantities. |
| `systems-index.md` | Save and Checkpoint stores stage progress, inventory, and upgrades. | The schema explicitly persists these domains and excludes transient scene state. |
| `architecture.md` | Persistence is owned by one Foundation service. | SaveService coordinates providers and the platform storage adapter. |

## Performance Implications

- **CPU**: Snapshot collection is bounded by the small MVP inventory and upgrade set.
- **Memory**: A temporary serialized buffer and backup slot are required during writes.
- **Load Time**: Checkpoint restore must complete before `StageReady`; measure on the primary platform.
- **Network**: None for the MVP.

## Migration Plan

Start at `SchemaVersion = 1`. Implement migrations as pure functions:

```text
SaveData v1 -> MigrateToV2(v1) -> MigrateToV3(v2) -> Runtime snapshot
```

Never mutate a loaded DTO in place while it is still the active slot. After a successful
migration, write the upgraded format at the next safe checkpoint. Keep at least one
previous migration test fixture under `tests/unit/`.

## Validation Criteria

- Unit test round-trips a complete MVP save DTO.
- Unit test rejects invalid checksum and falls back to the backup slot.
- Unit test rejects unknown required IDs without mutating live state.
- Unit test migrates the oldest supported schema to the current schema.
- Integration test verifies death/restart restores inventory, ammo, upgrades, and objective state.
- Integration test verifies stage-local enemies/projectiles are not restored.
- Integration test verifies a failed atomic write preserves the previous active save.
- Platform test verifies storage path and application pause/quit behavior on the primary target.

## Related Decisions

- `docs/architecture/architecture.md`
- `docs/architecture/adr-0001-scene-management-and-bootstrap.md`
- `docs/architecture/adr-0002-typed-event-architecture.md`
- `design/gdd/systems-index.md`
