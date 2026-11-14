using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

public sealed class CursorManagerSizeTests
{
    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
    private static readonly FieldInfo CursorService = typeof(GameServices).GetField("cursor", BindingFlags.Static | BindingFlags.NonPublic);
    private GameObject root;
    private CursorManager manager;
    private CursorManager previousManager;
    private object previousService;
    private CursorLockMode previousLockState;
    private bool previousVisibility;
    private bool capturedState;
    private Texture2D defaultSource;
    private Texture2D pressedSource;

    [SetUp]
    public void SetUp()
    {
        capturedState = false;
        Assume.That(SystemInfo.graphicsDeviceType, Is.Not.EqualTo(GraphicsDeviceType.Null), "The cursor resize requires a graphics device.");
        previousLockState = Cursor.lockState;
        previousVisibility = Cursor.visible;
        previousService = CursorService.GetValue(null);
        previousManager = previousService as CursorManager;
        if (previousManager == null)
        {
            previousManager = Object.FindAnyObjectByType<CursorManager>();
        }
        capturedState = true;

        defaultSource = CreateTexture(128, 64, new Color(1f, 0f, 0f, 0.5f));
        pressedSource = CreateTexture(64, 32, new Color(0f, 1f, 0f, 0.75f));
        root = new GameObject("CursorManagerSizeTests");
        root.SetActive(false);
        manager = root.AddComponent<CursorManager>();
        manager.SetCursorTextures(defaultSource, pressedSource, new Vector2(16f, 8f));
        root.SetActive(true);
        Invoke(manager, "Awake");
        Invoke(manager, "OnEnable");
    }

    [TearDown]
    public void TearDown()
    {
        try
        {
            if (manager != null)
            {
                Invoke(manager, "OnDisable");
            }
            if (root != null) { Object.DestroyImmediate(root); }
            if (defaultSource != null) { Object.DestroyImmediate(defaultSource); }
            if (pressedSource != null) { Object.DestroyImmediate(pressedSource); }
        }
        finally
        {
            if (capturedState)
            {
                CursorService.SetValue(null, previousService);
                if (previousManager != null && previousManager.isActiveAndEnabled)
                {
                    bool pressed = GetField<bool>(previousManager, "isPressed");
                    Invoke(previousManager, "ApplyCursor", pressed, true);
                }
                else
                {
                    Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
                }
                Cursor.lockState = previousLockState;
                Cursor.visible = previousVisibility;
            }
        }
    }

    [Test]
    public void CorePrefab_DefaultCursorSizeIs67By67()
    {
        GameObject core = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/04.Prefabs/Core.prefab");
        Assert.That(core, Is.Not.Null);
        CursorManager component = core.GetComponentInChildren<CursorManager>(true);
        Assert.That(component, Is.Not.Null);
        SerializedProperty size = new SerializedObject(component).FindProperty("cursorSize");
        Assert.That(size, Is.Not.Null);
        Assert.That(size.vector2IntValue, Is.EqualTo(new Vector2Int(67, 67)));
    }

    [Test]
    public void BothCursorStates_AreScaledAndPreserveSourceTransparency()
    {
        Assert.That(manager.CursorSize, Is.EqualTo(new Vector2Int(67, 67)));
        Texture2D normal = GetField<Texture2D>(manager, "resizedDefaultCursor");
        Texture2D pressed = GetField<Texture2D>(manager, "resizedPressedCursor");
        AssertScaledCursor(normal, 0.5f);
        AssertScaledCursor(pressed, 0.75f);
        Assert.That(defaultSource.width, Is.EqualTo(128));
        Assert.That(defaultSource.height, Is.EqualTo(64));
        Assert.That(pressedSource.width, Is.EqualTo(64));
        Assert.That(pressedSource.height, Is.EqualTo(32));
        Assert.That(defaultSource.isReadable && pressedSource.isReadable, Is.True);
    }

    [Test]
    public void InteractionAndButtonPress_ReuseTheTwoCachedCursors()
    {
        Texture2D normal = GetField<Texture2D>(manager, "resizedDefaultCursor");
        Texture2D pressed = GetField<Texture2D>(manager, "resizedPressedCursor");
        Assert.That(GetField<Texture2D>(manager, "appliedCursor"), Is.SameAs(normal));
        manager.SetInteractionAvailable(true);
        Assert.That(GetField<Texture2D>(manager, "appliedCursor"), Is.SameAs(pressed));
        manager.SetInteractionAvailable(false);
        Assert.That(GetField<Texture2D>(manager, "appliedCursor"), Is.SameAs(normal));
        Invoke(manager, "ApplyCursor", true, false);
        Assert.That(GetField<Texture2D>(manager, "appliedCursor"), Is.SameAs(pressed));
        Invoke(manager, "ApplyCursor", false, false);
        Assert.That(GetField<Texture2D>(manager, "appliedCursor"), Is.SameAs(normal));
        Assert.That(GetField<Texture2D>(manager, "resizedDefaultCursor"), Is.SameAs(normal));
        Assert.That(GetField<Texture2D>(manager, "resizedPressedCursor"), Is.SameAs(pressed));
    }

    [Test]
    public void Hotspot_IsScaledAgainstTheCurrentlyDisplayedSource()
    {
        Vector2 normal = GetField<Vector2>(manager, "appliedHotspot");
        Assert.That(normal.x, Is.EqualTo(8.375f).Within(0.001f));
        Assert.That(normal.y, Is.EqualTo(8.375f).Within(0.001f));
        manager.SetInteractionAvailable(true);
        Vector2 pressed = GetField<Vector2>(manager, "appliedHotspot");
        Assert.That(pressed.x, Is.EqualTo(16.75f).Within(0.001f));
        Assert.That(pressed.y, Is.EqualTo(16.75f).Within(0.001f));
    }

    [Test]
    public void UpdatingOnlyHotspot_ReusesBothCopiesAndAppliesNewCoordinates()
    {
        Texture2D normal = GetField<Texture2D>(manager, "resizedDefaultCursor");
        Texture2D pressed = GetField<Texture2D>(manager, "resizedPressedCursor");
        manager.SetCursorTextures(defaultSource, pressedSource, new Vector2(8f, 4f));
        Assert.That(GetField<Texture2D>(manager, "resizedDefaultCursor"), Is.SameAs(normal));
        Assert.That(GetField<Texture2D>(manager, "resizedPressedCursor"), Is.SameAs(pressed));
        Vector2 hotspot = GetField<Vector2>(manager, "appliedHotspot");
        Assert.That(hotspot.x, Is.EqualTo(4.1875f).Within(0.001f));
        Assert.That(hotspot.y, Is.EqualTo(4.1875f).Within(0.001f));
    }

    [Test]
    public void Resizing_ReplacesBothCopiesAndLeavesSourcesIntact()
    {
        Texture2D oldNormal = GetField<Texture2D>(manager, "resizedDefaultCursor");
        Texture2D oldPressed = GetField<Texture2D>(manager, "resizedPressedCursor");
        manager.CursorSize = new Vector2Int(81, 43);
        Texture2D normal = GetField<Texture2D>(manager, "resizedDefaultCursor");
        Texture2D pressed = GetField<Texture2D>(manager, "resizedPressedCursor");
        Assert.That(normal.width, Is.EqualTo(81));
        Assert.That(normal.height, Is.EqualTo(43));
        Assert.That(pressed.width, Is.EqualTo(81));
        Assert.That(pressed.height, Is.EqualTo(43));
        Assert.That(normal, Is.Not.SameAs(oldNormal));
        Assert.That(pressed, Is.Not.SameAs(oldPressed));
        Assert.That(oldNormal == null && oldPressed == null, Is.True, "Superseded runtime copies must be destroyed.");
        Assert.That(defaultSource.width, Is.EqualTo(128));
        Assert.That(pressedSource.width, Is.EqualTo(64));
        Assert.That(defaultSource.GetPixel(2, 2).a, Is.EqualTo(0.5f).Within(0.01f));
    }

    [Test]
    public void InspectorSizeChange_UpdatesBothDisplayedCursorTextures()
    {
        Texture2D oldNormal = GetField<Texture2D>(manager, "resizedDefaultCursor");
        SerializedObject serialized = new SerializedObject(manager);
        serialized.FindProperty("cursorSize").vector2IntValue = new Vector2Int(75, 63);
        serialized.ApplyModifiedPropertiesWithoutUndo();
        Invoke(manager, "OnValidate");
        Invoke(manager, "ApplyCursor", false, false);
        Texture2D normal = GetField<Texture2D>(manager, "appliedCursor");
        Assert.That(normal, Is.Not.SameAs(oldNormal));
        Assert.That(normal.width, Is.EqualTo(75));
        Assert.That(normal.height, Is.EqualTo(63));
        manager.SetInteractionAvailable(true);
        Texture2D pressed = GetField<Texture2D>(manager, "appliedCursor");
        Assert.That(pressed.width, Is.EqualTo(75));
        Assert.That(pressed.height, Is.EqualTo(63));
    }

    [Test]
    public void InvalidDimensionsAndHotspot_AreClampedToValidPixels()
    {
        manager.CursorSize = new Vector2Int(0, -1);
        Assert.That(manager.CursorSize, Is.EqualTo(Vector2Int.one));
        Texture2D current = GetField<Texture2D>(manager, "appliedCursor");
        Assert.That(current.width, Is.EqualTo(1));
        Assert.That(current.height, Is.EqualTo(1));
        Assert.That(GetField<Vector2>(manager, "appliedHotspot"), Is.EqualTo(Vector2.zero));
    }

    [Test]
    public void MissingPressedCursor_UsesDefaultAndMissingBothUsesSystemCursor()
    {
        manager.SetCursorTextures(defaultSource, null, Vector2.zero);
        Texture2D normal = GetField<Texture2D>(manager, "resizedDefaultCursor");
        manager.SetInteractionAvailable(true);
        Assert.That(GetField<Texture2D>(manager, "appliedCursor"), Is.SameAs(normal));
        manager.SetCursorTextures(null, null, new Vector2(50f, 50f));
        Assert.That(GetField<Texture2D>(manager, "appliedCursor"), Is.Null);
        Assert.That(GetField<Vector2>(manager, "appliedHotspot"), Is.EqualTo(Vector2.zero));
    }

    [Test]
    public void DisabledManager_DoesNotRecreateCursorsUntilReenabled()
    {
        Texture2D oldNormal = GetField<Texture2D>(manager, "resizedDefaultCursor");
        Texture2D oldPressed = GetField<Texture2D>(manager, "resizedPressedCursor");
        manager.enabled = false;
        // Edit Mode may not dispatch runtime MonoBehaviour lifecycle callbacks.
        Invoke(manager, "OnDisable");
        Assert.That(oldNormal == null && oldPressed == null, Is.True);
        Assert.That(GetField<Texture2D>(manager, "appliedCursor"), Is.Null);
        Assert.That(defaultSource != null && pressedSource != null, Is.True);

        manager.SetInteractionAvailable(true);
        manager.SetInteractionAvailable(false);
        manager.SetInteractionAvailable(root.transform, true);
        manager.CursorSize = new Vector2Int(73, 61);
        manager.SetCursorTextures(defaultSource, pressedSource, new Vector2(8f, 4f));
        Invoke(manager, "ApplyCursor", true, true);
        Assert.That(GetField<Texture2D>(manager, "resizedDefaultCursor"), Is.Null);
        Assert.That(GetField<Texture2D>(manager, "resizedPressedCursor"), Is.Null);
        Assert.That(GetField<Texture2D>(manager, "appliedCursor"), Is.Null);

        manager.enabled = true;
        Invoke(manager, "OnEnable");
        Texture2D normal = GetField<Texture2D>(manager, "resizedDefaultCursor");
        Texture2D pressed = GetField<Texture2D>(manager, "resizedPressedCursor");
        Assert.That(normal, Is.Not.Null);
        Assert.That(pressed, Is.Not.Null);
        Assert.That(normal.width, Is.EqualTo(73));
        Assert.That(normal.height, Is.EqualTo(61));
        Assert.That(GetField<Texture2D>(manager, "appliedCursor"), Is.SameAs(pressed));
        manager.SetInteractionAvailable(root.transform, false);
        Assert.That(GetField<Texture2D>(manager, "appliedCursor"), Is.SameAs(normal));
    }

    [Test]
    public void LinearColorResize_PreservesSourceColorsAndRestoresSrgbWriteState()
    {
        Assume.That(QualitySettings.activeColorSpace, Is.EqualTo(ColorSpace.Linear));
        Color sourceColor = new Color(0.25f, 0.5f, 0.75f, 0.625f);
        Texture2D sourceA = CreateTexture(32, 32, sourceColor);
        Texture2D sourceB = CreateTexture(32, 32, sourceColor);
        bool originalSrgbWrite = GL.sRGBWrite;
        try
        {
            GL.sRGBWrite = false;
            manager.SetCursorTextures(sourceA, null, Vector2.zero);
            Color whenDisabled = GetField<Texture2D>(manager, "resizedDefaultCursor").GetPixel(33, 33);
            Assert.That(GL.sRGBWrite, Is.False, "The caller's sRGB state must be restored.");

            GL.sRGBWrite = true;
            manager.SetCursorTextures(sourceB, null, Vector2.zero);
            Color whenEnabled = GetField<Texture2D>(manager, "resizedDefaultCursor").GetPixel(33, 33);
            Assert.That(GL.sRGBWrite, Is.True, "The caller's sRGB state must be restored.");

            Color original = sourceA.GetPixel(16, 16);
            AssertColorMatches(whenDisabled, original);
            AssertColorMatches(whenEnabled, original);
            AssertColorMatches(whenEnabled, whenDisabled);
        }
        finally
        {
            GL.sRGBWrite = originalSrgbWrite;
            manager.SetCursorTextures(defaultSource, pressedSource, new Vector2(16f, 8f));
            Object.DestroyImmediate(sourceA);
            Object.DestroyImmediate(sourceB);
        }
    }

    [Test]
    public void DownscaleThinStroke_PreservesCoverageAndUnpremultipliedWhite()
    {
        Texture2D source = new Texture2D(8, 8, TextureFormat.RGBA32, false);
        Texture2D result = null;
        try
        {
            Color32[] pixels = new Color32[8 * 8];
            for (int y = 0; y < 8; y++)
            {
                pixels[y * 8] = new Color32(255, 255, 255, 255);
            }
            source.SetPixels32(pixels);
            source.Apply(false, false);

            result = Resize(source, new Vector2Int(2, 2));
            Assert.That(result.width, Is.EqualTo(2));
            Assert.That(result.height, Is.EqualTo(2));
            for (int y = 0; y < 2; y++)
            {
                Color left = result.GetPixel(0, y);
                Color right = result.GetPixel(1, y);
                Assert.That(left.a, Is.EqualTo(0.25f).Within(0.01f), "A one-pixel line covers one quarter of the destination pixel.");
                Assert.That(right.a, Is.Zero.Within(0.01f));
                Assert.That(left.r, Is.EqualTo(1f).Within(0.01f), "Transparent black must not darken the white edge.");
                Assert.That(left.g, Is.EqualTo(1f).Within(0.01f));
                Assert.That(left.b, Is.EqualTo(1f).Within(0.01f));
            }

            Assert.That(source.GetPixel(0, 0).a, Is.EqualTo(1f));
            Assert.That(source.GetPixel(1, 0).a, Is.Zero);
        }
        finally
        {
            if (result != null) { Object.DestroyImmediate(result); }
            Object.DestroyImmediate(source);
        }
    }

    [Test]
    public void DownscaleDiagonalAtNonIntegerRatio_KeepsPartiallyCoveredEdges()
    {
        Texture2D source = new Texture2D(16, 16, TextureFormat.RGBA32, false);
        Texture2D result = null;
        try
        {
            Color32[] pixels = new Color32[16 * 16];
            for (int y = 0; y < 16; y++)
            {
                for (int x = 0; x < 16; x++)
                {
                    pixels[y * 16 + x] = x <= y ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 0);
                }
            }
            source.SetPixels32(pixels);
            source.Apply(false, false);
            result = Resize(source, new Vector2Int(5, 5));

            bool hasTransparent = false;
            bool hasOpaque = false;
            bool hasPartial = false;
            foreach (Color32 pixel in result.GetPixels32())
            {
                hasTransparent |= pixel.a == 0;
                hasOpaque |= pixel.a == 255;
                hasPartial |= pixel.a > 0 && pixel.a < 255;
                if (pixel.a > 0)
                {
                    Assert.That(pixel.r, Is.EqualTo(255).Within(1), "White edge colors should remain white at partial alpha.");
                }
            }
            Assert.That(hasTransparent, Is.True);
            Assert.That(hasOpaque, Is.True);
            Assert.That(hasPartial, Is.True, "A diagonal edge must retain intermediate alpha at a noninteger scale.");
            Assert.That(source.width, Is.EqualTo(16));
            Assert.That(source.height, Is.EqualTo(16));
        }
        finally
        {
            if (result != null) { Object.DestroyImmediate(result); }
            Object.DestroyImmediate(source);
        }
    }

    [Test]
    public void UnreadableSource_CanBeResizedWithoutChangingActiveRenderTarget()
    {
        Texture2D unreadable = CreateTexture(32, 32, new Color(0f, 0f, 1f, 0.5f));
        unreadable.Apply(false, true);
        RenderTexture previous = RenderTexture.active;
        RenderTexture target = RenderTexture.GetTemporary(16, 16, 0);
        try
        {
            RenderTexture.active = target;
            manager.SetCursorTextures(unreadable, null, Vector2.zero);
            Assert.That(RenderTexture.active, Is.SameAs(target));
            Texture2D copy = GetField<Texture2D>(manager, "resizedDefaultCursor");
            AssertScaledCursor(copy, 0.5f);
            Assert.That(unreadable.isReadable, Is.False);
        }
        finally
        {
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            Object.DestroyImmediate(unreadable);
        }
    }

    private static Texture2D CreateTexture(int width, int height, Color color)
    {
        Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        Color[] pixels = new Color[width * height];
        for (int i = 0; i < pixels.Length; i++) { pixels[i] = color; }
        texture.SetPixels(pixels);
        texture.Apply(false, false);
        return texture;
    }

    private static Texture2D Resize(Texture2D source, Vector2Int size)
    {
        MethodInfo method = typeof(CursorManager).GetMethod("ResizeCursor", BindingFlags.Static | BindingFlags.NonPublic);
        Assert.That(method, Is.Not.Null);
        return (Texture2D)method.Invoke(null, new object[] { source, size });
    }

    private static void AssertScaledCursor(Texture2D texture, float expectedAlpha)
    {
        Assert.That(texture, Is.Not.Null);
        Assert.That(texture.width, Is.EqualTo(67));
        Assert.That(texture.height, Is.EqualTo(67));
        Assert.That(texture.format, Is.EqualTo(TextureFormat.RGBA32));
        Assert.That(texture.isReadable, Is.True);
        Assert.That(texture.mipmapCount, Is.EqualTo(1));
        Assert.That(texture.GetPixel(33, 33).a, Is.EqualTo(expectedAlpha).Within(0.02f));
    }

    private static void AssertColorMatches(Color actual, Color expected)
    {
        Assert.That(actual.r, Is.EqualTo(expected.r).Within(0.015f), "Red channel changed during resizing.");
        Assert.That(actual.g, Is.EqualTo(expected.g).Within(0.015f), "Green channel changed during resizing.");
        Assert.That(actual.b, Is.EqualTo(expected.b).Within(0.015f), "Blue channel changed during resizing.");
        Assert.That(actual.a, Is.EqualTo(expected.a).Within(0.015f), "Alpha changed during resizing.");
    }

    private static T GetField<T>(object target, string name)
    {
        FieldInfo field = target.GetType().GetField(name, PrivateInstance);
        Assert.That(field, Is.Not.Null, name);
        return (T)field.GetValue(target);
    }

    private static void Invoke(object target, string methodName, params object[] arguments)
    {
        MethodInfo method = target.GetType().GetMethod(methodName, PrivateInstance);
        Assert.That(method, Is.Not.Null, methodName);
        method.Invoke(target, arguments);
    }
}
