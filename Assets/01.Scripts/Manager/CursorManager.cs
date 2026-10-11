using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[DisallowMultipleComponent]
public sealed class CursorManager : MonoBehaviour
{
#if UNITY_EDITOR
    private const string DefaultCursorPath = "Assets/06.UI/Cursor/GUI_UI_Cursor_01_Default.png";
    private const string PressedCursorPath = "Assets/06.UI/Cursor/GUI_UI_Cursor_01_Interact.png";
#endif

    [Header("Cursor Textures")]
    [SerializeField] private Texture2D defaultCursor;
    [SerializeField] private Texture2D pressedCursor;
    [SerializeField] private Vector2 hotspot;
    [SerializeField] private CursorMode cursorMode = CursorMode.Auto;

    [Header("State")]
    [SerializeField] private bool forceVisible = true;

    private bool isPressed;
    private bool interactionAvailable;
    private readonly HashSet<Component> interactionAvailabilitySources = new HashSet<Component>();
    private bool cursorVisibilitySuppressed;
    private readonly HashSet<Component> cursorVisibilitySuppressionSources = new HashSet<Component>();
    private readonly HashSet<Component> mouseLookSources = new HashSet<Component>();
    private bool wasMouseLookCaptured;
    private bool hasMouseLookCursorPosition;
    private Vector2 mouseLookCursorPosition;
    private Texture2D appliedCursor;

    public bool IsMouseLookActive => HasActiveMouseLookSource() && CanCaptureMouseLook();

    private void Awake()
    {
        ResolveEditorCursorTextures();
    }

    private void OnEnable()
    {
        ResolveEditorCursorTextures();
        ApplyCursorVisibility();
        ApplyCursor(false, true);
    }

    private void Update()
    {
        ApplyCursorVisibility();

        bool pressed = IsPrimaryButtonPressed();
        if (pressed != isPressed)
        {
            ApplyCursor(pressed, false);
        }
    }

    public void SetCursorTextures(Texture2D defaultTexture, Texture2D pressedTexture, Vector2 cursorHotspot)
    {
        defaultCursor = defaultTexture;
        pressedCursor = pressedTexture;
        hotspot = cursorHotspot;
        ApplyCursor(isPressed, true);
    }

    public void RefreshCursorVisibility()
    {
        ApplyCursorVisibility();
    }

    private void LateUpdate()
    {
        // Popups or dialogue may have opened after the camera's Update.
        ApplyCursorVisibility();
    }

    private void OnDisable()
    {
        mouseLookSources.Clear();
        ReleaseMouseLookCursor();
    }

    public void SetMouseLookActive(Component source, bool active)
    {
        if (source == null)
        {
            return;
        }

        if (active)
        {
            mouseLookSources.Add(source);
        }
        else
        {
            mouseLookSources.Remove(source);
        }

        ApplyCursorVisibility();
    }

    private bool HasActiveMouseLookSource()
    {
        foreach (Component source in mouseLookSources)
        {
            if (source != null && (!(source is Behaviour behaviour) || behaviour.isActiveAndEnabled))
            {
                return true;
            }
        }

        return false;
    }

    private bool CanCaptureMouseLook()
    {
        GameManager manager = GameServices.Manager;
        UIManager ui = GameServices.UI;
        DialogueManager dialogue = GameServices.Dialogue;
        return isActiveAndEnabled && Application.isFocused && Time.timeScale > 0f &&
            !cursorVisibilitySuppressed && cursorVisibilitySuppressionSources.Count == 0 &&
            (manager == null || (!manager.IsPaused && manager.CurrentState == GameState.Playing)) &&
            (ui == null || !ui.HasOpenPopup) && (dialogue == null || !dialogue.IsPlaying);
    }

    public void SetInteractionAvailable(bool available)
    {
        if (interactionAvailable == available)
        {
            return;
        }

        interactionAvailable = available;
        ApplyCursor(isPressed, true);
    }

    public void SetInteractionAvailable(Component source, bool available)
    {
        if (source == null)
        {
            SetInteractionAvailable(available);
            return;
        }

        bool changed = available
            ? interactionAvailabilitySources.Add(source)
            : interactionAvailabilitySources.Remove(source);

        if (changed)
        {
            ApplyCursor(isPressed, true);
        }
    }

    public void SetVisibilitySuppressed(bool suppressed)
    {
        if (cursorVisibilitySuppressed == suppressed)
        {
            return;
        }

        cursorVisibilitySuppressed = suppressed;
        ApplyCursorVisibility();
    }

    public void SetVisibilitySuppressed(Component source, bool suppressed)
    {
        if (source == null)
        {
            SetVisibilitySuppressed(suppressed);
            return;
        }

        bool changed = suppressed
            ? cursorVisibilitySuppressionSources.Add(source)
            : cursorVisibilitySuppressionSources.Remove(source);

        if (changed)
        {
            ApplyCursorVisibility();
        }
    }

    private bool IsPrimaryButtonPressed()
    {
#if ENABLE_INPUT_SYSTEM
        if (Mouse.current != null)
        {
            return Mouse.current.leftButton.isPressed;
        }
#endif
        return Input.GetMouseButton(0);
    }

    private void ResolveEditorCursorTextures()
    {
#if UNITY_EDITOR
        if (defaultCursor == null)
        {
            defaultCursor = AssetDatabase.LoadAssetAtPath<Texture2D>(DefaultCursorPath);
        }

        if (pressedCursor == null)
        {
            pressedCursor = AssetDatabase.LoadAssetAtPath<Texture2D>(PressedCursorPath);
        }
#endif
    }

    private void ApplyCursor(bool pressed, bool force)
    {
        isPressed = pressed;
        bool hasInteractionSource = interactionAvailable || interactionAvailabilitySources.Count > 0;
        Texture2D nextCursor = (pressed || hasInteractionSource) && pressedCursor != null ? pressedCursor : defaultCursor;

        if (!force && appliedCursor == nextCursor)
        {
            return;
        }

        Cursor.SetCursor(nextCursor, hotspot, cursorMode);
        appliedCursor = nextCursor;
    }

    private void ApplyCursorVisibility()
    {
        if (IsMouseLookActive)
        {
#if ENABLE_INPUT_SYSTEM
            if (!wasMouseLookCaptured && Mouse.current != null)
            {
                mouseLookCursorPosition = Mouse.current.position.ReadValue();
                hasMouseLookCursorPosition = true;
            }
#endif
            if (Cursor.lockState != CursorLockMode.Locked)
            {
                Cursor.lockState = CursorLockMode.Locked;
            }

            Cursor.visible = false;
            wasMouseLookCaptured = true;
            return;
        }

        ReleaseMouseLookCursor();

        if (cursorVisibilitySuppressed || cursorVisibilitySuppressionSources.Count > 0)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = false;
            return;
        }

        if (forceVisible)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    private void ReleaseMouseLookCursor()
    {
        if (!wasMouseLookCaptured)
        {
            return;
        }

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        wasMouseLookCaptured = false;
#if ENABLE_INPUT_SYSTEM
        if (hasMouseLookCursorPosition && Application.isFocused && Mouse.current != null)
        {
            Mouse.current.WarpCursorPosition(mouseLookCursorPosition);
        }
#endif
        hasMouseLookCursorPosition = false;
    }
}
