using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class ScrollRectRowSnapTests
{
    private GameObject canvasObject;
    private ScrollRect scrollRect;
    private ScrollRectRowSnap rowSnap;

    [SetUp]
    public void SetUp()
    {
        canvasObject = new GameObject("InventoryScrollTestCanvas", typeof(RectTransform), typeof(Canvas));
        canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/UI/Popup/UIInventory/InventoryPopup.prefab");
        GameObject root = Object.Instantiate(prefab, canvasObject.transform);
        SerializedObject presentation = new SerializedObject(root.GetComponent<UIPresentation>());
        presentation.FindProperty("preset").objectReferenceValue = null;
        presentation.ApplyModifiedPropertiesWithoutUndo();
        root.GetComponent<InventoryPopup>().Show();
        scrollRect = root.GetComponentInChildren<ScrollRect>();
        rowSnap = scrollRect.GetComponent<ScrollRectRowSnap>();
        SerializedObject snapSettings = new SerializedObject(rowSnap);
        snapSettings.FindProperty("snapDuration").floatValue = 0f;
        snapSettings.ApplyModifiedPropertiesWithoutUndo();
        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(scrollRect.content);
        typeof(ScrollRect).GetMethod("OnEnable", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(scrollRect, null);
        typeof(ScrollRectRowSnap).GetMethod("OnEnable", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(rowSnap, null);
        scrollRect.Rebuild(CanvasUpdate.PostLayout);
        rowSnap.RefreshLayout();
        scrollRect.verticalScrollbar.value = 1f;
        scrollRect.verticalNormalizedPosition = 1f;
        Canvas.ForceUpdateCanvases();
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(canvasObject);
    }

    [Test]
    public void Scrollbar_ShortDragMovesAndHoldingDoesNotSnapBack()
    {
        PointerEventData drag = BeginScrollbarDrag();
        GameObject handler = ExecuteEvents.GetEventHandler<IDragHandler>(scrollRect.verticalScrollbar.handleRect.gameObject);
        drag.position = drag.pressPosition + Vector2.down * 30f;
        ExecuteEvents.Execute(handler, drag, ExecuteEvents.dragHandler);
        float draggedPosition = scrollRect.content.anchoredPosition.y;
        Assert.That(draggedPosition, Is.GreaterThan(0f), "Short drags must move before the nearest-row threshold.");
        Assert.That(draggedPosition, Is.LessThan(RowHeight()));

        typeof(ScrollRect).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(scrollRect, null);
        typeof(ScrollRectRowSnap).GetField("lastScrollChangedTime", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(rowSnap, Time.unscaledTime - 1f);
        typeof(ScrollRectRowSnap).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(rowSnap, null);
        Assert.That(scrollRect.content.anchoredPosition.y, Is.EqualTo(draggedPosition).Within(0.01f), "Holding the handle must not trigger row snapping.");

        ExecuteEvents.Execute(handler, drag, ExecuteEvents.endDragHandler);
        Assert.That(scrollRect.content.anchoredPosition.y, Is.EqualTo(0f).Within(0.01f));
    }

    [Test]
    public void Scrollbar_ReleaseSnapsToNextRowAndKeepsNativeHandleSize()
    {
        Scrollbar scrollbar = scrollRect.verticalScrollbar;
        float originalHandleHeight = scrollbar.handleRect.rect.height;
        PointerEventData drag = BeginScrollbarDrag();
        GameObject handler = ExecuteEvents.GetEventHandler<IDragHandler>(scrollbar.handleRect.gameObject);
        drag.position = drag.pressPosition + Vector2.down * 70f;
        ExecuteEvents.Execute(handler, drag, ExecuteEvents.dragHandler);
        ExecuteEvents.Execute(handler, drag, ExecuteEvents.endDragHandler);
        Assert.That(scrollRect.content.anchoredPosition.y, Is.EqualTo(RowHeight()).Within(0.01f));
        Canvas.ForceUpdateCanvases();
        Assert.That(scrollbar.handleRect.rect.height, Is.EqualTo(originalHandleHeight).Within(0.01f));
    }

    [Test]
    public void Wheel_MovesOneRowAtATimeAndReturnsToTop()
    {
        GameObject slot = scrollRect.content.GetChild(0).gameObject;
        PointerEventData wheel = new PointerEventData(null) { scrollDelta = Vector2.down };
        ExecuteEvents.ExecuteHierarchy(slot, wheel, ExecuteEvents.scrollHandler);
        Assert.That(scrollRect.content.anchoredPosition.y, Is.EqualTo(RowHeight()).Within(0.01f));
        ExecuteEvents.ExecuteHierarchy(slot, wheel, ExecuteEvents.scrollHandler);
        Assert.That(scrollRect.content.anchoredPosition.y, Is.EqualTo(RowHeight() * 2f).Within(0.01f));
        wheel.scrollDelta = Vector2.up;
        ExecuteEvents.ExecuteHierarchy(slot, wheel, ExecuteEvents.scrollHandler);
        ExecuteEvents.ExecuteHierarchy(slot, wheel, ExecuteEvents.scrollHandler);
        Assert.That(scrollRect.content.anchoredPosition.y, Is.EqualTo(0f).Within(0.01f));
    }

    private PointerEventData BeginScrollbarDrag()
    {
        Scrollbar scrollbar = scrollRect.verticalScrollbar;
        Vector2 point = RectTransformUtility.WorldToScreenPoint(null, scrollbar.handleRect.TransformPoint(scrollbar.handleRect.rect.center));
        PointerEventData drag = new PointerEventData(null)
        {
            position = point,
            pressPosition = point,
            button = PointerEventData.InputButton.Left,
            pointerPressRaycast = new RaycastResult { gameObject = scrollbar.handleRect.gameObject, screenPosition = point }
        };
        GameObject handler = ExecuteEvents.GetEventHandler<IDragHandler>(scrollbar.handleRect.gameObject);
        ExecuteEvents.Execute(handler, drag, ExecuteEvents.beginDragHandler);
        return drag;
    }

    private float RowHeight()
    {
        GridLayoutGroup grid = scrollRect.content.GetComponent<GridLayoutGroup>();
        return grid.cellSize.y + grid.spacing.y;
    }
}
