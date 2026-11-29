# ADR-0005: Stable Data IDs and Runtime Data Catalog

## Status

Accepted

## Date

2026-09-09

## Engine Compatibility

| Field | Value |
|---|---|
| **Engine** | Unity 6.5 |
| **Domain** | Core / Data |
| **Knowledge Risk** | HIGH — pinned version is beyond the local knowledge cutoff |
| **References Consulted** | `docs/engine-reference/unity/VERSION.md`; `docs/architecture/architecture.md`; current GDDs |
| **Post-Cutoff APIs Used** | ScriptableObject authoring is isolated behind data asset types; exact Unity 6.5 editor behavior must be verified |
| **Verification Required** | Verify asset validation, domain reload behavior, build inclusion, and runtime lookup behavior in Unity 6.5 |

## ADR Dependencies

| Field | Value |
|---|---|
| **Depends On** | ADR-0001: Scene Management and Bootstrap Lifetime; ADR-0003: Save and Checkpoint Schema |
| **Enables** | Combat data, enemy data, inventory, loot, crafting, upgrades, save migration, balance iteration |
| **Blocks** | Gameplay implementation that references weapon/item/enemy/recipe definitions |
| **Ordering Note** | IDs must be defined before save providers and content systems write persistent state. |

## Context

The GDDs require shared data for weapons, ammo, enemies, items, recipes, and upgrades.
Combat, loot, inventory, economy, UI, and save all need to refer to the same content
without duplicating values or using scene object references. Save data also needs IDs
that remain stable when assets move, prefabs are replaced, or display names change.

The MVP is small, so the solution should be simpler than a database service while still
supporting editor validation, deterministic lookup, and future content additions.

## Requirements

- Every persistable gameplay definition has a stable explicit ID.
- Display names and asset paths are not save identity.
- IDs are unique within their type and validated before entering a build.
- Runtime lookup is read-only after bootstrap validation.
- Data assets support designer tuning without hard-coding values in controllers.
- Missing or duplicate IDs fail validation early and produce actionable diagnostics.
- Save migration can map old IDs when content is renamed or retired.
- Systems can use typed IDs instead of raw asset references at domain boundaries.

## Decision

Use **ScriptableObject definition assets with explicit string IDs**, validated into a
read-only `DataCatalog` during Bootstrap. Each definition type has a typed runtime
wrapper and a dedicated catalog namespace.

```text
WeaponDefinition assets ─┐
EnemyDefinition assets  ─┼─> DataCatalog validation/indexing
ItemDefinition assets   ─┤          |
RecipeDefinition assets ─┤          v
UpgradeDefinition assets┘   typed read-only lookup
                                      |
             Combat / AI / Inventory / Economy / Save
```

### Definition Rules

Each asset contains:

- `Id`: stable lowercase slug, e.g. `weapon.pistol.service`.
- `SchemaVersion`: data shape version for editor/runtime validation.
- Authoring values and references to other definitions by typed ID or validated asset reference.
- Display metadata separate from identity.
- `IsMvpEnabled` and content tier where applicable.

IDs are never generated from filenames, display names, GUIDs exposed to saves, or scene
instance IDs. Renaming a display name does not change identity. Retiring content keeps
the old ID in a migration map when existing saves may reference it.

### Catalog Contract

```csharp
public interface IDataCatalog
{
    bool TryGetWeapon(WeaponId id, out WeaponDefinitionRuntime definition);
    bool TryGetEnemy(EnemyId id, out EnemyDefinitionRuntime definition);
    bool TryGetItem(ItemId id, out ItemDefinitionRuntime definition);
    bool TryGetRecipe(RecipeId id, out RecipeDefinitionRuntime definition);
    bool TryGetUpgrade(UpgradeId id, out UpgradeDefinitionRuntime definition);
    CatalogValidationReport Validate();
}
```

The catalog is built once during Bootstrap, validates uniqueness and references, then
exposes read-only lookup. Runtime systems do not scan Resources or project folders and
do not mutate definition assets.

### Validation Rules

- Duplicate IDs are build-blocking errors.
- Empty/invalid IDs are build-blocking errors.
- Missing required references are build-blocking errors.
- Cyclic recipe/upgrade references are errors unless explicitly supported by a future ADR.
- Out-of-range gameplay values are warnings or errors according to the definition type.
- Disabled/non-MVP definitions may exist but cannot be referenced by MVP stage data.

## Alternatives Considered

### Alternative 1: Hard-coded constants and switch statements

- **Description**: Store all weapon/item/enemy values in C# code.
- **Pros**: Fast first implementation and easy compiler navigation.
- **Cons**: Poor tuning workflow, duplicated values, code changes for content edits,
  and weak save identity.
- **Rejection Reason**: Conflicts with the project's data-driven balance and weapon-building pillar.

### Alternative 2: Asset GUIDs as save identity

- **Description**: Persist Unity asset GUIDs and resolve them at runtime.
- **Pros**: GUIDs are automatically generated and often unique in the project.
- **Cons**: Coupling to asset identity, migration complexity after replacement, and
  poor portability across content pipelines/builds.
- **Rejection Reason**: Save data needs deliberate, human-auditable IDs.

### Alternative 3: Explicit IDs plus validated ScriptableObject catalog (chosen)

- **Description**: Author definitions as assets, assign explicit stable IDs, and index
  them once into a typed read-only catalog.
- **Pros**: Fast designer iteration, stable saves, early validation, and clear runtime ownership.
- **Cons**: Requires editor/build validation and discipline when retiring content.
- **Selection Reason**: Best fit for the small MVP and future save migration needs.

## Consequences

### Positive

- Weapon upgrades, loot, inventory, and save state share one identity system.
- Designers can tune data without rewriting combat/controller logic.
- Duplicate or missing content is caught before gameplay starts.
- Runtime lookups are deterministic and easy to unit test.

### Negative

- Every new content asset requires an explicit ID and validation.
- ID renames require migration entries when old saves must remain valid.
- Bootstrap startup has a finite catalog validation cost.

### Risks and Mitigations

- **ID collision:** build validation fails with both asset paths listed.
- **Silent content removal:** migration map and required/optional reference policy.
- **Runtime mutation:** expose immutable runtime views and make authoring assets read-only at runtime.
- **Catalog omissions:** explicit catalog source plus validation report; verify build inclusion.

## GDD Requirements Addressed

| GDD System | Requirement | How This ADR Addresses It |
|---|---|---|
| `combat-shooting.md` | Weapon data drives damage, RPM, magazine, range, recoil, ammo, and upgrades. | WeaponDefinition and UpgradeDefinition provide stable, validated data. |
| `player-controller.md` | Weapon data and upgrade data are separate from controller logic. | PlayerMotor consumes typed runtime definitions through services. |
| `systems-index.md` | Item and Recipe Database is a Foundation bottleneck. | Item/Recipe definitions and catalog create one authoritative data boundary. |
| `adr-0003-save-and-checkpoint-schema.md` | Save state uses stable IDs and supports migration. | Explicit IDs and retirement mappings are part of the catalog contract. |

## Performance Implications

- **CPU**: Catalog indexing happens once at Bootstrap; runtime lookups are dictionary-based.
- **Memory**: Definitions are shared; runtime wrappers avoid duplicated authoring data.
- **Load Time**: Validation adds startup work proportional to content count; measure as content grows.
- **Network**: None for the MVP.

## Migration Plan

Create base definition classes and typed ID structs, then implement catalog validation
with the first pistol, zombie, ammo, healing item, and upgrade definitions. Add save
migration mappings only when an ID is retired or intentionally renamed. Never reuse an
old ID for a different gameplay meaning.

## Validation Criteria

- Unit test resolves each definition type by valid ID.
- Unit test rejects duplicate, empty, and malformed IDs.
- Unit test rejects missing required references and invalid value ranges.
- Build validation reports every catalog error with asset path and ID.
- Runtime test confirms catalog is read-only after Bootstrap.
- Save test resolves persisted IDs after asset display names and file paths change.
- Migration test maps a retired ID to its replacement without changing unrelated data.
- Unity 6.5 verification confirms ScriptableObject assets are included and validated in the target build workflow.

## Related Decisions

- `docs/architecture/architecture.md`
- `docs/architecture/adr-0001-scene-management-and-bootstrap.md`
- `docs/architecture/adr-0003-save-and-checkpoint-schema.md`
- `design/gdd/systems-index.md`
