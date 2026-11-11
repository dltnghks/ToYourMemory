using System.Collections.Generic;
using System.Linq;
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
    private InventoryPopup inventory;
    private GameObject audioObject;
    private AudioManager audio;
    private readonly List<Object> audioAssets = new List<Object>();
    private readonly Dictionary<SoundId, AudioClip> clips = new Dictionary<SoundId, AudioClip>();
    private object previousAudio;

    [SetUp]
    public void SetUp()
    {
        FieldInfo service = typeof(GameServices).GetField("audio", BindingFlags.Static | BindingFlags.NonPublic);
        previousAudio = service.GetValue(null);
        audioObject = new GameObject("InventoryScrollAudioTest");
        audioObject.SetActive(false);
        audio = audioObject.AddComponent<AudioManager>();
        List<SoundDefinition> definitions = new List<SoundDefinition>();
        foreach (SoundId id in new[] { SoundId.UiSliderIncrease, SoundId.UiSliderDecrease })
        {
            AudioClip clip = AudioClip.Create(id.ToString(), 24000, 1, 24000, false);
            SoundDefinition definition = ScriptableObject.CreateInstance<SoundDefinition>();
            SetField(definition, "soundId", id);
            SetField(definition, "clips", new[] { clip });
            definitions.Add(definition);
            clips.Add(id, clip);
            audioAssets.Add(definition);
            audioAssets.Add(clip);
        }
        SetField(audio, "resourcesDefinitionPath", string.Empty);
        SetField(audio, "soundDefinitions", definitions);
        Invoke(audio, "Awake");
        audioObject.SetActive(true);
        service.SetValue(null, audio);
        canvasObject = new GameObject("InventoryScrollTestCanvas", typeof(RectTransform), typeof(Canvas));
        canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/UI/Popup/UIInventory/InventoryPopup.prefab");
        GameObject root = Object.Instantiate(prefab, canvasObject.transform);
        SerializedObject presentation = new SerializedObject(root.GetComponent<UIPresentation>());
        presentation.FindProperty("preset").objectReferenceValue = null;
        presentation.ApplyModifiedPropertiesWithoutUndo();
        inventory = root.GetComponent<InventoryPopup>();
        inventory.Show();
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
        if (audio != null)
        {
            Invoke(audio, "OnDisable");
        }
        Object.DestroyImmediate(audioObject);
        foreach (Object asset in audioAssets)
        {
            Object.DestroyImmediate(asset);
        }
        audioAssets.Clear();
        clips.Clear();
        typeof(GameServices).GetField("audio", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, previousAudio);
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

    [Test]
    public void Wheel_OneRowDownAndUpPlaysDirectionalSounds()
    {
        AssertSounds(0, 0);
        Wheel(Vector2.down);
        Assert.That(scrollRect.content.anchoredPosition.y, Is.EqualTo(RowHeight()).Within(0.01f));
        AssertSounds(0, 1);
        Wheel(Vector2.up);
        Assert.That(scrollRect.content.anchoredPosition.y, Is.EqualTo(0f).Within(0.01f));
        AssertSounds(1, 1);
    }

    [Test]
    public void Wheel_AtEitherBoundaryIsSilent()
    {
        Wheel(Vector2.up);
        Assert.That(scrollRect.content.anchoredPosition.y, Is.EqualTo(0f).Within(0.01f));
        AssertSounds(0, 0);
        scrollRect.verticalNormalizedPosition = 0f;
        rowSnap.RefreshLayout();
        float bottom = scrollRect.content.anchoredPosition.y;
        Assert.That(bottom, Is.GreaterThan(0f));
        Wheel(Vector2.down);
        Assert.That(scrollRect.content.anchoredPosition.y, Is.EqualTo(bottom).Within(0.01f));
        AssertSounds(0, 0);
    }

    [Test]
    public void Scrollbar_DragCrossesRowOnceAndReleaseDoesNotRepeatSound()
    {
        PointerEventData drag = BeginScrollbarDrag();
        GameObject handler = ExecuteEvents.GetEventHandler<IDragHandler>(scrollRect.verticalScrollbar.handleRect.gameObject);
        drag.position = drag.pressPosition + Vector2.down * 70f;
        ExecuteEvents.Execute(handler, drag, ExecuteEvents.dragHandler);
        PublishScrollChange();
        Assert.That(scrollRect.content.anchoredPosition.y, Is.GreaterThan(RowHeight() * 0.5f));
        AssertSounds(0, 1);
        PublishScrollChange();
        ExecuteEvents.Execute(handler, drag, ExecuteEvents.endDragHandler);
        PublishScrollChange();
        Assert.That(scrollRect.content.anchoredPosition.y, Is.EqualTo(RowHeight()).Within(0.01f));
        AssertSounds(0, 1);
    }

    [Test]
    public void Scrollbar_TrackPointerChangesRowAndReleaseDoesNotRepeatSound()
    {
        Scrollbar scrollbar = scrollRect.verticalScrollbar;
        PointerEventData pointer = new PointerEventData(null) { button = PointerEventData.InputButton.Left };
        ExecuteEvents.Execute(scrollbar.gameObject, pointer, ExecuteEvents.pointerDownHandler);
        scrollRect.verticalNormalizedPosition = 1f - RowHeight() / MaximumScroll();
        PublishScrollChange();
        Assert.That(scrollRect.content.anchoredPosition.y, Is.EqualTo(RowHeight()).Within(0.01f));
        AssertSounds(0, 1);
        ExecuteEvents.Execute(scrollbar.gameObject, pointer, ExecuteEvents.pointerUpHandler);
        PublishScrollChange();
        AssertSounds(0, 1);
    }

    [Test]
    public void ContentDrag_ChangesRowWithDownSound()
    {
        Vector2 point = RectTransformUtility.WorldToScreenPoint(null, scrollRect.viewport.TransformPoint(scrollRect.viewport.rect.center));
        PointerEventData drag = new PointerEventData(null)
        {
            button = PointerEventData.InputButton.Left,
            position = point,
            pressPosition = point,
            pointerPressRaycast = new RaycastResult { gameObject = scrollRect.gameObject, screenPosition = point }
        };
        ExecuteEvents.Execute(scrollRect.gameObject, drag, ExecuteEvents.initializePotentialDrag);
        ExecuteEvents.Execute(scrollRect.gameObject, drag, ExecuteEvents.beginDragHandler);
        drag.position = point + Vector2.up * RowHeight();
        ExecuteEvents.Execute(scrollRect.gameObject, drag, ExecuteEvents.dragHandler);
        PublishScrollChange();
        Assert.That(scrollRect.content.anchoredPosition.y, Is.GreaterThan(RowHeight() * 0.5f));
        AssertSounds(0, 1);
        ExecuteEvents.Execute(scrollRect.gameObject, drag, ExecuteEvents.endDragHandler);
        PublishScrollChange();
        AssertSounds(0, 1);
    }

    [Test]
    public void WheelDuringPartialContentDrag_ReturnsToSameRowWithoutSound()
    {
        Vector2 point = RectTransformUtility.WorldToScreenPoint(null, scrollRect.viewport.TransformPoint(scrollRect.viewport.rect.center));
        PointerEventData drag = new PointerEventData(null)
        {
            button = PointerEventData.InputButton.Left,
            position = point,
            pressPosition = point,
            pointerPressRaycast = new RaycastResult { gameObject = scrollRect.gameObject, screenPosition = point }
        };
        ExecuteEvents.Execute(scrollRect.gameObject, drag, ExecuteEvents.initializePotentialDrag);
        ExecuteEvents.Execute(scrollRect.gameObject, drag, ExecuteEvents.beginDragHandler);
        drag.position = point + Vector2.up * (RowHeight() * 0.2f);
        ExecuteEvents.Execute(scrollRect.gameObject, drag, ExecuteEvents.dragHandler);
        PublishScrollChange();
        Assert.That(scrollRect.content.anchoredPosition.y, Is.EqualTo(RowHeight() * 0.2f).Within(0.01f));
        AssertSounds(0, 0);

        Wheel(Vector2.up);
        Assert.That(scrollRect.content.anchoredPosition.y, Is.EqualTo(0f).Within(0.01f));
        AssertSounds(0, 0);
        ExecuteEvents.Execute(scrollRect.gameObject, drag, ExecuteEvents.endDragHandler);
        PublishScrollChange();
        AssertSounds(0, 0);
    }

    [Test]
    public void RefreshAndReopen_DoNotPlayScrollSounds()
    {
        AssertSounds(0, 0);
        scrollRect.verticalNormalizedPosition = 0f;
        rowSnap.RefreshLayout();
        PublishScrollChange();
        inventory.Hide();
        inventory.Show();
        rowSnap.RefreshLayout();
        PublishScrollChange();
        AssertSounds(0, 0);
    }

    [Test]
    public void UnconfiguredSounds_WheelMovementIsSilent()
    {
        rowSnap.ConfigureScrollSounds(SoundId.None, SoundId.None);
        Wheel(Vector2.down);
        Assert.That(scrollRect.content.anchoredPosition.y, Is.EqualTo(RowHeight()).Within(0.01f));
        AssertSounds(0, 0);
    }

    private void Wheel(Vector2 delta)
    {
        PointerEventData wheel = new PointerEventData(null) { scrollDelta = delta };
        ExecuteEvents.ExecuteHierarchy(scrollRect.content.GetChild(0).gameObject, wheel, ExecuteEvents.scrollHandler);
        PublishScrollChange();
    }

    private void PublishScrollChange()
    {
        typeof(ScrollRect).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(scrollRect, null);
    }

    private float MaximumScroll()
    {
        return scrollRect.content.rect.height - scrollRect.viewport.rect.height;
    }

    private void AssertSounds(int up, int down)
    {
        AudioSource[] sources = audioObject.GetComponentsInChildren<AudioSource>(true);
        Assert.That(sources.Count(source => source.clip == clips[SoundId.UiSliderIncrease]), Is.EqualTo(up), "up sound");
        Assert.That(sources.Count(source => source.clip == clips[SoundId.UiSliderDecrease]), Is.EqualTo(down), "down sound");
    }

    private static void SetField(object target, string name, object value)
    {
        FieldInfo field = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.That(field, Is.Not.Null, name);
        field.SetValue(target, value);
    }

    private static void Invoke(object target, string name)
    {
        target.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, null);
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
