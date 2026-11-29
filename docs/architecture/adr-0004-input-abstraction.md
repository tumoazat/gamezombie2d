# ADR-0004: Input Abstraction and Device Adaptation

## Status

Accepted

## Date

2026-09-09

## Engine Compatibility

| Field | Value |
|---|---|
| **Engine** | Unity 6.5 |
| **Domain** | Input |
| **Knowledge Risk** | HIGH — pinned version is beyond the local knowledge cutoff |
| **References Consulted** | `docs/engine-reference/unity/VERSION.md`; `Packages/manifest.json`; project architecture blueprint |
| **Pinned Package** | `com.unity.inputsystem` 1.19.0 — verify compatibility with the Unity 6.5 editor before implementation |
| **Post-Cutoff APIs Used** | Input System package APIs are isolated inside the adapter |
| **Verification Required** | Verify action asset behavior, device disconnect callbacks, control schemes, UI input integration, and package compatibility in Unity 6.5 |

## ADR Dependencies

| Field | Value |
|---|---|
| **Depends On** | ADR-0001: Scene Management and Bootstrap Lifetime |
| **Enables** | Player Controller, Combat and Shooting, HUD/Menu navigation, platform adaptation |
| **Blocks** | Gameplay input implementation and input-dependent integration tests |
| **Ordering Note** | Input commands must remain domain-level; gameplay systems must not depend directly on InputAction callbacks. |

## Context

The MVP requires keyboard/mouse and gamepad support from the start, with partial touch
support later. Movement and aim are independent; gameplay also needs fire, reload,
dodge, interact, weapon swap, pause, and menu navigation. The GDD requires input loss
to stop movement and never create an unintended shot or weapon change.

The package manifest already pins `com.unity.inputsystem` to 1.19.0, but the local
Unity 6.5 reference library does not contain package-specific documentation. The
engine package must therefore be isolated and verified before implementation.

## Requirements

- Support keyboard/mouse and gamepad with the same gameplay commands.
- Keep movement and aim as separate vector inputs.
- Normalize device differences before gameplay systems consume input.
- Detect device disconnect and clear held gameplay actions safely.
- Keep gameplay input locked during scene loading, death, pause, and UI modal states.
- Provide an input buffer only where explicitly defined by the Player Controller GDD.
- Allow aim assist for analog/touch without changing the mouse contract.
- Make input mapping testable without Unity devices.

## Decision

Use Unity's Input System through a single `UnityInputAdapter` that maps action maps
into an engine-agnostic `GameplayInputFrame`. `InputGateway` owns mode/lock state and
exposes commands to gameplay; `PlayerMotor` and `CombatService` never read
`InputAction` directly.

```text
Keyboard/Mouse ─┐
Gamepad        ─┼─> UnityInputAdapter
Touch (later)  ─┘          |
                            v
                    InputGateway
                  (device + lock state)
                            |
                            v
                 GameplayInputFrame snapshot
                    ├─> PlayerMotor
                    ├─> CombatService
                    └─> UI command router
```

### Action Maps

- **Gameplay:** Move, Aim, Fire, Reload, Dodge, Interact, SwapWeapon, UseItem.
- **UI:** Navigate, Submit, Cancel, Point, Click, Pause.
- **Debug:** development-only reset and diagnostic actions; excluded from release builds.

Only one gameplay or UI map is active for a given mode. Scene transitions and modal
menus use `InputGateway.SetLock(InputLockReason)` rather than disabling arbitrary
actions from gameplay systems.

### Domain Snapshot

```csharp
public readonly record struct GameplayInputFrame(
    Vector2 Move,
    Vector2 Aim,
    bool FirePressed,
    bool FireHeld,
    bool ReloadPressed,
    bool DodgePressed,
    bool InteractPressed,
    bool SwapWeaponPressed,
    InputDeviceKind Device,
    bool IsValid);

public interface IInputGateway
{
    GameplayInputFrame ReadFrame();
    void SetLock(InputLockReason reason, bool locked);
    event Action<InputDeviceStatus> DeviceStatusChanged;
}
```

`ReadFrame()` returns neutral values while gameplay input is locked or invalid. A
device disconnect immediately clears held buttons and publishes `DeviceStatusChanged`.
The gameplay layer never infers a press from a stale held value after reconnect.

### Device Rules

- Keyboard/mouse is the default desktop control scheme.
- Gamepad uses left stick for movement and right stick for aim.
- Gamepad/touch aim assist is applied after raw input normalization and before the
  `GameplayInputFrame` is consumed by combat.
- Mouse aim uses screen-to-world conversion in the adapter/camera boundary, not in
  `CombatService`.
- Touch is a later adapter implementation and does not change the gameplay contract.

### Timing and Buffering

Input is sampled once per frame into an immutable snapshot. Edge actions (`Pressed`)
are consumed once. Held axes/buttons are neutralized when the lock state changes.
The Player Controller may configure a small command buffer for dodge/reload/weapon
swap, but the buffer belongs to the gateway/controller boundary and expires on state
change or death.

## Alternatives Considered

### Alternative 1: Read legacy `UnityEngine.Input` directly in gameplay scripts

- **Description**: Player and combat components poll legacy input APIs themselves.
- **Pros**: Familiar and quick for a prototype.
- **Cons**: Poor device abstraction, scattered mappings, difficult disconnect handling,
  and direct coupling to engine APIs.
- **Rejection Reason**: Conflicts with the package already pinned and the multi-device requirement.

### Alternative 2: Separate controller code paths per device

- **Description**: Keyboard, gamepad, and touch each implement separate player/combat paths.
- **Pros**: Device-specific tuning is straightforward locally.
- **Cons**: Duplicated gameplay logic, drift between platforms, and inconsistent edge cases.
- **Rejection Reason**: Makes input loss and gameplay parity harder to guarantee.

### Alternative 3: Input System adapter plus domain snapshot (chosen)

- **Description**: One adapter translates action maps into a stable gameplay contract.
- **Pros**: Device parity, testable domain logic, centralized lock/disconnect behavior,
  and future touch support without gameplay rewrites.
- **Cons**: Requires explicit action asset setup and Unity package verification.
- **Selection Reason**: Best fit for the GDD's keyboard/mouse + gamepad requirement and
  the architecture's engine-boundary rule.

## Consequences

### Positive

- Gameplay systems remain independent of Input System package types.
- Device disconnects fail safe by producing neutral input.
- UI and gameplay can use separate action maps and lock reasons.
- Input mapping can be covered by adapter and domain tests.

### Negative

- Action asset configuration becomes a versioned project artifact.
- Device-specific bugs require testing each control scheme.
- A poorly managed lock state can make the game appear unresponsive.

### Risks and Mitigations

- **Package mismatch:** verify `com.unity.inputsystem` 1.19.0 against Unity 6.5 before coding.
- **Stuck input:** clear held values on disconnect, focus loss, pause, and lock transition.
- **Aim inconsistency:** test mouse, gamepad, and touch normalization separately.
- **Lock leaks:** use scoped lock tokens or balanced reason-based locks with development assertions.

## GDD Requirements Addressed

| GDD System | Requirement | How This ADR Addresses It |
|---|---|---|
| `player-controller.md` | Movement and aim are independent and work on keyboard/mouse and gamepad. | Gameplay action maps map to independent `Move` and `Aim` vectors. |
| `player-controller.md` | Input loss must not create movement or unintended actions. | Disconnect/focus handling clears held values and returns a neutral snapshot. |
| `combat-shooting.md` | Aim assist applies only to analog/touch, not mouse. | Aim assist is applied in the adapter after device identification. |
| `combat-shooting.md` | Fire, reload, dodge, and swap are explicit commands. | Edge-triggered fields are exposed in `GameplayInputFrame`. |
| `systems-index.md` | Input and Platform Adaptation is a Foundation MVP system. | The adapter centralizes device mapping and leaves platform-specific code at the boundary. |

## Performance Implications

- **CPU**: One input snapshot per frame; no gameplay polling from multiple components.
- **Memory**: Small value-type snapshot; avoid allocating per input event.
- **Load Time**: Action assets load during Bootstrap and validate before `GameReady`.
- **Network**: None for the MVP.

## Migration Plan

The project has no gameplay input implementation. Validate the pinned package first,
create action maps and control schemes, implement the adapter/gateway, then connect
PlayerMotor and CombatService through the domain snapshot. Add device disconnect and
focus-loss tests before implementing full combat controls.

## Validation Criteria

- Unit test maps representative action values into the correct `GameplayInputFrame`.
- Unit test confirms locked input is neutral for movement, fire, reload, dodge, and swap.
- Unit test confirms disconnect clears held actions and emits device status once.
- Integration test confirms keyboard/mouse and gamepad drive the same player commands.
- Integration test confirms mouse aim does not receive aim assist.
- Integration test confirms gamepad/touch aim assist is bounded and configurable.
- Play-mode test confirms scene transition, pause, death, and UI modal states lock input.
- Unity 6.5 verification confirms Input System 1.19.0 package compatibility and action API behavior.

## Related Decisions

- `docs/architecture/architecture.md`
- `docs/architecture/adr-0001-scene-management-and-bootstrap.md`
- `design/gdd/player-controller.md`
- `design/gdd/combat-shooting.md`
- `Packages/manifest.json`
