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
    private Texture2D appliedCursor;

    private void Awake()
    {
        ResolveEditorCursorTextures();
    }

    private void OnEnable()
    {
        ResolveEditorCursorTextures();
        ApplyCursor(false, true);
    }

    private void Update()
    {
        if (forceVisible)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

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
        Texture2D nextCursor = pressed && pressedCursor != null ? pressedCursor : defaultCursor;

        if (!force && appliedCursor == nextCursor)
        {
            return;
        }

        Cursor.SetCursor(nextCursor, hotspot, cursorMode);
        appliedCursor = nextCursor;
    }
}
