using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public sealed class MirrorMarkingLayoutTests
{
    private readonly List<Object> owned = new List<Object>();

    [TearDown]
    public void TearDown()
    {
        for (int i = owned.Count - 1; i >= 0; i--)
        {
            Object.DestroyImmediate(owned[i]);
        }
        owned.Clear();
    }

    [Test]
    public void BackgroundModifier_PreservesAssetMaterialAndStencilWhenLayoutChanges()
    {
        Material source = Own(new Material(Shader.Find("UI/MirrorMarkingBackground")));
        source.SetFloat("_Stencil", 7f);
        GameObject owner = Own(new GameObject("Mark background", typeof(RectTransform), typeof(UnityEngine.UI.Image)));
        UnityEngine.UI.Image image = owner.GetComponent<UnityEngine.UI.Image>();
        image.material = source;
        MirrorMarkingBackground background = owner.AddComponent<MirrorMarkingBackground>();
        MirrorMarkingLayout2D layout = Own(ScriptableObject.CreateInstance<MirrorMarkingLayout2D>());
        background.Layout = layout;
        Material rendering = background.GetModifiedMaterial(source);
        layout.SetLineProjection(new Vector4(1f, 0f, -35f, 0f), new Vector4(0f, 1f, -20f, 0f));

        Assert.That(image.material, Is.SameAs(source));
        Assert.That(rendering, Is.Not.SameAs(source));
        Assert.That(rendering.GetFloat("_Stencil"), Is.EqualTo(7f));
        Assert.That(rendering.GetVector("_LineMappingX"), Is.EqualTo(new Vector4(1f, 0f, -35f, 0f)));
        Assert.That(source.GetVector("_LineMappingX"), Is.EqualTo(new Vector4(1f, 0f, 0f, 0f)));
        background.enabled = false;
        Assert.That(rendering == null, Is.True);
        Assert.That(image.material, Is.SameAs(source));
    }

    [Test]
    public void Preview_MovingOnlyLineClearsOldPixelsAndPreservesDotWithoutSaving()
    {
        MirrorMarkingLayout2D asset = AssetDatabase.LoadAssetAtPath<MirrorMarkingLayout2D>(MirrorPuzzlePreview.Layout2DPath);
        string beforeAsset = JsonUtility.ToJson(asset);
        using (MirrorPuzzlePreview preview = new MirrorPuzzlePreview())
        {
            MirrorPuzzleLayoutSettings settings = preview.ReadSettings();
            MirrorMarkingLayout2D projected = Own(ScriptableObject.CreateInstance<MirrorMarkingLayout2D>());
            preview.Render(settings, 0f);
            GameObject previewRoot = (GameObject)typeof(MirrorPuzzlePreview).GetField("popupContents", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(preview);
            previewRoot.GetComponent<MirrorPuzzlePopup>().ProjectMarkingsTo(projected);
            Vector2 oldLine = Destination(projected.LineMappingX, projected.LineMappingY, new Vector2(644f, 350f));
            Vector2 dot = Destination(projected.DotMappingX, projected.DotMappingY, new Vector2(680f, 306f));
            Texture2D before = Read(preview.Texture2D);
            settings.LinePosition += new Vector3(0.45f, 0f, 0f);
            preview.Render(settings, 0f);
            previewRoot.GetComponent<MirrorPuzzlePopup>().ProjectMarkingsTo(projected);
            Vector2 movedLine = Destination(projected.LineMappingX, projected.LineMappingY, new Vector2(644f, 350f));
            Texture2D after = Read(preview.Texture2D);

            Assert.That(ColorDistance(PixelAt(after, oldLine), Pixel(before, 620, 380)), Is.LessThan(0.015f));
            Assert.That(ColorDistance(PixelAt(after, movedLine), PixelAt(before, movedLine)), Is.GreaterThan(0.03f));
            Assert.That(ColorDistance(PixelAt(after, dot), PixelAt(before, dot)), Is.LessThan(0.005f));
            Assert.That(JsonUtility.ToJson(asset), Is.EqualTo(beforeAsset));
        }
    }

    [Test]
    public void Projection_Matches3DCornersAndLocksFullArtworkFrame()
    {
        GameObject root = Own(Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(MirrorPuzzlePreview.PopupPath)));
        SerializedObject popup = new SerializedObject(root.GetComponent<MirrorPuzzlePopup>());
        Camera camera = (Camera)popup.FindProperty("stageCamera").objectReferenceValue;
        Renderer frame = (Renderer)popup.FindProperty("frameRenderer").objectReferenceValue;
        Transform pivot = (Transform)popup.FindProperty("mirrorPivot").objectReferenceValue;
        pivot.localRotation = Quaternion.identity;
        Assert.That(MirrorArtworkProjection.AlignCamera(camera, frame), Is.True);
        Mesh frameMesh = frame.GetComponent<MeshFilter>().sharedMesh;
        Vector3 lower = camera.WorldToViewportPoint(frame.transform.TransformPoint(frameMesh.bounds.min));
        Vector3 upper = camera.WorldToViewportPoint(frame.transform.TransformPoint(frameMesh.bounds.max));
        Assert.That(Vector2.Distance(lower, Vector2.zero), Is.LessThan(0.0001f));
        Assert.That(Vector2.Distance(upper, Vector2.one), Is.LessThan(0.0001f));

        Transform line = pivot.Find("StainOverlay/Line");
        line.parent.localScale = new Vector3(1.3f, 0.8f, 1f);
        line.localPosition += new Vector3(0.2f, -0.3f, 0f);
        line.localEulerAngles = new Vector3(15f, 20f, 37f);
        line.localScale = new Vector3(0.9f, 1.4f, 1f);
        MirrorMarkingLayout2D layout = Own(ScriptableObject.CreateInstance<MirrorMarkingLayout2D>());
        Assert.That(root.GetComponent<MirrorPuzzlePopup>().ProjectMarkingsTo(layout), Is.True);
        Mesh mesh = line.GetComponent<MeshFilter>().sharedMesh;
        Vector2[] expected = { new Vector2(632f, 363f), new Vector2(657f, 363f), new Vector2(657f, 336f), new Vector2(632f, 336f) };
        Vector3[] vertices = mesh.vertices;
        for (int i = 0; i < vertices.Length; i++)
        {
            Vector3 viewport = camera.WorldToViewportPoint(line.TransformPoint(vertices[i]));
            Vector2 screen = new Vector2(viewport.x * 1050f, viewport.y * 730f);
            Vector2 source = new Vector2(Vector2.Dot(layout.LineMappingX, screen) + layout.LineMappingX.z,
                Vector2.Dot(layout.LineMappingY, screen) + layout.LineMappingY.z);
            Assert.That(Vector2.Distance(source, expected[i]), Is.LessThan(0.1f));
        }
    }

    [Test]
    public void EditorReload_RefreshesUntouchedValuesAndBlocksConflictingUnsavedValues()
    {
        MirrorPuzzleLayoutWindow window = Own(ScriptableObject.CreateInstance<MirrorPuzzleLayoutWindow>());
        window.CreateGUI();
        BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        FieldInfo settingsField = typeof(MirrorPuzzleLayoutWindow).GetField("settings", flags);
        FieldInfo snapshotField = typeof(MirrorPuzzleLayoutWindow).GetField("savedSnapshot", flags);
        MethodInfo reload = typeof(MirrorPuzzleLayoutWindow).GetMethod("LoadPreview", flags);
        MirrorPuzzleLayoutSettings current = (MirrorPuzzleLayoutSettings)settingsField.GetValue(window);
        string currentJson = JsonUtility.ToJson(current);
        MirrorPuzzleLayoutSettings stale = JsonUtility.FromJson<MirrorPuzzleLayoutSettings>(currentJson);
        stale.LinePosition -= Vector3.right * 0.1f;
        string staleJson = JsonUtility.ToJson(stale);
        settingsField.SetValue(window, stale);
        snapshotField.SetValue(window, staleJson);
        reload.Invoke(window, new object[] { false });
        Assert.That(JsonUtility.ToJson(settingsField.GetValue(window)), Is.EqualTo(currentJson));

        MirrorPuzzleLayoutSettings edited = JsonUtility.FromJson<MirrorPuzzleLayoutSettings>(staleJson);
        edited.LinePosition -= Vector3.right * 0.5f;
        settingsField.SetValue(window, edited);
        snapshotField.SetValue(window, staleJson);
        reload.Invoke(window, new object[] { false });
        UnityEngine.UIElements.Button save = (UnityEngine.UIElements.Button)typeof(MirrorPuzzleLayoutWindow).GetField("saveButton", flags).GetValue(window);
        Assert.That(save.enabledSelf, Is.False);
        Assert.That(((MirrorPuzzleLayoutSettings)settingsField.GetValue(window)).LinePosition, Is.EqualTo(edited.LinePosition));
        MirrorMarkingLayout2D asset = AssetDatabase.LoadAssetAtPath<MirrorMarkingLayout2D>(MirrorPuzzlePreview.Layout2DPath);
        string assetJson = JsonUtility.ToJson(asset);
        typeof(MirrorPuzzleLayoutWindow).GetMethod("Save", flags).Invoke(window, null);
        Assert.That(JsonUtility.ToJson(asset), Is.EqualTo(assetJson));
    }

    [Test]
    public void Projection_HidesMarksThatAreDisabledEdgeOnOrCulledIn3D()
    {
        GameObject root = Own(Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(MirrorPuzzlePreview.PopupPath)));
        MirrorPuzzlePopup popup = root.GetComponent<MirrorPuzzlePopup>();
        Transform pivot = (Transform)new SerializedObject(popup).FindProperty("mirrorPivot").objectReferenceValue;
        Transform line = pivot.Find("StainOverlay/Line");
        MirrorMarkingLayout2D layout = Own(ScriptableObject.CreateInstance<MirrorMarkingLayout2D>());
        line.gameObject.SetActive(false);
        Assert.That(popup.ProjectMarkingsTo(layout), Is.True);
        Assert.That(layout.LineVisible, Is.False);
        line.gameObject.SetActive(true);
        line.localScale = new Vector3(0f, 1f, 1f);
        popup.ProjectMarkingsTo(layout);
        Assert.That(layout.LineVisible, Is.False);
        line.localScale = Vector3.one;
        line.localRotation = Quaternion.Euler(0f, 180f, 0f);
        popup.ProjectMarkingsTo(layout);
        Assert.That(layout.LineVisible, Is.False);
        line.localRotation = Quaternion.identity;
        popup.ProjectMarkingsTo(layout);
        Assert.That(layout.LineVisible, Is.True);
    }

    [Test]
    public void Background_Uses3DSourceTransformInsteadOfStale2DCache()
    {
        GameObject source = Own(Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(MirrorPuzzlePreview.PopupPath)));
        MirrorPuzzlePopup popup = source.GetComponent<MirrorPuzzlePopup>();
        SerializedObject popupData = new SerializedObject(popup);
        Transform pivot = (Transform)popupData.FindProperty("mirrorPivot").objectReferenceValue;
        Transform line = pivot.Find("StainOverlay/Line");
        Material material = Own(new Material(Shader.Find("UI/MirrorMarkingBackground")));
        GameObject owner = Own(new GameObject("Projected background", typeof(RectTransform), typeof(UnityEngine.UI.Image)));
        owner.GetComponent<UnityEngine.UI.Image>().material = material;
        MirrorMarkingBackground background = owner.AddComponent<MirrorMarkingBackground>();
        MirrorMarkingLayout2D stale = Own(ScriptableObject.CreateInstance<MirrorMarkingLayout2D>());
        string unchanged = JsonUtility.ToJson(stale);
        background.Layout = stale;
        SerializedObject backgroundData = new SerializedObject(background);
        backgroundData.FindProperty("sourcePopup").objectReferenceValue = popup;
        backgroundData.ApplyModifiedPropertiesWithoutUndo();
        Material rendered = background.GetModifiedMaterial(material);
        Vector4 before = rendered.GetVector("_LineMappingX");
        line.localPosition += Vector3.right * 0.25f;
        rendered = background.GetModifiedMaterial(material);
        Assert.That(rendered.GetVector("_LineMappingX"), Is.Not.EqualTo(before));
        MirrorMarkingLayout2D expected = Own(ScriptableObject.CreateInstance<MirrorMarkingLayout2D>());
        popup.ProjectMarkingsTo(expected);
        Assert.That(rendered.GetVector("_LineMappingX"), Is.EqualTo(expected.LineMappingX));
        Assert.That(JsonUtility.ToJson(stale), Is.EqualTo(unchanged));
    }

    [Test]
    public void AuthoredPopups_Share2DLayoutAndKeepIndependent3DMarksWithoutSheen()
    {
        GameObject cleaning = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/04.Prefabs/UI/Popup/Puzzle/MirrorCleaningPuzzlePopup.prefab");
        GameObject rotation = AssetDatabase.LoadAssetAtPath<GameObject>(MirrorPuzzlePreview.PopupPath);
        Assert.That(cleaning.GetComponentInChildren<MirrorMarkingBackground>(true).Layout,
            Is.SameAs(rotation.GetComponentInChildren<MirrorMarkingBackground>(true).Layout));
        MirrorPuzzlePopup source = rotation.GetComponent<MirrorPuzzlePopup>();
        foreach (MirrorMarkingBackground background in cleaning.GetComponentsInChildren<MirrorMarkingBackground>(true))
        {
            Assert.That(new SerializedObject(background).FindProperty("sourcePopup").objectReferenceValue, Is.SameAs(source));
        }
        Assert.That(new SerializedObject(cleaning.GetComponentInChildren<MirrorCompletionHighlight>(true)).FindProperty("sourcePopup").objectReferenceValue,
            Is.SameAs(source));
        SerializedObject popup = new SerializedObject(rotation.GetComponent<MirrorPuzzlePopup>());
        Transform pivot = (Transform)popup.FindProperty("mirrorPivot").objectReferenceValue;
        Transform group = pivot.Find("StainOverlay");
        Assert.That(group.Find("Line").GetComponent<MeshRenderer>(), Is.Not.Null);
        Assert.That(group.Find("Dot").GetComponent<MeshRenderer>(), Is.Not.Null);
        Assert.That(group.Find("Line").GetComponent<MeshFilter>().sharedMesh.bounds.center.sqrMagnitude, Is.LessThan(0.000001f));
        Assert.That(group.Find("Dot").GetComponent<MeshFilter>().sharedMesh.bounds.center.sqrMagnitude, Is.LessThan(0.000001f));
        Material glass = (Material)popup.FindProperty("mirrorMaterial").objectReferenceValue;
        Assert.That(glass.GetFloat("_SheenStrength"), Is.Zero);
    }

    [Test]
    public void AuthoredMarks_HaveDepthClearanceInFrontOfGlassAndBehindFrame()
    {
        GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(MirrorPuzzlePreview.PopupPath);
        SerializedObject popup = new SerializedObject(source.GetComponent<MirrorPuzzlePopup>());
        Transform pivot = (Transform)popup.FindProperty("mirrorPivot").objectReferenceValue;
        Renderer glass = (Renderer)popup.FindProperty("mirrorRenderer").objectReferenceValue;
        Renderer frame = (Renderer)popup.FindProperty("frameRenderer").objectReferenceValue;
        float glassZ = pivot.InverseTransformPoint(glass.transform.position).z;
        float frameZ = pivot.InverseTransformPoint(frame.transform.position).z;
        foreach (string path in new[] { "StainOverlay/Line", "StainOverlay/Dot" })
        {
            float markZ = pivot.InverseTransformPoint(pivot.Find(path).position).z;
            // The runtime stage is 10 km from the origin; one float step is nearly 1 mm.
            Assert.That(glassZ - markZ, Is.GreaterThanOrEqualTo(0.004f), path);
            Assert.That(markZ, Is.GreaterThan(frameZ), "The frame must still occlude marks outside its opening.");
        }
    }

    private Texture2D Read(RenderTexture texture)
    {
        RenderTexture previous = RenderTexture.active;
        Texture2D pixels = Own(new Texture2D(texture.width, texture.height, TextureFormat.RGBA32, false));
        try
        {
            RenderTexture.active = texture;
            pixels.ReadPixels(new Rect(0f, 0f, texture.width, texture.height), 0, 0);
            pixels.Apply();
            return pixels;
        }
        finally
        {
            RenderTexture.active = previous;
        }
    }

    private static Color Pixel(Texture2D image, int x, int y)
    {
        return image.GetPixel(x, image.height - 1 - y);
    }

    private static Color PixelAt(Texture2D image, Vector2 bottomUp)
    {
        return image.GetPixel(Mathf.RoundToInt(bottomUp.x), Mathf.RoundToInt(bottomUp.y));
    }

    private static Vector2 Destination(Vector4 rowX, Vector4 rowY, Vector2 source)
    {
        float determinant = rowX.x * rowY.y - rowX.y * rowY.x;
        Vector2 translated = source - new Vector2(rowX.z, rowY.z);
        return new Vector2(rowY.y * translated.x - rowX.y * translated.y,
            -rowY.x * translated.x + rowX.x * translated.y) / determinant;
    }

    private static float ColorDistance(Color first, Color second)
    {
        return Vector3.Distance(new Vector3(first.r, first.g, first.b), new Vector3(second.r, second.g, second.b));
    }

    private T Own<T>(T value) where T : Object
    {
        owned.Add(value);
        return value;
    }
}
