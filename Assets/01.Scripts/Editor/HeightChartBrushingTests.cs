using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

[Category("CH1")]
public sealed class HeightChartBrushingTests
{
    private ChapterOneFlowTestFixture fixture;
    private PuzzleController controller;
    private HeightChartPuzzlePopup popup;
    private HeightChartDustTarget[] dust;
    private PuzzleItemUseController itemUse;
    private ItemDefinition duster;
    private GameObject canvasObject;
    private GraphicRaycaster raycaster;

    [SetUp]
    public void SetUp()
    {
        fixture = new ChapterOneFlowTestFixture();
        controller = fixture.Puzzle("attic_heightchart");
        fixture.SeedPuzzleState(controller.PuzzleId, PuzzleState.InProgress);
        canvasObject = new GameObject("HeightChartBrushingCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        Invoke(scaler, "Update");
        raycaster = canvasObject.GetComponent<GraphicRaycaster>();
        popup = Object.Instantiate(controller.Definition.PopupPrefab, canvasObject.transform) as HeightChartPuzzlePopup;
        Assert.That(popup, Is.Not.Null);
        dust = popup.GetComponentsInChildren<HeightChartDustTarget>(true);
        itemUse = popup.GetComponent<PuzzleItemUseController>();
        duster = (ItemDefinition)new SerializedObject(dust[0]).FindProperty("acceptedItem").objectReferenceValue;
        foreach (HeightChartDustTarget target in dust) { Invoke(target, "Awake"); }
        Invoke(itemUse, "Awake");
        Invoke(popup, "Awake");
        SerializedObject presentation = new SerializedObject(popup.GetComponent<UIPresentation>());
        presentation.FindProperty("preset").objectReferenceValue = null;
        presentation.ApplyModifiedPropertiesWithoutUndo();
        popup.InitializePuzzle(controller);
        popup.Show();
        fixture.Inventory.AddItem(duster);
        Assert.That(itemUse.BeginUse(duster), Is.True);
        Canvas.ForceUpdateCanvases();
    }

    [TearDown]
    public void TearDown()
    {
        if (popup != null) { popup.Hide(); }
        if (canvasObject != null) { Object.DestroyImmediate(canvasObject); }
        fixture?.Dispose();
    }

    [Test]
    public void ClickAndVerticalDrag_DoNotRemoveDust()
    {
        Send(dust[0], 0.5f, 0.3f, ExecuteEvents.pointerDownHandler);
        Send(dust[0], 0.5f, 0.7f, ExecuteEvents.dragHandler);
        Send(dust[0], 0.5f, 0.7f, ExecuteEvents.pointerUpHandler);
        Send(dust[0], 0.5f, 0.7f, ExecuteEvents.pointerClickHandler);
        Assert.That(dust[0].CleanedFraction, Is.Zero);
        Assert.That(dust[0].gameObject.activeSelf, Is.True);
        Assert.That(itemUse.IsUseAnimationPlaying, Is.False);
    }

    [TestCase(1f)]
    [TestCase(0.5f)]
    public void HorizontalDrag_FadesOriginalAlphaByReferenceDistance(float scale)
    {
        popup.transform.localScale = Vector3.one * scale;
        Canvas.ForceUpdateCanvases();
        Image image = dust[0].GetComponent<Image>();
        float originalAlpha = image.color.a;
        float expected = ((RectTransform)dust[0].transform).rect.width * 0.4f / 240f;
        Send(dust[0], 0.3f, 0.5f, ExecuteEvents.pointerDownHandler);
        Send(dust[0], 0.7f, 0.5f, ExecuteEvents.dragHandler);
        Assert.That(dust[0].CleanedFraction, Is.EqualTo(expected).Within(0.001f));
        Assert.That(image.color.a, Is.EqualTo(originalAlpha * (1f - expected)).Within(0.001f));
        Assert.That(fixture.PuzzleProgress.IsTargetCompleted(controller.PuzzleId, dust[0].ProgressId), Is.False);
        Send(dust[0], 0.7f, 0.5f, ExecuteEvents.pointerUpHandler);
    }

    [Test]
    public void OneHeldDrag_CleansTwoDustPatchesAndPreservesDuster()
    {
        Send(dust[0], 0.15f, 0.5f, ExecuteEvents.pointerDownHandler);
        FinishDust(dust[0]);
        Send(dust[1], 0.15f, 0.5f, ExecuteEvents.dragHandler);
        Assert.That(dust[1].CleanedFraction, Is.Zero, "Entering another patch must establish a new baseline.");
        FinishDust(dust[1]);
        Assert.That(dust[0].gameObject.activeSelf, Is.False);
        Assert.That(dust[1].gameObject.activeSelf, Is.False);
        Assert.That(fixture.PuzzleProgress.IsTargetCompleted(controller.PuzzleId, dust[0].ProgressId), Is.True);
        Assert.That(fixture.PuzzleProgress.IsTargetCompleted(controller.PuzzleId, dust[1].ProgressId), Is.True);
        Assert.That(fixture.Inventory.HasItem(duster), Is.True);
        Assert.That(controller.State, Is.EqualTo(PuzzleState.InProgress));
    }

    [Test]
    public void LeavingDust_ResetsDistanceBaseline()
    {
        Send(dust[0], 0.2f, 0.5f, ExecuteEvents.pointerDownHandler);
        Send(dust[0], 0.4f, 0.5f, ExecuteEvents.dragHandler);
        float partial = dust[0].CleanedFraction;
        PointerEventData outside = PointerAt(dust[0], 0.5f, 0.5f);
        outside.pointerCurrentRaycast = default;
        ExecuteEvents.Execute(popup.gameObject, outside, ExecuteEvents.dragHandler);
        Send(dust[0], 0.8f, 0.5f, ExecuteEvents.dragHandler);
        Assert.That(dust[0].CleanedFraction, Is.EqualTo(partial));
        Send(dust[0], 0.6f, 0.5f, ExecuteEvents.dragHandler);
        Assert.That(dust[0].CleanedFraction, Is.EqualTo(partial * 2f).Within(0.001f));
    }

    [Test]
    public void CancelReleaseAndClose_RequireFreshPress()
    {
        Send(dust[0], 0.2f, 0.5f, ExecuteEvents.pointerDownHandler);
        Send(dust[0], 0.4f, 0.5f, ExecuteEvents.dragHandler);
        float partial = dust[0].CleanedFraction;
        Send(dust[0], 0.4f, 0.5f, ExecuteEvents.pointerUpHandler);
        Send(dust[0], 0.8f, 0.5f, ExecuteEvents.dragHandler);
        Assert.That(dust[0].CleanedFraction, Is.EqualTo(partial));
        Send(dust[0], 0.2f, 0.5f, ExecuteEvents.pointerDownHandler);
        itemUse.CancelUse();
        itemUse.BeginUse(duster);
        Send(dust[0], 0.8f, 0.5f, ExecuteEvents.dragHandler);
        Assert.That(dust[0].CleanedFraction, Is.EqualTo(partial));
        Send(dust[0], 0.2f, 0.5f, ExecuteEvents.pointerDownHandler);
        popup.Hide();
        popup.Show();
        itemUse.BeginUse(duster);
        Send(dust[0], 0.8f, 0.5f, ExecuteEvents.dragHandler);
        Assert.That(dust[0].CleanedFraction, Is.EqualTo(partial));
    }

    [Test]
    public void WrongToolOrNoTool_DoesNotClean()
    {
        itemUse.CancelUse();
        Send(dust[0], 0.2f, 0.5f, ExecuteEvents.pointerDownHandler);
        Send(dust[0], 0.8f, 0.5f, ExecuteEvents.dragHandler);
        fixture.Inventory.AddItem(fixture.Doorknob);
        Assert.That(itemUse.BeginUse(fixture.Doorknob), Is.True);
        Send(dust[0], 0.2f, 0.5f, ExecuteEvents.pointerDownHandler);
        Send(dust[0], 0.8f, 0.5f, ExecuteEvents.dragHandler);
        Assert.That(dust[0].CleanedFraction, Is.Zero);
    }

    [UnityTest]
    public IEnumerator RealRaycastRoutesDustAndBoardDragsToPopup()
    {
        Camera camera = new GameObject("HeightChartRaycastCamera", typeof(Camera)).GetComponent<Camera>();
        RenderTexture texture = new RenderTexture(1920, 1080, 24);
        try
        {
            camera.enabled = false;
            camera.transform.position = new Vector3(0f, 0f, -1000f);
            camera.orthographic = true;
            camera.orthographicSize = 540f;
            camera.farClipPlane = 2000f;
            camera.targetTexture = texture;
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 100f;
            yield return null;
            Canvas.ForceUpdateCanvases();
            camera.Render();
            PointerEventData pointer = PointerAt(dust[0], 0.5f, 0.5f);
            List<RaycastResult> hits = new List<RaycastResult>();
            raycaster.Raycast(pointer, hits);
            Assert.That(hits, Is.Not.Empty);
            Assert.That(hits[0].gameObject.GetComponentInParent<HeightChartDustTarget>(), Is.SameAs(dust[0]));
            Assert.That(ExecuteEvents.GetEventHandler<IPointerDownHandler>(hits[0].gameObject), Is.SameAs(popup.gameObject));
            Assert.That(ExecuteEvents.GetEventHandler<IDragHandler>(hits[0].gameObject), Is.SameAs(popup.gameObject));
            Transform panel = popup.transform.Find("PuzzleFrame/Body/ContentRoot/Panel");
            Assert.That(panel.GetComponent<Image>().raycastTarget, Is.True);
            Assert.That(ExecuteEvents.GetEventHandler<IDragHandler>(panel.gameObject), Is.SameAs(popup.gameObject));
        }
        finally
        {
            camera.targetTexture = null;
            Object.DestroyImmediate(camera.gameObject);
            Object.DestroyImmediate(texture);
        }
    }

    [Test]
    public void Initialize_RestoresCompletedTargetsAndResetsPartialFade()
    {
        Send(dust[0], 0.15f, 0.5f, ExecuteEvents.pointerDownHandler);
        FinishDust(dust[0]);
        Send(dust[1], 0.2f, 0.5f, ExecuteEvents.dragHandler);
        Send(dust[1], 0.5f, 0.5f, ExecuteEvents.dragHandler);
        Assert.That(dust[1].CleanedFraction, Is.GreaterThan(0f));
        popup.InitializePuzzle(controller);
        Assert.That(dust[0].gameObject.activeSelf, Is.False);
        Assert.That(dust[0].CleanedFraction, Is.EqualTo(1f));
        Assert.That(dust[1].gameObject.activeSelf, Is.True);
        Assert.That(dust[1].CleanedFraction, Is.Zero);
        Assert.That(dust[1].GetComponent<Image>().color.a, Is.EqualTo(1f));
    }

    [Test]
    public void RemovingAllSixDustPatches_UsesExistingCompletionFlow()
    {
        Assert.That(dust.Length, Is.EqualTo(6));
        Send(dust[0], 0.15f, 0.5f, ExecuteEvents.pointerDownHandler);
        foreach (HeightChartDustTarget target in dust)
        {
            Send(target, 0.15f, 0.5f, ExecuteEvents.dragHandler);
            FinishDust(target);
            Assert.That(fixture.PuzzleProgress.IsTargetCompleted(controller.PuzzleId, target.ProgressId), Is.True);
        }
        Assert.That(popup.HasDustRemaining, Is.False);
        Assert.That(controller.IsSolved, Is.True);
        Assert.That(fixture.Inventory.HasItem(duster), Is.True);
    }

    private void FinishDust(HeightChartDustTarget target)
    {
        for (int step = 0; step < 20 && target.gameObject.activeSelf; step++)
        {
            Send(target, step % 2 == 0 ? 0.85f : 0.15f, 0.5f, ExecuteEvents.dragHandler);
        }
        Assert.That(target.CleanedFraction, Is.EqualTo(1f));
    }

    private void Send<T>(HeightChartDustTarget target, float x, float y, ExecuteEvents.EventFunction<T> handler) where T : IEventSystemHandler
    {
        ExecuteEvents.Execute(popup.gameObject, PointerAt(target, x, y), handler);
    }

    private PointerEventData PointerAt(HeightChartDustTarget target, float x, float y)
    {
        RectTransform rect = (RectTransform)target.transform;
        Vector2 local = new Vector2(Mathf.Lerp(rect.rect.xMin, rect.rect.xMax, x), Mathf.Lerp(rect.rect.yMin, rect.rect.yMax, y));
        return new PointerEventData(null)
        {
            button = PointerEventData.InputButton.Left,
            pointerId = -1,
            position = RectTransformUtility.WorldToScreenPoint(raycaster.eventCamera, rect.TransformPoint(local)),
            pointerPressRaycast = new RaycastResult { module = raycaster, gameObject = target.gameObject },
            pointerCurrentRaycast = new RaycastResult { module = raycaster, gameObject = target.gameObject }
        };
    }

    private static void Invoke(MonoBehaviour target, string name)
    {
        target.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(target, null);
    }
}
