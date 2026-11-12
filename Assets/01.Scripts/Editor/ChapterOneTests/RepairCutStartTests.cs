using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

[Category("CH1")]
public sealed class RepairCutStartTests
{
    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
    private RepairSewingTests fixture;
    private ChapterOneFlowTestFixture flow;
    private RepairPuzzlePopup popup;
    private PuzzleController controller;
    private PuzzleItemUseController itemUse;
    private ItemDefinition sewingKit;
    private RepairCutTarget cut;
    private RectTransform board;
    private GameObject garment;

    [SetUp]
    public void SetUp()
    {
        fixture = new RepairSewingTests();
        fixture.SetUp();
        flow = Get<ChapterOneFlowTestFixture>(fixture, "fixture");
        popup = Get<RepairPuzzlePopup>(fixture, "popup");
        controller = Get<PuzzleController>(fixture, "controller");
        itemUse = Get<PuzzleItemUseController>(fixture, "itemUse");
        sewingKit = Get<ItemDefinition>(fixture, "sewingKit");
        RepairSewTarget[] targets = Get<RepairSewTarget[]>(fixture, "targets");
        cut = targets[0].CutTarget;
        board = (RectTransform)new SerializedObject(popup).FindProperty("boardRect").objectReferenceValue;
        garment = ((Image)new SerializedObject(targets[0]).FindProperty("garmentImage").objectReferenceValue).gameObject;
        Invoke(fixture, "PlaceAllFabrics", false);
        Assert.That(cut.HasPlacedFabric, Is.True);
    }

    [TearDown]
    public void TearDown()
    {
        fixture?.TearDown();
    }

    [Test]
    public void BoardPressDraggedOntoLine_BeginsCutting()
    {
        PointerEventData boardPress = BoardPointer(board.gameObject);
        ExecuteEvents.Execute(popup.gameObject, boardPress, ExecuteEvents.pointerDownHandler);

        PointerEventData line = PointerAt(LinePoint(), garment);
        ExecuteEvents.Execute(popup.gameObject, line, ExecuteEvents.dragHandler);

        Assert.That(IsDragging(), Is.True, "A press that started on the board must acquire the line when dragged over it.");
        Assert.That(MousePathCount(), Is.GreaterThan(0));
        ExecuteEvents.Execute(popup.gameObject, line, ExecuteEvents.pointerUpHandler);
    }

    [Test]
    public void PressOutsideLineOnGarment_DoesNotFailAndCanEnterLineWhileHeld()
    {
        PointerEventData outside = PointerAt(FindPointAtDistance(2.1f, 5f), garment);
        cut.OnPointerDown(outside);
        Assert.That(IsDragging(), Is.False);
        Assert.That(MousePathCount(), Is.Zero);
        Assert.That(flow.PuzzleProgress.IsCutCompleted(controller.PuzzleId, cut.ProgressId), Is.False);

        PointerEventData line = PointerAt(LinePoint(), garment);
        cut.OnDrag(line);
        Assert.That(IsDragging(), Is.True);
        Assert.That(MousePathCount(), Is.GreaterThan(0));
        cut.OnPointerUp(line);
    }

    [Test]
    public void ExpandedStartMargin_WaitsForLineAndReleasingThereDoesNotRecordCut()
    {
        Vector2 point = FindPointAtDistance(1.2f, 1.45f);
        PointerEventData margin = PointerAt(point, garment);
        List<string> failures = new List<string>();
        Application.LogCallback capture = (message, stack, type) =>
        {
            if (message.Contains("[RepairPuzzlePopup] Cut failed.")) { failures.Add(message); }
        };
        Application.logMessageReceived += capture;
        try
        {
            cut.OnPointerDown(margin);
            Assert.That(IsDragging(), Is.True, "The start tolerance must exceed the tracing tolerance.");
            Assert.That(MousePathCount(), Is.Zero, "No path is drawn or advanced before reaching the tracing tolerance.");
            cut.OnPointerUp(margin);
            Assert.That(IsDragging(), Is.False);
            Assert.That(MousePathCount(), Is.Zero);
            Assert.That(failures, Is.Empty, "Releasing before the line must not trigger the failure path or sound.");
            Assert.That(flow.PuzzleProgress.IsCutCompleted(controller.PuzzleId, cut.ProgressId), Is.False);
        }
        finally
        {
            Application.logMessageReceived -= capture;
        }

        cut.OnPointerDown(margin);
        Assert.That(IsDragging(), Is.True);
        PointerEventData line = PointerAt(NearestPointOnPath(point), garment);
        cut.OnDrag(line);
        Assert.That(MousePathCount(), Is.GreaterThan(0));
        cut.OnPointerUp(line);
    }

    [Test]
    public void TracingDeviation_FailsAndCannotRestartUntilTheNextPress()
    {
        PointerEventData line = PointerAt(LinePoint(), garment);
        cut.OnPointerDown(line);
        Assert.That(IsDragging(), Is.True);

        cut.OnDrag(PointerAt(FindPointAtDistance(2.1f, 5f), garment));
        Assert.That(IsDragging(), Is.False);
        cut.OnDrag(line);
        Assert.That(IsDragging(), Is.False, "The failed press must not re-arm when it crosses the line again.");
        cut.OnPointerUp(line);
        cut.OnPointerDown(line);
        Assert.That(IsDragging(), Is.True, "A fresh press can retry the cut.");
        cut.OnPointerUp(line);
    }

    [Test]
    public void TopmostBlocker_PreventsAcquiringGarmentUntilItIsUncovered()
    {
        GameObject blocker = new GameObject("CutStartBlocker");
        try
        {
            ExecuteEvents.Execute(popup.gameObject, BoardPointer(board.gameObject), ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(popup.gameObject, PointerAt(LinePoint(), blocker), ExecuteEvents.dragHandler);
            Assert.That(IsDragging(), Is.False);

            PointerEventData line = PointerAt(LinePoint(), garment);
            ExecuteEvents.Execute(popup.gameObject, line, ExecuteEvents.dragHandler);
            Assert.That(IsDragging(), Is.True);
            ExecuteEvents.Execute(popup.gameObject, line, ExecuteEvents.pointerUpHandler);
        }
        finally
        {
            Object.DestroyImmediate(blocker);
        }
    }

    [Test]
    public void WrongToolAndRightButton_CannotStartCutting()
    {
        flow.Inventory.AddItem(flow.Doorknob);
        Assert.That(itemUse.BeginUse(flow.Doorknob), Is.True);
        PointerEventData line = PointerAt(LinePoint(), garment);
        cut.OnPointerDown(line);
        cut.OnDrag(line);
        Assert.That(IsDragging(), Is.False);
        cut.OnPointerUp(line);

        Assert.That(itemUse.BeginUse(sewingKit), Is.True);
        line.button = PointerEventData.InputButton.Right;
        cut.OnPointerDown(line);
        cut.OnDrag(line);
        Assert.That(IsDragging(), Is.False);
        cut.OnPointerUp(line);
    }

    [Test]
    public void PressOnOtherUi_DoesNotArmCutEvenWhenDraggedOntoLine()
    {
        GameObject button = new GameObject("OtherUiButton", typeof(RectTransform), typeof(Image), typeof(Button));
        button.transform.SetParent(board, false);
        try
        {
            ExecuteEvents.Execute(popup.gameObject, BoardPointer(button), ExecuteEvents.pointerDownHandler);
            PointerEventData line = PointerAt(LinePoint(), garment);
            ExecuteEvents.Execute(popup.gameObject, line, ExecuteEvents.dragHandler);
            Assert.That(IsDragging(), Is.False);
            ExecuteEvents.Execute(popup.gameObject, line, ExecuteEvents.pointerUpHandler);
        }
        finally
        {
            Object.DestroyImmediate(button);
        }
    }

    [Test]
    public void SelectionChangedDuringCut_CancelsItAndRequiresNewPress()
    {
        PointerEventData line = PointerAt(LinePoint(), garment);
        cut.OnPointerDown(line);
        Assert.That(IsDragging(), Is.True);
        itemUse.CancelUse();
        Assert.That(IsDragging(), Is.False);

        Assert.That(itemUse.BeginUse(sewingKit), Is.True);
        cut.OnDrag(line);
        Assert.That(IsDragging(), Is.False);
        cut.OnPointerUp(line);
        cut.OnPointerDown(line);
        Assert.That(IsDragging(), Is.True);
        cut.OnPointerUp(line);
    }

    [Test]
    public void DisabledPopup_ClearsHeldCutAndDoesNotRestoreItOnReenable()
    {
        PointerEventData line = PointerAt(LinePoint(), garment);
        cut.OnPointerDown(line);
        Assert.That(IsDragging(), Is.True);

        popup.gameObject.SetActive(false);
        // The Edit Mode fixture invokes MonoBehaviour lifecycle callbacks explicitly.
        Invoke(popup, "OnDisable");
        Assert.That(IsDragging(), Is.False);
        popup.gameObject.SetActive(true);
        Assert.That(itemUse.BeginUse(sewingKit), Is.True);
        cut.OnDrag(line);
        Assert.That(IsDragging(), Is.False);
    }

    [Test]
    public void DisabledPopupComponent_ClearsHeldCutAndRequiresNewPress()
    {
        PointerEventData line = PointerAt(LinePoint(), garment);
        cut.OnPointerDown(line);
        Assert.That(IsDragging(), Is.True);

        popup.enabled = false;
        Invoke(popup, "OnDisable");
        Assert.That(IsDragging(), Is.False);
        popup.enabled = true;
        cut.OnDrag(line);
        Assert.That(IsDragging(), Is.False);
        cut.OnPointerUp(line);
        cut.OnPointerDown(line);
        Assert.That(IsDragging(), Is.True);
        cut.OnPointerUp(line);
    }

    private PointerEventData BoardPointer(GameObject hit)
    {
        return new PointerEventData(null)
        {
            button = PointerEventData.InputButton.Left,
            pointerId = -1,
            position = RectTransformUtility.WorldToScreenPoint(null, board.TransformPoint(board.rect.center)),
            pointerCurrentRaycast = new RaycastResult { gameObject = hit }
        };
    }

    private PointerEventData PointerAt(Vector2 normalized, GameObject hit)
    {
        RectTransform rect = (RectTransform)cut.transform;
        Vector2 local = new Vector2(Mathf.Lerp(rect.rect.xMin, rect.rect.xMax, normalized.x), Mathf.Lerp(rect.rect.yMin, rect.rect.yMax, normalized.y));
        return new PointerEventData(null)
        {
            button = PointerEventData.InputButton.Left,
            pointerId = -1,
            position = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(local)),
            pointerCurrentRaycast = new RaycastResult { gameObject = hit }
        };
    }

    private Vector2 LinePoint()
    {
        Vector2[] path = Path();
        return Vector2.Lerp(path[0], path[1], 0.1f);
    }

    private Vector2 FindPointAtDistance(float minimumRatio, float maximumRatio)
    {
        float tolerance = new SerializedObject(cut).FindProperty("segmentTolerance").floatValue;
        Vector2[] path = Path();
        for (int y = 1; y < 100; y++)
        {
            for (int x = 1; x < 100; x++)
            {
                Vector2 point = new Vector2(x / 100f, y / 100f);
                float distance = Vector2.Distance(point, NearestPointOnPath(point, path));
                if (distance >= tolerance * minimumRatio && distance <= tolerance * maximumRatio)
                {
                    return point;
                }
            }
        }

        Assert.Fail("The actual cut path has no suitable inside-rect point for the requested distance.");
        return Vector2.zero;
    }

    private Vector2 NearestPointOnPath(Vector2 point)
    {
        return NearestPointOnPath(point, Path());
    }

    private static Vector2 NearestPointOnPath(Vector2 point, Vector2[] path)
    {
        float closest = float.PositiveInfinity;
        Vector2 result = default;
        for (int i = 0; i < path.Length; i++)
        {
            Vector2 start = path[i];
            Vector2 segment = path[(i + 1) % path.Length] - start;
            float projection = segment.sqrMagnitude > 0.0001f
                ? Mathf.Clamp01(Vector2.Dot(point - start, segment) / segment.sqrMagnitude)
                : 0f;
            Vector2 candidate = start + segment * projection;
            float distance = (point - candidate).sqrMagnitude;
            if (distance < closest) { closest = distance; result = candidate; }
        }
        return result;
    }

    private Vector2[] Path()
    {
        SerializedProperty path = new SerializedObject(cut).FindProperty("requiredPath");
        Vector2[] points = new Vector2[path.arraySize];
        for (int i = 0; i < points.Length; i++) { points[i] = path.GetArrayElementAtIndex(i).vector2Value; }
        return points;
    }

    private bool IsDragging()
    {
        return (bool)typeof(RepairCutTarget).GetProperty("IsDragging", PrivateInstance).GetValue(cut);
    }

    private int MousePathCount()
    {
        return Get<List<Vector2>>(cut, "mousePathPoints").Count;
    }

    private static T Get<T>(object target, string field)
    {
        return (T)target.GetType().GetField(field, PrivateInstance).GetValue(target);
    }

    private static object Invoke(object target, string method, params object[] arguments)
    {
        return target.GetType().GetMethod(method, PrivateInstance).Invoke(target, arguments);
    }
}
