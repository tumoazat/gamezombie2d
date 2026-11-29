# Unit tests

Unit tests for pure C# gameplay contracts. Keep these tests independent of scenes
and Unity objects where possible.

Initial targets:

- HealthService: damage, healing, immunity, death, duplicate HitId
- HitResolver: hit zones, falloff, resistance, stagger, penetration
- PlayerStateMachine: state transitions and action gates
- InteractionCoordinator: range, availability, cancellation, one-time completion
- InventoryService: atomic transactions, capacity, stack limits, duplicate transaction IDs
- EnemyBrain: token limits, tick tiers, escape-arc floor, wake/sleep transitions
