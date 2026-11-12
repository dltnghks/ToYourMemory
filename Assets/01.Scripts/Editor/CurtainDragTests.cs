using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

[Category("CH1")]
public sealed class CurtainDragTests
{
    private const BindingFlags PrivateInstance = BindingFlags.NonPublic | BindingFlags.Instance;
    private const BindingFlags PrivateStatic = BindingFlags.NonPublic | BindingFlags.Static;
    private readonly Dictionary<FieldInfo, object> savedServices = new Dictionary<FieldInfo, object>();
    private Dictionary<Type, Delegate> subscribers;
    private Dictionary<Type, Delegate> savedSubscribers;
    private Scene preview;
    private GameObject root;
    private RectTransform container;
    private Canvas canvas;
    private UnityEngine.UI.GraphicRaycaster raycaster;
    private Camera camera;
    private EventSystem eventSystem;
    private CurtainPuzzlePopup popup;
    private PuzzleController controller;
    private PuzzleDefinition definition;
    private PuzzleProgressManager progress;
    private InventoryManager inventory;
    private RectTransform area;
    private UnityEngine.UI.Image image;
    private Sprite[] sprites;
    private float closedImageWidth;
    private int completedCount;

    [SetUp]
    public void SetUp()
    {
        Assert.That(EditorApplication.isPlaying, Is.False);
        subscribers = (Dictionary<Type, Delegate>)typeof(EventBus).GetField("Subscribers", PrivateStatic).GetValue(null);
        savedSubscribers = new Dictionary<Type, Delegate>(subscribers);
        subscribers.Clear();
        foreach (FieldInfo field in typeof(GameServices).GetFields(PrivateStatic))
        {
            savedServices.Add(field, field.GetValue(null));
            field.SetValue(null, null);
        }

        preview = EditorSceneManager.NewPreviewScene();
        root = new GameObject("CurtainDragTests", typeof(RectTransform), typeof(Canvas), typeof(UnityEngine.UI.GraphicRaycaster));
        SceneManager.MoveGameObjectToScene(root, preview);
        canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        raycaster = root.GetComponent<UnityEngine.UI.GraphicRaycaster>();

        GameObject containerObject = new GameObject("Container", typeof(RectTransform));
        containerObject.transform.SetParent(root.transform, false);
        container = (RectTransform)containerObject.transform;
        container.sizeDelta = new Vector2(1920f, 1080f);
        GameObject cameraObject = new GameObject("Camera", typeof(Camera));
        SceneManager.MoveGameObjectToScene(cameraObject, preview);
        camera = cameraObject.GetComponent<Camera>();
        camera.orthographic = true;
        camera.orthographicSize = 540f;
        camera.transform.position = new Vector3(0f, 0f, -1000f);
        camera.nearClipPlane = 0.1f;
        camera.farClipPlane = 2000f;
        GameObject eventObject = new GameObject("EventSystem", typeof(EventSystem));
        eventObject.transform.SetParent(root.transform, false);
        eventSystem = eventObject.GetComponent<EventSystem>();

        GameObject servicesObject = new GameObject("Services");
        servicesObject.transform.SetParent(root.transform, false);
        servicesObject.SetActive(false);
        progress = servicesObject.AddComponent<PuzzleProgressManager>();
        inventory = servicesObject.AddComponent<InventoryManager>();
        SetService("puzzleProgress", progress);
        SetService("inventory", inventory);
        definition = Object.Instantiate(AssetDatabase.LoadAssetAtPath<PuzzleDefinition>(
            "Assets/08.ScriptableObjects/Core/ChapterContent/Attic/Puzzle/Attic_Curtains.asset"));
        Assert.That(definition.CompletionTiming, Is.EqualTo(PuzzleCompletionTiming.AfterItemPickup));
        GameObject controllerObject = new GameObject("CurtainController");
        controllerObject.transform.SetParent(root.transform, false);
        controller = controllerObject.AddComponent<PuzzleController>();
        Set(controller, "definition", definition);
        Set(controller, "state", PuzzleState.InProgress);
        EventBus.Subscribe<PuzzleCompletedEvent>(OnPuzzleCompleted);

        GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/04.Prefabs/UI/Popup/Puzzle/CurtainPuzzlePopup.prefab");
        popup = Object.Instantiate(source, container).GetComponent<CurtainPuzzlePopup>();
        Set(popup.GetComponent<UIPresentation>(), "preset", null);
        Invoke(popup, "Awake");
        sprites = (Sprite[])typeof(CurtainPuzzlePopup).GetField("curtainSprites", PrivateInstance).GetValue(popup);
        area = (RectTransform)new SerializedObject(popup).FindProperty("puzzleArea").objectReferenceValue;
        image = (UnityEngine.UI.Image)new SerializedObject(popup).FindProperty("curtainImage").objectReferenceValue;
        Assert.That(sprites, Has.Length.EqualTo(6));
        Assert.That(area, Is.Not.Null);
        Assert.That(image, Is.Not.Null);
        popup.InitializePuzzle(controller);
        popup.Show();
        Canvas.ForceUpdateCanvases();
        closedImageWidth = image.rectTransform.rect.width;
    }

    [TearDown]
    public void TearDown()
    {
        try
        {
            if (popup != null)
            {
                Set(popup, "curtainSprites", null);
            }
            if (root != null)
            {
                Object.DestroyImmediate(root);
            }
            if (camera != null) { Object.DestroyImmediate(camera.gameObject); }
            if (sprites != null)
            {
                foreach (Sprite sprite in sprites)
                {
                    if (sprite != null) { Object.DestroyImmediate(sprite); }
                }
            }
            if (definition != null) { Object.DestroyImmediate(definition); }
            if (preview.IsValid()) { EditorSceneManager.ClosePreviewScene(preview); }
        }
        finally
        {
            subscribers.Clear();
            foreach (KeyValuePair<Type, Delegate> pair in savedSubscribers) { subscribers.Add(pair.Key, pair.Value); }
            foreach (KeyValuePair<FieldInfo, object> pair in savedServices) { pair.Key.SetValue(null, pair.Value); }
            savedServices.Clear();
        }
    }

    [TestCase(0.5f, false)]
    [TestCase(1f, false)]
    [TestCase(2f, false)]
    [TestCase(1f, true)]
    public void LocalDrag_IsIndependentOfCanvasScaleAndCamera(float scale, bool cameraCanvas)
    {
        ConfigureCanvas(scale, cameraCanvas);
        float span = GetDrawSpan();
        Assert.That(span, Is.EqualTo(629f).Within(0.1f));
        Vector2 start = new Vector2(-80f, -50f);
        Rect initialRect = image.rectTransform.rect;
        float initialLeft = area.InverseTransformPoint(image.rectTransform.TransformPoint(new Vector3(initialRect.xMin, 0f, 0f))).x;
        float initialRight = area.InverseTransformPoint(image.rectTransform.TransformPoint(new Vector3(initialRect.xMax, 0f, 0f))).x;
        float initialHeight = initialRect.height;
        PointerEventData pointer = PointerAt(start);
        Assert.That(pointer.pressEventCamera, Is.SameAs(cameraCanvas ? camera : null));
        popup.OnBeginDrag(pointer);
        popup.OnDrag(pointer);
        Assert.That(OpenProgress, Is.Zero.Within(0.0001f), "A stationary first drag must not jump.");

        pointer.position = ScreenPoint(start + Vector2.right * (span * 0.5f));
        popup.OnDrag(pointer);
        Assert.That(OpenProgress, Is.EqualTo(0.5f).Within(0.001f));
        Assert.That(FrameIndex, Is.EqualTo(3), "Frame selection follows the nearest visible curtain edge.");
        Rect draggedRect = image.rectTransform.rect;
        float draggedLeft = area.InverseTransformPoint(image.rectTransform.TransformPoint(new Vector3(draggedRect.xMin, 0f, 0f))).x;
        float draggedRight = area.InverseTransformPoint(image.rectTransform.TransformPoint(new Vector3(draggedRect.xMax, 0f, 0f))).x;
        Assert.That(draggedLeft, Is.EqualTo(initialLeft + span * 0.5f).Within(0.1f));
        Assert.That(draggedRight, Is.EqualTo(initialRight).Within(0.1f));
        Assert.That(draggedRect.height, Is.EqualTo(initialHeight).Within(0.1f));
        Assert.That(controller.State, Is.EqualTo(PuzzleState.InProgress));
    }

    [Test]
    public void ResizedCurtain_UsesItsDisplayedHeightForDragSpan()
    {
        ConfigureCanvas(1f, false);
        RectTransform curtainRect = image.rectTransform;
        curtainRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 305f);
        Canvas.ForceUpdateCanvases();
        float span = GetDrawSpan();
        Assert.That(span, Is.EqualTo(314.5f).Within(0.1f));
        Vector2 start = Vector2.zero;
        PointerEventData pointer = PointerAt(start);
        popup.OnBeginDrag(pointer);
        pointer.position = ScreenPoint(start + Vector2.right * (span * 0.5f));
        popup.OnDrag(pointer);
        Assert.That(OpenProgress, Is.EqualTo(0.5f).Within(0.001f));
        Assert.That(FrameIndex, Is.EqualTo(3));
    }

    [Test]
    public void ReleaseAndReverseDrag_KeepOffsetAndClampAtZero()
    {
        ConfigureCanvas(1f, false);
        float span = GetDrawSpan();
        Vector2 start = new Vector2(-120f, -90f);
        PointerEventData pointer = PointerAt(start);
        popup.OnBeginDrag(pointer);
        pointer.position = ScreenPoint(start + Vector2.right * (span * 0.4f));
        popup.OnDrag(pointer);
        popup.OnEndDrag(pointer);
        Assert.That(OpenProgress, Is.EqualTo(0.4f).Within(0.001f));

        Vector2 next = new Vector2(35f, 45f);
        pointer = PointerAt(next);
        popup.OnBeginDrag(pointer);
        popup.OnDrag(pointer);
        Assert.That(OpenProgress, Is.EqualTo(0.4f).Within(0.001f));
        pointer.position = ScreenPoint(next + Vector2.left * (span * 0.6f));
        popup.OnDrag(pointer);
        Assert.That(OpenProgress, Is.Zero.Within(0.0001f));
        Assert.That(FrameIndex, Is.Zero);
    }

    [Test]
    public void LastFrame_WaitsForSolveAndReopensForPickup()
    {
        ConfigureCanvas(1f, false);
        float span = GetDrawSpan();
        Vector2 start = Vector2.zero;
        PointerEventData pointer = PointerAt(start);
        popup.OnBeginDrag(pointer);
        pointer.position = ScreenPoint(start + Vector2.right * (span * 0.9f));
        popup.OnDrag(pointer);
        Assert.That(OpenProgress, Is.EqualTo(0.9f).Within(0.001f));
        Assert.That(FrameIndex, Is.EqualTo(4));
        Assert.That(controller.State, Is.EqualTo(PuzzleState.InProgress));
        Assert.That(completedCount, Is.Zero);

        pointer.position = ScreenPoint(start + Vector2.right * (span * 0.96f));
        popup.OnDrag(pointer);
        Assert.That(OpenProgress, Is.EqualTo(1f));
        Assert.That(FrameIndex, Is.EqualTo(5));
        Assert.That(controller.State, Is.EqualTo(PuzzleState.Solved));
        Assert.That(completedCount, Is.Zero, "Curtain completion still waits for its item pickup.");
        popup.Hide();
        popup.InitializePuzzle(controller);
        Assert.That(OpenProgress, Is.EqualTo(1f));
        Assert.That(FrameIndex, Is.EqualTo(5));
    }

    [Test]
    public void InvalidBeginEndHideAndReinitialize_CancelDragAndResetPartialProgress()
    {
        ConfigureCanvas(1f, false);
        Set(popup, "requireLowerLeftStart", true);
        Vector2 invalidStart = new Vector2(area.rect.xMax - 5f, area.rect.yMax - 5f);
        PointerEventData pointer = PointerAt(invalidStart);
        popup.OnBeginDrag(pointer);
        pointer.position = ScreenPoint(invalidStart + Vector2.right * 400f);
        popup.OnDrag(pointer);
        Assert.That(OpenProgress, Is.Zero.Within(0.0001f));

        Set(popup, "requireLowerLeftStart", false);
        Vector2 start = Vector2.zero;
        pointer = PointerAt(start);
        popup.OnBeginDrag(pointer);
        pointer.position = ScreenPoint(start + Vector2.right * (GetDrawSpan() * 0.3f));
        popup.OnDrag(pointer);
        popup.OnEndDrag(pointer);
        pointer.position = ScreenPoint(start + Vector2.right * (GetDrawSpan() * 0.8f));
        popup.OnDrag(pointer);
        Assert.That(OpenProgress, Is.EqualTo(0.3f).Within(0.001f));

        popup.OnBeginDrag(pointer);
        popup.Hide();
        popup.OnDrag(pointer);
        Assert.That(OpenProgress, Is.EqualTo(0.3f).Within(0.001f));
        popup.InitializePuzzle(controller);
        Assert.That(OpenProgress, Is.Zero.Within(0.0001f));
        Assert.That(FrameIndex, Is.Zero);
    }

    private float OpenProgress => (float)typeof(CurtainPuzzlePopup).GetField("openProgress", PrivateInstance).GetValue(popup);
    private int FrameIndex => Array.IndexOf(sprites, image.sprite);

    private void ConfigureCanvas(float scale, bool cameraCanvas)
    {
        canvas.renderMode = cameraCanvas ? RenderMode.ScreenSpaceCamera : RenderMode.ScreenSpaceOverlay;
        canvas.worldCamera = cameraCanvas ? camera : null;
        canvas.planeDistance = 100f;
        container.localScale = Vector3.one * scale;
        Canvas.ForceUpdateCanvases();
    }

    private float GetDrawSpan()
    {
        Rect rect = image.rectTransform.rect;
        float firstWidth = Mathf.Min(closedImageWidth, rect.height * sprites[0].rect.width / sprites[0].rect.height);
        float lastWidth = Mathf.Min(closedImageWidth, rect.height * sprites[5].rect.width / sprites[5].rect.height);
        Vector3 first = image.rectTransform.TransformPoint(new Vector3(rect.xMax - firstWidth, 0f, 0f));
        Vector3 last = image.rectTransform.TransformPoint(new Vector3(rect.xMax - lastWidth, 0f, 0f));
        return area.InverseTransformPoint(last).x - area.InverseTransformPoint(first).x;
    }

    private PointerEventData PointerAt(Vector2 localPoint)
    {
        return new PointerEventData(eventSystem)
        {
            position = ScreenPoint(localPoint),
            button = PointerEventData.InputButton.Left,
            pointerPressRaycast = new RaycastResult { module = raycaster }
        };
    }

    private Vector2 ScreenPoint(Vector2 localPoint)
    {
        return RectTransformUtility.WorldToScreenPoint(canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : camera,
            area.TransformPoint(localPoint));
    }

    private void OnPuzzleCompleted(PuzzleCompletedEvent eventData)
    {
        if (eventData.Puzzle == controller) { completedCount++; }
    }

    private static void SetService(string name, Component value)
    {
        typeof(GameServices).GetField(name, PrivateStatic).SetValue(null, value);
    }

    private static void Set(object target, string field, object value)
    {
        target.GetType().GetField(field, PrivateInstance).SetValue(target, value);
    }

    private static object Invoke(object target, string method, params object[] arguments)
    {
        return target.GetType().GetMethod(method, PrivateInstance).Invoke(target, arguments);
    }
}
