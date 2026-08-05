# Unity Project Context

<!-- unity-onboarding:generated:start -->

## Project Summary

- Project root: `C:/Users/s2650008/Documents/GitHub/TrapCollector`
- Game: TrapCollector, a 3D top-down action/puzzle project.
- Last analyzed: 2026-08-06
- Last analyzed commit: `2ad7449a849a6b8465e70e9256149c5e03db1422`

## Confirmed Environment

- Unity version: 6000.3.6f1 (`ProjectSettings/ProjectVersion.txt`)
- Render pipeline: Universal Render Pipeline 17.3.0.
- Input system: Both legacy and the Input System are enabled; first-party UI code uses the Input System.
- Target platforms: Desktop/WebGL assets are configured, but the release target is not documented.

## Important Packages And Frameworks

| Area | Finding | Confidence | Evidence |
| --- | --- | --- | --- |
| UI | uGUI and TextMeshPro | Confirmed | `Packages/manifest.json`, `Assets/_Project/Prefabs/UI/` |
| Animation | DOTween is used for runtime UI animation | Confirmed | `Assets/_Project/Scripts/UI/Window/ResultWindow.cs` |
| Navigation | Unity AI Navigation 2.0.9 | Confirmed | `Packages/manifest.json` |
| Tests | Unity Test Framework 1.6.0 is installed | Confirmed | `Packages/manifest.json` |
| Unity MCP | CoplayDev package is installed, but no Unity MCP capability is exposed to this Codex session | Confirmed / unavailable | `Packages/manifest.json`, current tool inventory |

## Directory Structure

| Path | Purpose | Confidence | Evidence |
| --- | --- | --- | --- |
| `Assets/_Project/Scripts/` | First-party runtime and editor C# organized by feature | Confirmed | Directory and representative source inspection |
| `Assets/_Project/Prefabs/UI/` | Shared uGUI roots, windows, buttons, slots, and fader | Confirmed | Prefab inspection |
| `Assets/_Project/Scenes/` | Title, tutorial, gameplay, game-over, and test scenes | Confirmed | Build Settings and scene assets |
| `Assets/_Project/Images/` | First-party UI and presentation sprites | Confirmed | Asset inspection |
| `Assets/_Project/ScriptableObjects/` | Feedback and gameplay configuration assets | Confirmed | Directory inspection |

## Assembly Boundaries

| Assembly | Responsibility | Key references | Notes |
| --- | --- | --- | --- |
| `Assembly-CSharp` | First-party runtime code | Unity packages and imported plugins | No first-party `.asmdef` files were found; runtime code is monolithic. |
| `Assembly-CSharp-Editor` | First-party editor tooling | Runtime assembly, UnityEditor | Editor scripts live under `Assets/_Project/Scripts/Editor/`. |

## Scenes And Startup Flow

- Enabled build scenes: `TitleScene`, `ShindoTestScene`, `GameoverScene`, `FuseScene`, and `TutorialScene`.
- Likely startup scene: `TitleScene` (first enabled Build Settings entry).
- Scene loading flow: UI buttons call `UIButtonSceneTransitioner`, which delegates to the persistent `SceneController` and its serialized `SceneType` definitions, including fade and BGM coordination.

## Architecture

| Pattern | Finding | Confidence | Evidence |
| --- | --- | --- | --- |
| Runtime organization | MonoBehaviour-centric, feature-folder organization | Confirmed | `Assets/_Project/Scripts/` |
| Scene transitions | Central `SceneController` with serialized scene definitions | Confirmed | `SceneController.cs`, `SceneDefinition.cs` |
| UI windows | Shared `UIWindowBase` / `UIWindowManager` plus prefab composition | Confirmed | `Assets/_Project/Scripts/UI/Window/`, UI prefabs |
| Cross-scene services | Selected managers use persistent singleton-style ownership | Likely | `SceneController.cs`, BGM references |

## Coding Conventions

- Namespace style: Most first-party scripts use the global namespace.
- Serialized fields: `[SerializeField] private` with `_camelCase`; classes and methods use PascalCase.
- Async: Coroutines are common for Unity timing; DOTween is used for UI transitions.
- Comments/docs: Japanese comments and XML summaries are used selectively.

## Testing And Validation

- EditMode tests: No first-party test assemblies were found.
- PlayMode tests: No first-party test assemblies were found; `Assets/_Project/Tests/` mainly contains test assets.
- CI/build validation: No repository Unity build/test workflow was identified.

## Available Unity Tooling

| Capability | Status | Evidence |
| --- | --- | --- |
| Repository and serialized-asset inspection | available | Local workspace tools |
| Unity Editor process | available | `Library/EditorInstance.json` |
| Unity MCP package | available | `Packages/manifest.json` |
| Unity MCP connection and Editor/Console/scene/test operations | unavailable | No Unity MCP tools exposed to this Codex session |

## Important Constraints

- Preserve `.meta` files and Unity GUID/fileID references.
- Avoid broad scene serialization changes; scenes are collaboration-sensitive.
- `SceneType.Title` must resolve to `TitleScene`, and the target must be enabled in Build Settings.
- Shared UI behavior should be implemented through existing prefabs and window/button components.

## Unknowns And Confidence

- The release platform and formal build command are unknown.
- Runtime visual behavior requires Play Mode inspection because no Unity MCP connection is exposed.
- There is no dedicated first-party automated test suite for UI scene integration.

## Source Files Inspected

- `README.md`, `CONTRIBUTING.md`, `.github/copilot-instructions.md`
- `ProjectSettings/ProjectVersion.txt`, `ProjectSettings/EditorBuildSettings.asset`, `ProjectSettings/GraphicsSettings.asset`
- `Packages/manifest.json`, `Packages/packages-lock.json`
- `Assets/_Project/Scripts/Common/SceneController.cs`, `SceneDefinition.cs`
- `Assets/_Project/Scripts/UI/Window/`, `Assets/_Project/Scripts/UI/Button/`
- `Assets/_Project/Prefabs/UI/Window/ConfirmDialog.prefab`
- `Assets/_Project/Prefabs/UI/Root/GameoverUI.prefab`
- Relevant title, gameplay, and game-over scene YAML

<!-- unity-onboarding:generated:end -->
