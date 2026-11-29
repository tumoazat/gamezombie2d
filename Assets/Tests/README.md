# GameZombie test layout

- `Unit/` contains Edit Mode tests for pure domain logic.
- `Integration/` contains Play Mode tests for scene and service composition.
- Root `tests/unit/` and `tests/integration/` contain the test coverage map used by
  project planning and architecture traceability.

The project currently has no gameplay runtime assemblies. Add production assembly
definitions before adding references from these test assemblies.
