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
    [Tooltip("Output texture size in pixels, including transparent margins.")]
    [SerializeField] private Vector2Int cursorSize = new Vector2Int(67, 67);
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
    private Vector2 appliedHotspot;
    private CursorMode appliedCursorMode;
    private bool hasAppliedCursor;
    private Texture2D resizedDefaultCursor;
    private Texture2D resizedPressedCursor;
    private Texture2D cachedDefaultSource;
    private Texture2D cachedPressedSource;
    private Vector2Int cachedCursorSize;
    private bool cursorTexturesDirty = true;

    public bool IsMouseLookActive => HasActiveMouseLookSource() && CanCaptureMouseLook();
    public Vector2Int CursorSize
    {
        get => new Vector2Int(Mathf.Max(1, cursorSize.x), Mathf.Max(1, cursorSize.y));
        set
        {
            Vector2Int size = new Vector2Int(Mathf.Max(1, value.x), Mathf.Max(1, value.y));
            if (cursorSize == size)
            {
                return;
            }

            cursorSize = size;
            if (isActiveAndEnabled)
            {
                ApplyCursor(isPressed, true);
            }
        }
    }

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

        ApplyCursor(IsPrimaryButtonPressed(), false);
    }

    public void SetCursorTextures(Texture2D defaultTexture, Texture2D pressedTexture, Vector2 cursorHotspot)
    {
        cursorTexturesDirty |= defaultCursor != defaultTexture || pressedCursor != pressedTexture;
        defaultCursor = defaultTexture;
        pressedCursor = pressedTexture;
        hotspot = cursorHotspot;
        if (isActiveAndEnabled)
        {
            ApplyCursor(isPressed, true);
        }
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
        ReleaseCursorTextures();
    }

    private void OnDestroy()
    {
        ReleaseCursorTextures();
    }

    private void OnValidate()
    {
        cursorSize = CursorSize;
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
        if (!isActiveAndEnabled)
        {
            return;
        }

        EnsureCursorTextures();
        bool hasInteractionSource = interactionAvailable || interactionAvailabilitySources.Count > 0;
        bool usePressed = (pressed || hasInteractionSource) && pressedCursor != null;
        Texture2D source = usePressed ? pressedCursor : defaultCursor;
        Texture2D nextCursor = usePressed ? resizedPressedCursor : resizedDefaultCursor;
        Vector2 nextHotspot = source != null && nextCursor != null
            ? new Vector2(
                Mathf.Clamp(hotspot.x * nextCursor.width / source.width, 0f, nextCursor.width - 1f),
                Mathf.Clamp(hotspot.y * nextCursor.height / source.height, 0f, nextCursor.height - 1f))
            : Vector2.zero;

        if (!force && hasAppliedCursor && appliedCursor == nextCursor && appliedHotspot == nextHotspot &&
            appliedCursorMode == cursorMode)
        {
            return;
        }

        Cursor.SetCursor(nextCursor, nextHotspot, cursorMode);
        appliedCursor = nextCursor;
        appliedHotspot = nextHotspot;
        appliedCursorMode = cursorMode;
        hasAppliedCursor = true;
    }

    private void EnsureCursorTextures()
    {
        Vector2Int size = CursorSize;
        if (!cursorTexturesDirty && cachedCursorSize == size && cachedDefaultSource == defaultCursor &&
            cachedPressedSource == pressedCursor)
        {
            return;
        }

        ReleaseCursorTextures();
        try
        {
            resizedDefaultCursor = ResizeCursor(defaultCursor, size);
            resizedPressedCursor = pressedCursor == defaultCursor ? resizedDefaultCursor : ResizeCursor(pressedCursor, size);
            cachedDefaultSource = defaultCursor;
            cachedPressedSource = pressedCursor;
            cachedCursorSize = size;
            cursorTexturesDirty = false;
        }
        catch
        {
            ReleaseCursorTextures();
            throw;
        }
    }

    private static Texture2D ResizeCursor(Texture2D source, Vector2Int size)
    {
        if (source == null)
        {
            return null;
        }

        RenderTexture previous = RenderTexture.active;
        bool previousSrgbWrite = GL.sRGBWrite;
        RenderTexture temporary = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32);
        Texture2D readback = null;
        Texture2D texture = null;
        try
        {
            GL.sRGBWrite = temporary.sRGB;
            Graphics.Blit(source, temporary);
            RenderTexture.active = temporary;
            readback = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false);
            readback.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0, false);
            texture = new Texture2D(size.x, size.y, TextureFormat.RGBA32, false)
            {
                name = source.name + " (Runtime Cursor)",
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            texture.SetPixels32(ResampleCursor(readback.GetPixels32(), source.width, source.height, size));
            // SetCursor requires a readable RGBA32 texture without mipmaps.
            texture.Apply(false, false);
            return texture;
        }
        catch
        {
            DestroyCursorTexture(texture);
            throw;
        }
        finally
        {
            RenderTexture.active = previous;
            GL.sRGBWrite = previousSrgbWrite;
            RenderTexture.ReleaseTemporary(temporary);
            DestroyCursorTexture(readback);
        }
    }

    private static Color32[] ResampleCursor(Color32[] source, int width, int height, Vector2Int size)
    {
        Color32[] result = new Color32[size.x * size.y];
        float scaleX = (float)width / size.x;
        float scaleY = (float)height / size.y;
        float footprintX = Mathf.Max(1f, scaleX);
        float footprintY = Mathf.Max(1f, scaleY);
        for (int y = 0; y < size.y; y++)
        {
            float bottom = (y + 0.5f) * scaleY - footprintY * 0.5f;
            float top = bottom + footprintY;
            int firstY = Mathf.Max(0, Mathf.FloorToInt(bottom));
            int lastY = Mathf.Min(height, Mathf.CeilToInt(top));
            for (int x = 0; x < size.x; x++)
            {
                float left = (x + 0.5f) * scaleX - footprintX * 0.5f;
                float right = left + footprintX;
                int firstX = Mathf.Max(0, Mathf.FloorToInt(left));
                int lastX = Mathf.Min(width, Mathf.CeilToInt(right));
                Vector3 color = Vector3.zero;
                float alpha = 0f;
                float area = 0f;
                // Average the whole source footprint so narrow edges cannot fall between bilinear samples.
                for (int sourceY = firstY; sourceY < lastY; sourceY++)
                {
                    float weightY = Mathf.Min(top, sourceY + 1f) - Mathf.Max(bottom, sourceY);
                    for (int sourceX = firstX; sourceX < lastX; sourceX++)
                    {
                        float weight = weightY * (Mathf.Min(right, sourceX + 1f) - Mathf.Max(left, sourceX));
                        Color sample = source[sourceY * width + sourceX];
                        float opacity = sample.a * weight;
                        color += new Vector3(sample.r, sample.g, sample.b) * opacity;
                        alpha += opacity;
                        area += weight;
                    }
                }

                if (alpha > 0f && area > 0f)
                {
                    // Keep RGB independent of transparent black to avoid a dark fringe on soft edges.
                    result[y * size.x + x] = new Color(color.x / alpha, color.y / alpha, color.z / alpha, alpha / area);
                }
            }
        }
        return result;
    }

    private void ReleaseCursorTextures()
    {
        if (hasAppliedCursor)
        {
            Cursor.SetCursor(null, Vector2.zero, appliedCursorMode);
        }

        hasAppliedCursor = false;
        appliedCursor = null;
        if (resizedPressedCursor != resizedDefaultCursor)
        {
            DestroyCursorTexture(resizedPressedCursor);
        }
        DestroyCursorTexture(resizedDefaultCursor);
        resizedDefaultCursor = null;
        resizedPressedCursor = null;
        cachedDefaultSource = null;
        cachedPressedSource = null;
        cursorTexturesDirty = true;
    }

    private static void DestroyCursorTexture(Texture2D texture)
    {
        if (texture == null)
        {
            return;
        }

        if (Application.isPlaying)
        {
            Destroy(texture);
        }
        else
        {
            DestroyImmediate(texture);
        }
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
