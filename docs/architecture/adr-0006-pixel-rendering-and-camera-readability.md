# ADR-0006: Pixel Rendering and Camera Readability

## Status

Accepted

## Date

2026-09-09

## Engine Compatibility

| Field | Value |
|---|---|
| **Engine** | Unity 6.5 |
| **Domain** | Rendering / 2D Camera |
| **Knowledge Risk** | HIGH — pinned version is beyond the local knowledge cutoff |
| **References Consulted** | `docs/engine-reference/unity/VERSION.md`; `Packages/manifest.json`; `ProjectSettings/GraphicsSettings.asset`; current GDDs |
| **Current Rendering Stack** | URP 17.5.0 with Unity 2D packages; no dedicated Pixel Perfect package is currently listed |
| **Post-Cutoff APIs Used** | No new rendering API is mandated; keep camera/pixel adapters isolated |
| **Verification Required** | Verify URP 2D renderer behavior, sprite filtering, pixel snapping, camera scaling, and target-platform performance in Unity 6.5 |

## ADR Dependencies

| Field | Value |
|---|---|
| **Depends On** | ADR-0001: Scene Management and Bootstrap Lifetime; ADR-0005: Stable Data IDs and Runtime Data Catalog |
| **Enables** | Camera and View Framing, Pixel Art Asset Pipeline, Combat Feedback and Readability, HUD layout |
| **Blocks** | Final sprite import defaults, camera prefab, and readability-sensitive VFX implementation |
| **Ordering Note** | Choose reference pixels-per-unit and target resolution before authoring large volumes of sprites. |

## Context

The game depends on readable dark pixel art: characters, zombies, pickups, bullets,
telegraphs, and routes must remain distinguishable while the screen is busy. The
concept calls for a dark oppressive environment with stronger highlights for player,
threats, pickups, and critical interactions. The Player Controller GDD requires a
fixed top-down camera with no rotation in the MVP.

The project already uses URP and 2D packages, but does not currently list a dedicated
Pixel Perfect package. The MVP needs a low-complexity rendering contract that avoids
blurred scaling, unstable sprite edges, and expensive post-processing.

## Requirements

- Use a fixed orthographic top-down camera with no runtime rotation in MVP.
- Preserve crisp sprite edges at supported target resolutions.
- Use point filtering and controlled sprite import settings for authored pixel art.
- Keep characters, bullets, pickups, warnings, and interactables readable over dark scenes.
- Support a primary platform at 60 FPS / 16.6 ms frame budget.
- Avoid post-processing that blurs or hides telegraphs and combat silhouettes.
- Keep camera follow and screen shake bounded so aim/readability remain stable.
- Allow future platform scaling without changing gameplay world units.

## Decision

Use URP's 2D rendering path with a fixed orthographic camera, explicit sprite import
defaults, point filtering for pixel art, and a small camera presentation adapter. Do
not add a dedicated pixel-perfect package until a Unity 6.5 verification pass proves
that the project needs it.

```text
World units / Sprite assets
  -> validated import settings (reference PPU, point filter, no unintended mipmaps)
  -> URP 2D renderer
  -> orthographic CameraRig
       ├─ integer-safe scale policy
       ├─ bounded follow
       ├─ room/stage bounds
       └─ limited shake/feedback
  -> platform display resolution
```

### Reference Settings

- Establish one project reference pixels-per-unit value before bulk asset import;
  default proposal: **16 PPU**, subject to asset-size validation.
- Use point filtering for gameplay pixel sprites and disable unintended smoothing.
- Keep authored sprite dimensions on the reference pixel grid.
- Use orthographic projection, fixed top-down rotation, and no camera roll.
- Define camera framing in world units; display scaling must not alter combat distances.
- Use integer-safe scale where possible; if the display cannot provide an integer scale,
  prefer controlled letterboxing or a documented fallback over arbitrary blur.
- Keep UI on its own scaling contract so HUD text remains readable at target resolutions.

### CameraRig Contract

```csharp
public interface ICameraRig
{
    void SetTarget(TransformHandle target);
    void SetBounds(CameraBounds bounds);
    void SetMode(CameraMode mode);
    void PlayFeedback(CameraFeedback feedback);
}
```

`CameraRig` owns follow smoothing, bounds, shake amplitude, and stage framing. Gameplay
systems may request a bounded feedback effect but cannot directly change camera projection,
rotation, or world scale.

### Readability Rules

- Player silhouette has priority over environmental decoration.
- Threat telegraphs use a consistent warm warning range (red/orange) plus shape/motion,
  never color alone.
- Pickups use category highlights defined by the visual design rules.
- Backgrounds remain darker and lower contrast than interactables and combat actors.
- VFX budgets are bounded; particle density must not conceal zombie positions or attack zones.
- Screen shake is short and capped; it cannot obscure aim, HUD, or boss telegraphs.

## Alternatives Considered

### Alternative 1: Unrestricted high-resolution camera rendering

- **Description**: Let the camera render at any display scale with default filtering.
- **Pros**: Simple setup and smooth arbitrary resolutions.
- **Cons**: Blurred pixel edges, unstable silhouettes, and weaker visual identity.
- **Rejection Reason**: Conflicts with the dark-anime pixel readability anchor.

### Alternative 2: Add a dedicated pixel-perfect package immediately

- **Description**: Add a package and make it authoritative for camera and sprite scaling.
- **Pros**: Potentially faster setup for pixel snapping and reference resolution.
- **Cons**: Adds a version/package dependency before Unity 6.5 compatibility is verified,
  and may constrain UI/camera behavior unnecessarily.
- **Rejection Reason**: Defer until a verified need exists; keep the initial contract portable.

### Alternative 3: URP 2D plus explicit project camera/import contract (chosen)

- **Description**: Use the existing URP/2D stack with project-owned import and camera rules.
- **Pros**: Minimal dependency growth, clear ownership, and enough control for the small MVP.
- **Cons**: Requires editor validation and a small amount of camera tooling.
- **Selection Reason**: Best fit for the current package baseline and first-game scope.

## Consequences

### Positive

- Stable pixel readability across combat, exploration, and boss telegraphs.
- Camera behavior is consistent and testable through one rig boundary.
- No immediate dependency on an unverified Unity 6.5 pixel package.
- VFX and lighting can be constrained around gameplay readability.

### Negative

- Non-integer display scaling may require letterboxing or a documented fallback.
- Art authors must follow the chosen reference PPU and pixel grid.
- Camera tooling and import validation become Foundation responsibilities.

### Risks and Mitigations

- **Wrong PPU choice:** validate with player/zombie/pickup mockups before bulk production.
- **Display blur:** test common target resolutions and enforce filter/import settings.
- **Over-dark scenes:** use contrast/readability playtest checks and controlled highlights.
- **Shake/VFX overload:** cap feedback values and profile busy encounters at 60 FPS.

## GDD Requirements Addressed

| GDD System | Requirement | How This ADR Addresses It |
|---|---|---|
| `game-concept.md` | Characters read clearly while environment stays dark and oppressive. | Contrast hierarchy, point filtering, and bounded effects preserve silhouettes. |
| `player-controller.md` | Camera is fixed top-down and does not rotate in MVP. | CameraRig owns a fixed orthographic, non-rotating camera contract. |
| `enemy-ai-zombies.md` | Active enemies and attacks remain readable under simulation pressure. | VFX/telegraph budgets and camera framing protect threat readability. |
| `systems-index.md` | Camera and Pixel Art Asset Pipeline are Foundation MVP systems. | Explicit PPU/import/camera rules establish both boundaries. |

## Performance Implications

- **CPU**: Camera follow and feedback are bounded and do not require expensive per-object logic.
- **GPU**: URP 2D lighting, particles, and post effects must fit the 16.6 ms budget on the primary platform.
- **Memory**: Avoid duplicate high-resolution variants until profiling demonstrates a need.
- **Load Time**: Import validation is editor/build time; camera setup is negligible at runtime.
- **Network**: None for the MVP.

## Migration Plan

The project is still pre-runtime. Choose and document the reference PPU using a small
mockup scene, configure default sprite import settings, create the CameraRig prefab,
and test three display classes: desktop, gamepad/TV, and mobile fallback. Add the
dedicated pixel package only through a later ADR if the explicit contract cannot meet
the tested readability requirements.

## Validation Criteria

- Mockup scene shows player, zombie, pickup, bullet, and boss telegraph with crisp edges.
- Camera remains orthographic, top-down, bounded, and non-rotating during play.
- Common target resolutions preserve readable silhouettes without unintended blur.
- Screen shake and VFX do not hide hit feedback or boss warning zones.
- Busy MVP encounter remains within 60 FPS / 16.6 ms on the primary target.
- Sprite import validation catches wrong filter mode, PPU, or unsupported texture settings.
- Unity 6.5 verification confirms URP 2D renderer and camera behavior used by the project.

## Related Decisions

- `docs/architecture/architecture.md`
- `docs/architecture/adr-0001-scene-management-and-bootstrap.md`
- `docs/architecture/adr-0005-stable-data-ids-and-catalog.md`
- `design/gdd/game-concept.md`
- `design/gdd/player-controller.md`
- `Packages/manifest.json`
