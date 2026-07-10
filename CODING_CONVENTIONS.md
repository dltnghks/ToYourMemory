# Coding Conventions

This project follows a small Unity-focused C# convention. Prefer consistency with nearby code over broad refactors.

## File and Type Layout

- One primary type per `.cs` file.
- File name matches the primary type name.
- Runtime scripts live under `Assets/01.Scripts`.
- UI scripts live under `Assets/01.Scripts/UI`.
- Manager and boot-flow scripts live under `Assets/01.Scripts/Manager`.
- Do not add namespaces unless the project is migrated consistently.

## Naming

- Classes, structs, enums, properties, methods, and events use `PascalCase`.
- Private serialized fields use `camelCase`.
- Private non-serialized fields use `camelCase`.
- Constants use `PascalCase` unless matching an external API name.
- Boolean names should read clearly: `isLoading`, `hasOpenPopup`, `pauseWhileOpen`.

```csharp
[SerializeField] private SceneFlowManager sceneFlowManager;

public SceneFlowManager SceneFlow => sceneFlowManager;
```

## Unity Components

- Use `[DisallowMultipleComponent]` for singleton-like manager components.
- Use `[RequireComponent]` when a component depends on another component.
- Keep Unity lifecycle methods private unless inheritance requires otherwise.
- Resolve optional scene services in `Awake`.
- Avoid heavy work in `Update`; prefer events, explicit calls, or coroutines.

## Managers

- Managers expose a read-only `Instance` only when global access is genuinely needed.
- `GameManager` is the composition root for core services.
- Service references should be serialized for scene wiring and resolved automatically as a fallback.
- Managers should not directly own scene-specific UI state unless it must persist across scenes.

## UI

- Screen-level views inherit from `UIScreenBase`.
- Popup views inherit from `UIPopupBase`.
- Common UI visibility and close behavior belongs in `UIBase`.
- Open and close UI through `GameManager.Instance.UI` or `UIManager.Instance`.
- Use prefab references for strongly connected UI. Use `Resources/UI/...` only for generic or late-loaded UI.

```csharp
GameManager.Instance.UI.OpenPopup(settingPopupPrefab);
GameManager.Instance.UI.CloseTopPopup();
```

## Formatting

- Use 4 spaces for C# indentation.
- Use braces for conditionals and loops.
- Prefer explicit types over `var`.
- Keep methods short enough that their responsibility is obvious.
- Add comments only when they explain intent that is not obvious from the code.

## Safety

- Do not rewrite unrelated files for style-only cleanup.
- Do not change Unity-generated `.meta`, `.prefab`, `.unity`, or `.asset` files manually unless the change is intentional and reviewed.
- When touching serialized fields, consider inspector references and prefab overrides.
