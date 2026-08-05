# Unity Project Context

<!-- unity-onboarding:generated:start -->

## Project Summary

- Project root: `C:/Users/s2650008/Documents/GitHub/TrapCollector`
- Game: top-down 3D action/puzzle game built around placing and combining traps.
- Last analyzed: 2026-08-06
- Last analyzed commit: `22472777121bed54124515072492a420f62709dc`

## Confirmed Environment

- Unity version: 6000.3.6f1 (`bbb010bdb8a3`).
- Render pipeline: Universal Render Pipeline 17.3.0.
- Input system: both legacy and Input System are enabled; `InputSystem_Actions.inputactions` is the configured actions asset.
- Target platforms: not documented; current settings include PC and Mobile URP assets.

## Important Packages And Frameworks

| Area | Finding | Confidence | Evidence |
| --- | --- | --- | --- |
| Navigation | AI Navigation 2.0.9 and first-party `NavMesh` patrol/flee code | Confirmed | `Packages/manifest.json`, `RuntimeNavigation.cs`, `EnemyPatrol.cs` |
| Animation | Animator controllers and imported FBX clips | Confirmed | `Assets/_Project/Models`, `Assets/_Project/Scripts/Enemy/StateMachine` |
| Tweening | DOTween is supplied through the OpenUPM registry | Likely | `Packages/manifest.json`, `DOTweenTestController.cs` |
| Unity MCP | CoplayDev Unity MCP package is installed, but no Unity MCP tools are exposed in this Codex task | Confirmed | `Packages/manifest.json`, available tool inventory |
| Tests | Unity Test Framework 1.6.0 is installed; no first-party C# test assembly was found | Confirmed | `Packages/manifest.json`, `Assets/_Project/Tests` |

## Directory Structure

| Path | Purpose | Confidence | Evidence |
| --- | --- | --- | --- |
| `Assets/_Project/Scripts` | First-party runtime and Editor code, grouped by gameplay area | Confirmed | Repository tree |
| `Assets/_Project/Prefabs` | Enemy, trap, UI, and effect prefabs | Confirmed | Repository tree |
| `Assets/_Project/ScriptableObjects` | Elements, reactions, feedback cues, and other authored data | Confirmed | Repository tree |
| `Assets/_Project/Models` | Imported FBX models and animation controllers | Confirmed | Repository tree |
| `Assets/_Project/Scenes` | Production and test scenes | Confirmed | Repository tree |
| `Assets/Resources` | Shared runtime-loaded settings such as combo damage | Confirmed | `EnemyController.cs`, `Assets/Resources` |

## Assembly Boundaries

| Assembly | Responsibility | Key references | Notes |
| --- | --- | --- | --- |
| `Assembly-CSharp` | All first-party runtime gameplay and presentation code | UnityEngine, URP, Input System, AI Navigation | No first-party runtime `.asmdef` was found |
| `Assembly-CSharp-Editor` | First-party setup/editor utilities under Editor folders | UnityEditor plus runtime assembly | No first-party editor `.asmdef` was found |

## Scenes And Startup Flow

- Enabled build scenes: `TitleTestScene`, `ShindoTestScene`, `GameoverScene`, `FuseScene`, `TutorialScene`.
- Likely startup scene: `TitleTestScene` (first enabled build scene).
- Scene loading flow: `SceneController` resolves a `SceneDefinition` and loads by scene name asynchronously.

## Architecture

| Pattern | Finding | Confidence | Evidence |
| --- | --- | --- | --- |
| Enemy behavior | `EnemyController` owns shared health/state and delegates variation through `IEnemyBehaviour`; state objects are plain C# classes | Confirmed | `EnemyController.cs`, `StateMachine/*` |
| Traps | Prefab-root `TrapInstance` owns inventory metadata and elemental damage routing; concrete trap components own activation behavior | Confirmed | `TrapInstance.cs`, `CrossbowTrap.cs`, `ArrowTrap.cs` |
| Configuration | Inspector fields and ScriptableObjects are preferred; common combo damage is loaded once from `Resources` | Confirmed | Representative runtime scripts |
| Messaging | Local events plus a small number of static cross-system events are used | Confirmed | `ComboTracker.cs`, `GameplayResultTracker.cs` |
| Networking | No first-party multiplayer authority or replication code was found | Likely | Representative code and package usage search |

## Coding Conventions

- Namespace style: most first-party scripts use the global namespace.
- Serialized fields: `[SerializeField] private` with `_camelCase`; public access is exposed through properties/methods.
- Async: coroutines and Unity async scene loading are used; no project-wide task framework was confirmed.
- Comments/docs: gameplay scripts use detailed intent comments; public contracts often use XML documentation.

## Testing And Validation

- EditMode tests: framework installed, no first-party C# EditMode assembly found.
- PlayMode tests: no first-party C# PlayMode assembly found.
- CI/build validation: no Unity test/build workflow was confirmed in the inspected files.
- Strongest local validation: live Unity Editor compilation and Editor log inspection; generated solution compilation is a fallback.

## Available Unity Tooling

| Capability | Status | Evidence |
| --- | --- | --- |
| Unity Editor compilation and asset import | available | Active Editor log for this project |
| Unity MCP package | available | `com.coplaydev.unity-mcp` in manifest |
| Unity MCP tools in this task | unavailable | No Unity tool exposed to Codex |
| Console read through Editor log | available | `%LOCALAPPDATA%/Unity/Editor/Editor.log` |
| Direct scene/prefab inspection through MCP | unavailable | No Unity tool exposed to Codex |
| Test execution through MCP | unavailable | No Unity tool exposed to Codex |

## Important Constraints

- Preserve `.meta` files and GUID references.
- Prefer prefab/script changes over direct scene edits; repository guidance warns against concurrent scene editing.
- Imported assets must have usable licensing recorded in `CREDITS.md` when externally sourced.
- Avoid committing generated folders such as `Library`, `Temp`, `Logs`, `obj`, and `Builds`.

## Unknowns And Confidence

- Supported release platform and production build command are not documented.
- The current Codex task cannot invoke the installed Unity MCP bridge directly.
- The enabled build list contains test-named scenes, so production startup naming remains uncertain.

## Source Files Inspected

- `README.md`, `CONTRIBUTING.md`
- `ProjectSettings/ProjectVersion.txt`, `ProjectSettings/ProjectSettings.asset`, `ProjectSettings/GraphicsSettings.asset`, `ProjectSettings/EditorBuildSettings.asset`
- `Packages/manifest.json`, `Packages/packages-lock.json`
- `Assets/_Project/Scripts/Enemy`, `Assets/_Project/Scripts/Trap`, `Assets/_Project/Scripts/Element`
- Representative enemy and trap prefabs, models, materials, animator controllers, and ScriptableObjects

<!-- unity-onboarding:generated:end -->
