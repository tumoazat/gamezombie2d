# Systems Index: Dark Anime Pixel Zombie Survival

## Source Context

- Concept: `design/gdd/game-concept.md`
- Engine: Unity
- Target: Multi-platform, with primary development focused on one platform first
- Review mode: `full`

## System Enumeration

| ID | System | Category | Source | Description |
| --- | --- | --- | --- | --- |
| SYS-001 | Player Controller | Foundation | Explicit | Top-down movement, dodge, facing, interaction, and input routing for the fixed protagonist. |
| SYS-002 | Camera and View Framing | Foundation | Implicit | Keeps combat readable in a pixel top-down space and supports room-by-room exploration. |
| SYS-003 | Health, Damage, and Death | Foundation | Implicit | Shared rules for player damage, enemy damage, healing, invulnerability, death, and fail states. |
| SYS-004 | Combat and Shooting | Core | Explicit | Gun firing, aiming, projectile or hitscan behavior, recoil feel, reloads, and ammo use. |
| SYS-005 | Enemy AI: Zombies | Core | Explicit | Basic zombie movement, detection, pursuit, attacks, stagger, and small enemy-type variation. |
| SYS-006 | Loot and Pickup Flow | Core | Explicit | Drops and room pickups for ammo, healing, materials, and weapon parts. |
| SYS-007 | Item and Recipe Database | Foundation | Implicit | Defines items, materials, weapon parts, ammo, healing items, and crafting recipes as stable data. |
| SYS-008 | Inventory and Equipment | Core | Implicit | Tracks carried items, equipped gun, ammo, parts, healing resources, and upgrade materials. |
| SYS-009 | Gun Upgrade System | Feature | Explicit | Lets players spend collected parts to improve weapons and make meaningful build choices. |
| SYS-010 | Trimmed Crafting System | Feature | Explicit | Allows a small set of survival recipes, with recipe count kept low for MVP scope. |
| SYS-011 | Stage Progression and Objectives | Feature | Explicit | Runs the three-stage structure, objective gates, transitions, and escape win condition. |
| SYS-012 | Level Interaction and Locked Routes | Feature | Implicit | Doors, room triggers, unlocks, route rewards, and small exploration progression. |
| SYS-013 | Giant Boss Encounter | Feature | Explicit | Final-stage boss behavior, attack telegraphs, weak points, health phases, and defeat rules. |
| SYS-014 | Government Cleanup Force | Feature | Explicit | Human threat pressure in the final escape, scoped as simple soldiers or scripted encounters for MVP. |
| SYS-015 | Resource Economy and Balance | Core | Implicit | Controls ammo, materials, healing availability, upgrade costs, and scarcity by stage. |
| SYS-016 | Combat Feedback and Readability | Presentation | Implicit | Muzzle flashes, hit sparks, damage flashes, pickup feedback, health bars, and readable attack warnings. |
| SYS-017 | HUD and Menus | Presentation | Implicit | Health, ammo, weapon, materials, inventory, crafting, upgrade, pause, and stage clear UI. |
| SYS-018 | Save and Checkpoint | Polish | Implicit | Stores stage progress, inventory, upgrades, and checkpoint restart state. |
| SYS-019 | Audio and Music Direction | Presentation | Implicit | Gunshots, zombie cues, boss warnings, UI sounds, and tense stage music. |
| SYS-020 | Pixel Art Asset Pipeline | Foundation | Implicit | Import settings, sprite scale, animation naming, palette rules, and readability constraints. |
| SYS-021 | Input and Platform Adaptation | Foundation | Explicit | Keyboard/mouse plus gamepad bindings, with multi-platform adaptation deferred until the core loop is stable. |
| SYS-022 | Lightweight Story Delivery | Polish | Explicit | Minimal text or scene beats for outbreak, hunted survivor framing, cleanup force, and escape. |

## Progress Tracker

| Order | System | Priority | Status | GDD |
| --- | --- | --- | --- | --- |
| 1 | Player Controller | MVP | Designed | `design/gdd/player-controller.md` |
| 2 | Health, Damage, and Death | MVP | Designed | `design/gdd/health-damage-death.md` |
| 3 | Item and Recipe Database | MVP | Designed | `design/gdd/item-recipe-database.md` |
| 4 | Combat and Shooting | MVP | Designed | `design/gdd/combat-shooting.md` |
| 5 | Enemy AI: Zombies | MVP | Designed | `design/gdd/enemy-ai-zombies.md` |
| 6 | Loot and Pickup Flow | MVP | Designed | `design/gdd/loot-pickup-flow.md` |
| 7 | Inventory and Equipment | MVP | Designed | `design/gdd/inventory-equipment.md` |
| 8 | Resource Economy and Balance | MVP | Designed | `design/gdd/resource-economy-balance.md` |
| 9 | Gun Upgrade System | MVP | Designed | `design/gdd/gun-upgrade-system.md` |
| 10 | Trimmed Crafting System | MVP | Designed | `design/gdd/trimmed-crafting-system.md` |
| 11 | Stage Progression and Objectives | MVP | Designed | `design/gdd/stage-progression-objectives.md` |
| 12 | Level Interaction and Locked Routes | MVP | Designed | `design/gdd/level-interaction-locked-routes.md` |
| 13 | Combat Feedback and Readability | MVP | Designed | `design/gdd/combat-feedback-readability.md` |
| 14 | HUD and Menus | MVP | Designed | `design/gdd/hud-menus.md` |
| 15 | Giant Boss Encounter | MVP | Designed | `design/gdd/giant-boss-encounter.md` |
| 16 | Government Cleanup Force | MVP | Designed | `design/gdd/government-cleanup-force.md` |
| 17 | Save and Checkpoint | Vertical Slice | Designed | `design/gdd/save-checkpoint.md` |
| 18 | Audio and Music Direction | Vertical Slice | Designed | `design/gdd/audio-music-direction.md` |
| 19 | Lightweight Story Delivery | Vertical Slice | Designed | `design/gdd/lightweight-story-delivery.md` |
| 20 | Camera and View Framing | MVP | Designed | `design/gdd/camera-view-framing.md` |
| 21 | Pixel Art Asset Pipeline | MVP | Designed | `design/gdd/pixel-art-asset-pipeline.md` |
| 22 | Input and Platform Adaptation | MVP | Designed | `design/gdd/input-platform-adaptation.md` |

**Tất cả 22 hệ thống trong GDD đã được thiết kế đầy đủ 100%!**
