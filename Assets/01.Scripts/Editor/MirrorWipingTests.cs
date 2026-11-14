using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

[Category("CH1")]
public sealed class MirrorWipingTests
{
    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
    private ChapterOneFlowTestFixture fixture;
    private PuzzleController controller;
    private MirrorCleaningPuzzlePopup popup;
    private MirrorStainTarget stain;
    private PuzzleItemUseController itemUse;
    private ItemDefinition handkerchief;
    private GameObject canvasObject;
    private Canvas canvas;
    private GraphicRaycaster raycaster;
    private Texture2D originalTexture;
    private Sprite originalSprite;
    private Camera camera;

    [SetUp]
    public void SetUp()
    {
        fixture = new ChapterOneFlowTestFixture();
        controller = fixture.Puzzle("attic_mirror_cleaning");
        fixture.SeedPuzzleState(controller.PuzzleId, PuzzleState.InProgress);
        canvasObject = new GameObject("MirrorWipingCanvas", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
        canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        ((RectTransform)canvas.transform).sizeDelta = new Vector2(1920f, 1080f);
        raycaster = canvasObject.GetComponent<GraphicRaycaster>();
        popup = Object.Instantiate(controller.Definition.PopupPrefab, canvasObject.transform) as MirrorCleaningPuzzlePopup;
        Assert.That(popup, Is.Not.Null);
        stain = popup.GetComponentsInChildren<MirrorStainTarget>(true)[0];
        itemUse = popup.GetComponent<PuzzleItemUseController>();
        handkerchief = (ItemDefinition)new SerializedObject(stain).FindProperty("acceptedItem").objectReferenceValue;
        Assert.That(handkerchief, Is.Not.Null);

        originalTexture = new Texture2D(64, 64, TextureFormat.RGBA32, false);
        Color32[] pixels = new Color32[64 * 64];
        for (int i = 0; i < pixels.Length; i++) { pixels[i] = new Color32(42, 65, 87, 255); }
        originalTexture.SetPixels32(pixels);
        originalTexture.Apply();
        originalSprite = Sprite.Create(originalTexture, new Rect(0f, 0f, 64f, 64f), new Vector2(0.5f, 0.5f));
        stain.GetComponent<Image>().sprite = originalSprite;
        InvokeIfPresent(stain, "Awake");
        InvokeIfPresent(itemUse, "Awake");
        InvokeIfPresent(popup, "Awake");
        SerializedObject presentation = new SerializedObject(popup.GetComponent<UIPresentation>());
        presentation.FindProperty("preset").objectReferenceValue = null;
        presentation.ApplyModifiedPropertiesWithoutUndo();
        popup.InitializePuzzle(controller);
        popup.Show();
        fixture.Inventory.AddItem(handkerchief);
        Assert.That(itemUse.BeginUse(handkerchief), Is.True);
        Canvas.ForceUpdateCanvases();
    }

    [TearDown]
    public void TearDown()
    {
        if (canvasObject != null)
        {
            // Edit Mode fixtures do not automatically run these MonoBehaviour cleanup callbacks.
            foreach (MirrorStainTarget target in canvasObject.GetComponentsInChildren<MirrorStainTarget>(true))
            {
                target.RestoreCleaning(false);
            }
            Object.DestroyImmediate(canvasObject);
        }
        if (camera != null) { Object.DestroyImmediate(camera.gameObject); }
        if (originalSprite != null) { Object.DestroyImmediate(originalSprite); }
        if (originalTexture != null) { Object.DestroyImmediate(originalTexture); }
        fixture?.Dispose();
    }

    [Test]
    public void CompletedCleaning_ShowsOnlyTheCompletionEffect_AndResetsOnClose()
    {
        MirrorCompletionHighlight effect = popup.GetComponentInChildren<MirrorCompletionHighlight>(true);
        Assert.That(effect, Is.Not.Null);
        Assert.That(effect.IsPlaying, Is.False);
        UnityEngine.UI.Image overlay = effect.GetComponent<UnityEngine.UI.Image>();
        Material original = overlay.material;
        Assert.That(overlay.raycastTarget, Is.False);
        MirrorStainTarget[] targets = popup.GetComponentsInChildren<MirrorStainTarget>(true);
        targets[0].RestoreCleaning(true);
        typeof(MirrorCleaningPuzzlePopup).GetMethod("HandleStainCleaned", PrivateInstance)
            .Invoke(popup, new object[] { targets[0] });
        Assert.That(effect.IsPlaying, Is.False);
        targets[1].RestoreCleaning(true);
        typeof(MirrorCleaningPuzzlePopup).GetMethod("HandleStainCleaned", PrivateInstance)
            .Invoke(popup, new object[] { targets[1] });
        Assert.That(effect.IsPlaying, Is.True);
        Assert.That(overlay.enabled, Is.True);
        Assert.That(overlay.material, Is.Not.SameAs(original));
        Assert.That(controller.IsSolved, Is.True);
        Assert.That(itemUse.SelectedItem, Is.Null);
        popup.Hide();
        Assert.That(effect.IsPlaying, Is.False);
        Assert.That(overlay.enabled, Is.False);
        Assert.That(overlay.material, Is.SameAs(original));
    }

    [Test]
    public void Wipe_RemovesPixelsImmediatelyWithoutChangingOriginalSpriteOrTexture()
    {
        PointerEventData point = PointerAt(new Vector2(0.5f, 0.5f));
        stain.OnPointerDown(point);
        stain.OnDrag(point);

        Assert.That(stain.CleanedFraction, Is.GreaterThan(0f).And.LessThan(0.9f));
        Sprite runtimeSprite = stain.GetComponent<Image>().sprite;
        Assert.That(runtimeSprite, Is.Not.SameAs(originalSprite));
        Assert.That(runtimeSprite.texture.GetPixel(32, 32).a, Is.Zero);
        Assert.That(originalTexture.GetPixel(32, 32).a, Is.EqualTo(1f));
        Assert.That(originalSprite.texture, Is.SameAs(originalTexture));
        stain.OnPointerUp(point);
    }

    [Test]
    public void MirrorBackgroundPress_CanBeginWipingWhenDraggedOntoStain()
    {
        RectTransform mirror = MirrorGlass();
        PointerEventData outside = PointerAtMirror(mirror, Vector2.one * 0.5f, mirror.gameObject);
        ExecuteEvents.Execute(popup.gameObject, outside, ExecuteEvents.pointerDownHandler);
        Assert.That(stain.CleanedFraction, Is.Zero);
        PointerEventData inside = PointerAt(new Vector2(0.5f, 0.5f));
        ExecuteEvents.Execute(popup.gameObject, inside, ExecuteEvents.dragHandler);
        Assert.That(stain.CleanedFraction, Is.GreaterThan(0f).And.LessThan(0.9f));
        Assert.That(stain.GetComponent<Image>().sprite.texture.GetPixel(32, 32).a, Is.Zero);
        ExecuteEvents.Execute(popup.gameObject, inside, ExecuteEvents.pointerUpHandler);
    }

    [Test]
    public void ReleasedBackgroundPress_CannotStartWipingWithoutAnotherPress()
    {
        RectTransform mirror = MirrorGlass();
        PointerEventData outside = PointerAtMirror(mirror, Vector2.one * 0.5f, mirror.gameObject);
        ExecuteEvents.Execute(popup.gameObject, outside, ExecuteEvents.pointerDownHandler);
        ExecuteEvents.Execute(popup.gameObject, outside, ExecuteEvents.pointerUpHandler);
        ExecuteEvents.Execute(popup.gameObject, PointerAt(new Vector2(0.5f, 0.5f)), ExecuteEvents.dragHandler);
        Assert.That(stain.CleanedFraction, Is.Zero);
    }

    [TestCase(false)]
    [TestCase(true)]
    public void OneBackgroundPress_CanWipeTwoStainsWithoutReleasing(bool completeFirst)
    {
        MirrorStainTarget other = popup.GetComponentsInChildren<MirrorStainTarget>(true)[1];
        other.GetComponent<Image>().sprite = originalSprite;
        InvokeIfPresent(other, "Awake");
        RectTransform mirror = MirrorGlass();
        ExecuteEvents.Execute(popup.gameObject, PointerAtMirror(mirror, Vector2.one * 0.5f, mirror.gameObject), ExecuteEvents.pointerDownHandler);
        PointerEventData first = PointerAt(stain, new Vector2(0.05f, 0.05f));
        ExecuteEvents.Execute(popup.gameObject, first, ExecuteEvents.dragHandler);
        Assert.That(stain.CleanedFraction, Is.GreaterThan(0f));
        if (completeFirst)
        {
            for (int row = 0; row < 18 && stain.gameObject.activeSelf; row++)
            {
                float y = Mathf.Lerp(0.05f, 0.95f, row / 17f);
                float x = row % 2 == 0 ? 0.95f : 0.05f;
                ExecuteEvents.Execute(popup.gameObject, PointerAt(stain, new Vector2(x, y)), ExecuteEvents.dragHandler);
            }
            Assert.That(stain.gameObject.activeSelf, Is.False);
        }
        PointerEventData second = PointerAt(other, new Vector2(0.5f, 0.5f));
        ExecuteEvents.Execute(popup.gameObject, second, ExecuteEvents.dragHandler);
        Assert.That(other.CleanedFraction, Is.GreaterThan(0f));
        ExecuteEvents.Execute(popup.gameObject, second, ExecuteEvents.pointerUpHandler);
    }

    [Test]
    public void ButtonOrInventoryPress_DoesNotStartWipingAfterDraggingOntoStain()
    {
        GameObject button = new GameObject("WipeOriginButton", typeof(RectTransform), typeof(Image), typeof(Button));
        GameObject inventory = new GameObject("WipeOriginInventory", typeof(RectTransform), typeof(PuzzleInventoryIndexItem));
        button.transform.SetParent(popup.transform, false);
        inventory.transform.SetParent(popup.transform, false);
        try
        {
            RectTransform mirror = MirrorGlass();
            foreach (GameObject origin in new[] { button, inventory })
            {
                ExecuteEvents.Execute(popup.gameObject, PointerAtMirror(mirror, Vector2.one * 0.5f, origin), ExecuteEvents.pointerDownHandler);
                PointerEventData inside = PointerAt(new Vector2(0.5f, 0.5f));
                ExecuteEvents.Execute(popup.gameObject, inside, ExecuteEvents.dragHandler);
                Assert.That(stain.CleanedFraction, Is.Zero, origin.name);
                ExecuteEvents.Execute(popup.gameObject, inside, ExecuteEvents.pointerUpHandler);
            }
        }
        finally
        {
            Object.DestroyImmediate(button);
            Object.DestroyImmediate(inventory);
        }
    }

    [Test]
    public void PressOutsideMirrorSurface_DoesNotArmWiping()
    {
        RectTransform mirror = MirrorGlass();
        ExecuteEvents.Execute(popup.gameObject, PointerAtMirror(mirror, new Vector2(1.2f, 0.5f), mirror.gameObject), ExecuteEvents.pointerDownHandler);
        PointerEventData inside = PointerAt(new Vector2(0.5f, 0.5f));
        ExecuteEvents.Execute(popup.gameObject, inside, ExecuteEvents.dragHandler);
        Assert.That(stain.CleanedFraction, Is.Zero);
        ExecuteEvents.Execute(popup.gameObject, inside, ExecuteEvents.pointerUpHandler);
    }

    [Test]
    public void AuthoredStainSprite_CanBeCopiedAndWipedWithoutChangingItsAsset()
    {
        MirrorCleaningPuzzlePopup authored = Object.Instantiate(controller.Definition.PopupPrefab, canvasObject.transform) as MirrorCleaningPuzzlePopup;
        MirrorStainTarget actual = authored.GetComponentsInChildren<MirrorStainTarget>(true)[0];
        PuzzleItemUseController authoredUse = authored.GetComponent<PuzzleItemUseController>();
        Image image = actual.GetComponent<Image>();
        Sprite assetSprite = image.sprite;
        string assetPath = AssetDatabase.GetAssetPath(assetSprite);
        Assert.That(assetPath, Is.Not.Empty);
        InvokeIfPresent(actual, "Awake");
        InvokeIfPresent(authoredUse, "Awake");
        InvokeIfPresent(authored, "Awake");
        SerializedObject presentation = new SerializedObject(authored.GetComponent<UIPresentation>());
        presentation.FindProperty("preset").objectReferenceValue = null;
        presentation.ApplyModifiedPropertiesWithoutUndo();
        authored.InitializePuzzle(controller);
        authored.Show();
        Assert.That(authoredUse.BeginUse(handkerchief), Is.True);
        Canvas.ForceUpdateCanvases();

        PointerEventData point = PointerAt(actual, new Vector2(0.5f, 0.5f));
        actual.OnPointerDown(point);
        actual.OnDrag(point);
        Assert.That(actual.CleanedFraction, Is.GreaterThan(0f).And.LessThan(0.9f));
        Assert.That(image.sprite, Is.Not.SameAs(assetSprite));
        Assert.That(AssetDatabase.LoadAssetAtPath<Sprite>(assetPath), Is.SameAs(assetSprite));

        actual.OnPointerUp(point);
        authored.InitializePuzzle(controller);
        Assert.That(image.sprite, Is.SameAs(assetSprite));
        Assert.That(actual.CleanedFraction, Is.Zero);
    }

    [Test]
    public void RepeatedWipeOnTheSameSpot_DoesNotIncreaseCleanedFraction()
    {
        PointerEventData point = PointerAt(new Vector2(0.5f, 0.5f));
        stain.OnPointerDown(point);
        stain.OnDrag(point);
        float first = stain.CleanedFraction;
        Assert.That(first, Is.GreaterThan(0f));
        for (int i = 0; i < 5; i++) { stain.OnDrag(point); }
        Assert.That(stain.CleanedFraction, Is.EqualTo(first));
        stain.OnPointerUp(point);
    }

    [Test]
    public void RaycastFilter_UsesOriginalAlphaEvenAfterTheSpotIsWiped()
    {
        stain.RestoreCleaning(false);
        originalTexture.filterMode = FilterMode.Point;
        for (int y = 4; y < 12; y++)
        {
            for (int x = 4; x < 12; x++)
            {
                originalTexture.SetPixel(x, y, new Color(0f, 0f, 0f, 0f));
            }
        }
        originalTexture.Apply();
        PointerEventData transparent = PointerAt(new Vector2(8.5f / 64f, 8.5f / 64f));
        PointerEventData opaque = PointerAt(new Vector2(32.5f / 64f, 32.5f / 64f));

        Assert.That(stain.IsRaycastLocationValid(transparent.position, null), Is.False);
        Assert.That(stain.IsRaycastLocationValid(opaque.position, null), Is.True);
        stain.OnPointerDown(opaque);
        stain.OnDrag(opaque);
        Assert.That(stain.GetComponent<Image>().sprite.texture.GetPixel(32, 32).a, Is.Zero);
        Assert.That(stain.IsRaycastLocationValid(opaque.position, null), Is.True,
            "A wiped pixel that was originally opaque must still accept the captured gesture.");
        stain.OnPointerUp(opaque);
    }

    [Test]
    public void PopupBackgroundAndUiBlockers_DoNotEraseUnrelatedStains()
    {
        GameObject button = new GameObject("WipeBlockerButton", typeof(RectTransform), typeof(Image), typeof(Button));
        button.transform.SetParent(popup.transform, false);
        GameObject inventory = new GameObject("WipeBlockerInventory", typeof(RectTransform), typeof(PuzzleInventoryIndexItem));
        inventory.transform.SetParent(popup.transform, false);
        try
        {
            PointerEventData start = PointerAt(new Vector2(0.15f, 0.25f));
            stain.OnPointerDown(start);
            GameObject background = new GameObject("WipeBackground", typeof(RectTransform), typeof(Image));
            background.transform.SetParent(popup.transform, false);
            PointerEventData backgroundEnd = PointerAt(new Vector2(0.85f, 0.25f));
            backgroundEnd.pointerCurrentRaycast = new RaycastResult { module = raycaster, gameObject = background };
            stain.OnDrag(backgroundEnd);
            Assert.That(stain.GetComponent<Image>().sprite.texture.GetPixel(32, 16).a, Is.Zero,
                "Dragging over the popup background must continue the capsule from the prior sample.");

            float beforeBlockers = stain.CleanedFraction;
            MirrorStainTarget other = popup.GetComponentsInChildren<MirrorStainTarget>(true)[1];
            foreach (GameObject blocker in new[] { button, inventory, other.gameObject })
            {
                PointerEventData blocked = PointerAt(new Vector2(0.5f, 0.8f));
                blocked.pointerCurrentRaycast = new RaycastResult { module = raycaster, gameObject = blocker };
                stain.OnDrag(blocked);
                Assert.That(stain.CleanedFraction, Is.EqualTo(beforeBlockers), blocker.name);
            }

            PointerEventData backgroundResume = PointerAt(new Vector2(0.85f, 0.8f));
            backgroundResume.pointerCurrentRaycast = new RaycastResult { module = raycaster, gameObject = stain.gameObject };
            stain.OnDrag(backgroundResume);
            Assert.That(stain.CleanedFraction, Is.GreaterThan(beforeBlockers));
            stain.OnPointerUp(backgroundResume);
        }
        finally
        {
            Object.DestroyImmediate(button);
            Object.DestroyImmediate(inventory);
        }
    }

    [TestCase(false)]
    [TestCase(true)]
    public void LongDrag_ErasesBetweenPointerSamplesOnOverlayAndCameraCanvas(bool cameraCanvas)
    {
        if (cameraCanvas)
        {
            camera = new GameObject("MirrorWipingCamera", typeof(Camera)).GetComponent<Camera>();
            camera.orthographic = true;
            camera.transform.position = new Vector3(0f, 0f, -10f);
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 10f;
            Canvas.ForceUpdateCanvases();
        }

        PointerEventData start = PointerAt(new Vector2(0.15f, 0.5f));
        PointerEventData end = PointerAt(new Vector2(0.85f, 0.5f));
        stain.OnPointerDown(start);
        stain.OnDrag(end);

        Assert.That(stain.CleanedFraction, Is.GreaterThan(0f).And.LessThan(0.9f));
        Texture2D output = stain.GetComponent<Image>().sprite.texture;
        Assert.That(output.GetPixel(32, 32).a, Is.Zero, "A large pointer step must not leave gaps in the middle.");
        Assert.That(output.GetPixel(32, 5).a, Is.EqualTo(1f));
        stain.OnPointerUp(end);
    }

    [Test]
    public void WrongItemAndRightMouseButton_DoNotClean()
    {
        fixture.Inventory.AddItem(fixture.Doorknob);
        Assert.That(itemUse.BeginUse(fixture.Doorknob), Is.True);
        PointerEventData point = PointerAt(new Vector2(0.5f, 0.5f));
        stain.OnPointerDown(point);
        stain.OnDrag(point);
        stain.OnPointerUp(point);
        Assert.That(stain.CleanedFraction, Is.Zero);

        Assert.That(itemUse.BeginUse(handkerchief), Is.True);
        point.button = PointerEventData.InputButton.Right;
        stain.OnPointerDown(point);
        stain.OnDrag(point);
        stain.OnPointerUp(point);
        Assert.That(stain.CleanedFraction, Is.Zero);
    }

    [Test]
    public void RemovingHandkerchiefFromInventory_PreventsWipingEvenIfStillSelected()
    {
        Assert.That(fixture.Inventory.RemoveItem(handkerchief), Is.True);
        PointerEventData point = PointerAt(new Vector2(0.5f, 0.5f));
        stain.OnPointerDown(point);
        stain.OnDrag(point);
        Assert.That(stain.CleanedFraction, Is.Zero);
    }

    [Test]
    public void CompletedStain_FiresOnceAndPersistsWhilePartialStainResets()
    {
        MirrorStainTarget partial = popup.GetComponentsInChildren<MirrorStainTarget>(true)[1];
        int events = 0;
        stain.Cleaned += _ => events++;
        PointerEventData start = PointerAt(new Vector2(0.05f, 0.05f));
        stain.OnPointerDown(start);
        for (int row = 0; row < 18 && stain.gameObject.activeSelf; row++)
        {
            float y = Mathf.Lerp(0.05f, 0.95f, row / 17f);
            float x = row % 2 == 0 ? 0.95f : 0.05f;
            stain.OnDrag(PointerAt(new Vector2(x, y)));
        }

        Assert.That(stain.gameObject.activeSelf, Is.False);
        Assert.That(events, Is.EqualTo(1));
        Assert.That(fixture.PuzzleProgress.IsTargetCompleted(controller.PuzzleId, stain.ProgressId), Is.True);
        stain.OnPointerUp(start);
        Assert.That(events, Is.EqualTo(1));

        popup.InitializePuzzle(controller);
        Assert.That(stain.gameObject.activeSelf, Is.False, "A saved completed stain must stay hidden.");
        Assert.That(partial.gameObject.activeSelf, Is.True);
        Assert.That(events, Is.EqualTo(1), "Restoration must not replay a clean event.");
    }

    [Test]
    public void ReinitializePartialStain_RestoresItsOriginalPixels()
    {
        PointerEventData point = PointerAt(new Vector2(0.5f, 0.5f));
        stain.OnPointerDown(point);
        stain.OnDrag(point);
        stain.OnPointerUp(point);
        Assert.That(stain.CleanedFraction, Is.GreaterThan(0f));
        Assert.That(fixture.PuzzleProgress.IsTargetCompleted(controller.PuzzleId, stain.ProgressId), Is.False);

        popup.InitializePuzzle(controller);
        Assert.That(stain.gameObject.activeSelf, Is.True);
        Assert.That(stain.CleanedFraction, Is.Zero);
        Assert.That(stain.GetComponent<Image>().sprite.texture.GetPixel(32, 32).a, Is.EqualTo(1f));
        Assert.That(originalTexture.GetPixel(32, 32).a, Is.EqualTo(1f));
    }

    [Test]
    public void CancelToolAndClosePopup_StopTheCurrentStroke()
    {
        PointerEventData start = PointerAt(new Vector2(0.2f, 0.5f));
        PointerEventData next = PointerAt(new Vector2(0.8f, 0.5f));
        stain.OnPointerDown(start);
        stain.OnDrag(start);
        float first = stain.CleanedFraction;
        itemUse.CancelUse();
        stain.OnDrag(next);
        Assert.That(stain.CleanedFraction, Is.EqualTo(first));

        Assert.That(itemUse.BeginUse(handkerchief), Is.True);
        stain.OnDrag(next);
        Assert.That(stain.CleanedFraction, Is.EqualTo(first), "Reselecting must require a fresh press.");
        stain.OnPointerDown(start);
        popup.Hide();
        popup.Show();
        Assert.That(itemUse.BeginUse(handkerchief), Is.True);
        stain.OnDrag(next);
        Assert.That(stain.CleanedFraction, Is.EqualTo(first));
    }

    [Test]
    public void DisableStain_StopsTheStrokeUntilANewPress()
    {
        PointerEventData start = PointerAt(new Vector2(0.2f, 0.5f));
        PointerEventData next = PointerAt(new Vector2(0.8f, 0.5f));
        stain.OnPointerDown(start);
        stain.OnDrag(start);
        float first = stain.CleanedFraction;
        stain.gameObject.SetActive(false);
        InvokeIfPresent(stain, "OnDisable");
        stain.gameObject.SetActive(true);
        stain.OnDrag(next);
        Assert.That(stain.CleanedFraction, Is.EqualTo(first));
    }

    private PointerEventData PointerAt(Vector2 normalized)
    {
        return PointerAt(stain, normalized);
    }

    private RectTransform MirrorGlass()
    {
        foreach (RectTransform rect in popup.GetComponentsInChildren<RectTransform>(true))
        {
            if (rect.name == "MirrorGlass") { return rect; }
        }
        Assert.Fail("The authored cleaning popup must contain MirrorGlass.");
        return null;
    }

    private PointerEventData PointerAtMirror(RectTransform mirror, Vector2 normalized, GameObject hit)
    {
        Rect bounds = mirror.rect;
        Vector2 local = new Vector2(Mathf.LerpUnclamped(bounds.xMin, bounds.xMax, normalized.x),
            Mathf.LerpUnclamped(bounds.yMin, bounds.yMax, normalized.y));
        return new PointerEventData(null)
        {
            button = PointerEventData.InputButton.Left,
            pointerId = -1,
            position = RectTransformUtility.WorldToScreenPoint(canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : camera, mirror.TransformPoint(local)),
            pointerPressRaycast = new RaycastResult { module = raycaster, gameObject = hit },
            pointerCurrentRaycast = new RaycastResult { module = raycaster, gameObject = hit }
        };
    }

    private PointerEventData PointerAt(MirrorStainTarget target, Vector2 normalized)
    {
        RectTransform rect = (RectTransform)target.transform;
        Rect bounds = rect.rect;
        Vector2 local = new Vector2(Mathf.Lerp(bounds.xMin, bounds.xMax, normalized.x), Mathf.Lerp(bounds.yMin, bounds.yMax, normalized.y));
        return new PointerEventData(null)
        {
            button = PointerEventData.InputButton.Left,
            pointerId = -1,
            position = RectTransformUtility.WorldToScreenPoint(canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : camera, rect.TransformPoint(local)),
            pointerPressRaycast = new RaycastResult { module = raycaster, gameObject = target.gameObject },
            pointerCurrentRaycast = new RaycastResult { module = raycaster, gameObject = target.gameObject }
        };
    }

    private static void InvokeIfPresent(MonoBehaviour target, string name)
    {
        MethodInfo method = target.GetType().GetMethod(name, PrivateInstance);
        method?.Invoke(target, null);
    }
}
