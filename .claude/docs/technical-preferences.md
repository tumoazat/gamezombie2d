# Technical Preferences

## Engine & Language
- **Engine**: Unity 6.5
- **Language**: C#

## Naming Conventions
- **Classes**: PascalCase (e.g., `PlayerController`)
- **Public fields/properties**: PascalCase (e.g., `MoveSpeed`)
- **Private fields**: _camelCase (e.g., `_moveSpeed`)
- **Methods**: PascalCase (e.g., `TakeDamage()`)
- **Files**: PascalCase matching class (e.g., `PlayerController.cs`)
- **Constants**: PascalCase or UPPER_SNAKE_CASE

## Input & Platform
- **Target Platforms**: Multiple platforms
- **Input Methods**: Keyboard/Mouse, Gamepad
- **Primary Input**: Both equally
- **Gamepad Support**: Full
- **Touch Support**: Partial
- **Platform Notes**: UI and gameplay prompts should support both keyboard/mouse and gamepad from the start. Avoid hover-only interactions for critical flows.

## Performance Budgets
- **Frame Rate Target**: 60 FPS
- **Frame Budget**: 16.6 ms
- **Rendering Notes**: Keep scene complexity modest and profile on the primary target platform before broad multi-platform rollout.

## Testing
- **Framework**: NUnit
- **Notes**: Use Edit Mode tests for gameplay logic and Play Mode tests for scene-level integration when needed.

## Forbidden Patterns
- **Status**: [TO BE CONFIGURED]

## Allowed Libraries
- **Status**: [TO BE CONFIGURED]

## Engine Specialists
- **Primary**: unity-specialist
- **Language/Code Specialist**: unity-specialist (C# review - primary covers it)
- **Shader Specialist**: unity-shader-specialist (Shader Graph, HLSL, URP/HDRP materials)
- **UI Specialist**: unity-ui-specialist (UI Toolkit UXML/USS, UGUI Canvas, runtime UI)
- **Additional Specialists**: unity-dots-specialist (ECS, Jobs system, Burst compiler), unity-addressables-specialist (asset loading, memory management, content catalogs)
- **Routing Notes**: Invoke primary for architecture and general C# code review. Invoke DOTS specialist for ECS/Jobs/Burst work. Invoke shader specialist for rendering and VFX. Invoke UI specialist for interface implementation. Invoke Addressables specialist for asset management systems.

## File Extension Routing

| File Extension / Type | Specialist to Spawn |
| --- | --- |
| Game code (.cs files) | unity-specialist |
| Shader / material files (.shader, .shadergraph, .mat) | unity-shader-specialist |
| UI / screen files (.uxml, .uss, Canvas prefabs) | unity-ui-specialist |
| Scene / prefab / level files (.unity, .prefab) | unity-specialist |
| Native extension / plugin files (.dll, native plugins) | unity-specialist |
| General architecture review | unity-specialist |
