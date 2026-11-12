using System.Linq;
using System.Reflection;
using DG.Tweening;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using Object = UnityEngine.Object;

[Category("CH1")]
public sealed class ClutterPlacementFeedbackTests
{
    private static readonly FieldInfo TweenInitializedField = typeof(DOTween)
        .GetField("initialized", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);

    private bool tweenWasInitialized;
    private ChapterOneFlowTestFixture fixture;
    private PuzzleController controller;
    private ClutterPuzzlePopup popup;
    private PlacementPuzzlePiece piece;
    private PlacementPuzzleSlot slot;
    private RectTransform board;
    private PointerEventData pointer;

    [SetUp]
    public void SetUp()
    {
        // Edit Mode has no DOTween runtime driver. Enable its lifecycle operations for explicit timeline checks.
        tweenWasInitialized = (bool)TweenInitializedField.GetValue(null);
        TweenInitializedField.SetValue(null, true);
        fixture = new ChapterOneFlowTestFixture();
        controller = fixture.Puzzle("attic_clutter");
        fixture.SeedPuzzleState(controller.PuzzleId, PuzzleState.InProgress);
        popup = Object.Instantiate(controller.Definition.PopupPrefab) as ClutterPuzzlePopup;
        Assert.That(popup, Is.Not.Null);
        ((RectTransform)popup.transform).sizeDelta = new Vector2(1920f, 1080f);
        foreach (PlacementPuzzlePiece candidate in popup.GetComponentsInChildren<PlacementPuzzlePiece>(true))
        {
            InvokeAwake(candidate);
        }
        foreach (PlacementPuzzleSlot candidate in popup.GetComponentsInChildren<PlacementPuzzleSlot>(true))
        {
            InvokeAwake(candidate);
        }
        PuzzleItemUseController itemUse = popup.GetComponent<PuzzleItemUseController>();
        if (itemUse != null)
        {
            InvokeAwake(itemUse);
        }
        SerializedObject presentation = new SerializedObject(popup.GetComponent<UIPresentation>());
        presentation.FindProperty("preset").objectReferenceValue = null;
        presentation.ApplyModifiedPropertiesWithoutUndo();
        InvokeAwake(popup);
        popup.InitializePuzzle(controller);
        popup.Show();
        board = new SerializedObject(popup).FindProperty("boardRect").objectReferenceValue as RectTransform;
        Assert.That(board, Is.Not.Null);
        board.ForceUpdateRectTransforms();
        piece = popup.GetComponentsInChildren<PlacementPuzzlePiece>(true).Single(candidate => candidate.PlacementId == "Clips");
        slot = popup.GetComponentsInChildren<PlacementPuzzleSlot>(true).Single(candidate => candidate.AcceptedPlacementId == piece.PlacementId);
        Assert.That(piece.CurrentSlot, Is.Null);
        pointer = new PointerEventData(null) { pointerDrag = piece.gameObject };
    }

    [TearDown]
    public void TearDown()
    {
        if (popup != null)
        {
            Object.DestroyImmediate(popup.gameObject);
        }
        fixture?.Dispose();
        TweenInitializedField.SetValue(null, tweenWasInitialized);
    }

    [Test]
    public void AcceptedDrop_PulsesWithoutChangingTheSavedPlacement()
    {
        PlacePiece();
        Vector3 restingScale = slot.SnapTarget.localScale;
        Vector3 restingPosition = piece.RectTransform.anchoredPosition3D;
        AssertSavedPlacement();
        Assert.That(DOTween.IsTweening(piece.RectTransform), Is.True);

        DOTween.Goto(piece.RectTransform, 0.1f);

        Assert.That(piece.RectTransform.localScale.sqrMagnitude, Is.GreaterThan(restingScale.sqrMagnitude));
        DOTween.Complete(piece.RectTransform);
        AssertVector(piece.RectTransform.localScale, restingScale);
        AssertVector(piece.RectTransform.anchoredPosition3D, restingPosition);
        AssertSavedPlacement();
        Assert.That(controller.State, Is.EqualTo(PuzzleState.InProgress));
    }

    [Test]
    public void FreeDropInsideBoard_StaysWhereReleasedWithoutSuccessOrReturnFeedback()
    {
        Vector2 freePosition = FindFreePosition();
        BeginDrag();
        DropAt(freePosition);

        Assert.That(piece.CurrentSlot, Is.Null);
        Assert.That(Vector2.Distance(ScreenPosition(piece.RectTransform.position), freePosition), Is.LessThan(0.01f));
        Assert.That(DOTween.IsTweening(piece.RectTransform), Is.False);
        Assert.That(fixture.PuzzleProgress.TryGetPlacement(controller.PuzzleId, piece.PlacementId, out _), Is.False);
    }

    [TestCase(false)]
    [TestCase(true)]
    public void OutsideDrop_RestoresLogicalPlacementBeforeAnimatingBack(bool startFromSlot)
    {
        if (startFromSlot)
        {
            PlacePiece();
            DOTween.Complete(piece.RectTransform);
        }
        Transform originParent = piece.transform.parent;
        Vector3 originPosition = piece.RectTransform.position;
        BeginDrag();
        Vector2 outsidePosition = OutsidePosition();
        DropAt(outsidePosition);

        Assert.That(piece.transform.parent, Is.SameAs(originParent));
        Assert.That(Vector2.Distance(ScreenPosition(piece.RectTransform.position), outsidePosition), Is.LessThan(0.01f));
        Assert.That(DOTween.IsTweening(piece.RectTransform), Is.True);
        if (startFromSlot)
        {
            AssertSavedPlacement();
        }
        else
        {
            Assert.That(piece.CurrentSlot, Is.Null);
            Assert.That(fixture.PuzzleProgress.TryGetPlacement(controller.PuzzleId, piece.PlacementId, out _), Is.False);
        }

        float initialDistance = Vector3.Distance(piece.RectTransform.position, originPosition);
        DOTween.Goto(piece.RectTransform, 0.09f);
        Assert.That(Vector3.Distance(piece.RectTransform.position, originPosition), Is.LessThan(initialDistance));
        DOTween.Complete(piece.RectTransform);
        AssertVector(piece.RectTransform.position, originPosition);
    }

    [TestCase(false)]
    [TestCase(true)]
    public void RegrabbingDuringFeedback_DoesNotCacheAnAnimatedOrigin(bool returning)
    {
        PlacePiece();
        Vector3 restingScale = slot.SnapTarget.localScale;
        Vector3 restingPosition = piece.RectTransform.anchoredPosition3D;
        if (returning)
        {
            BeginDrag();
            DropAt(OutsidePosition());
        }
        DOTween.Goto(piece.RectTransform, 0.08f);

        BeginDrag();

        Assert.That(DOTween.IsTweening(piece.RectTransform), Is.False);
        AssertVector(piece.RectTransform.localScale, restingScale);
        popup.Hide();
        popup.Show();
        AssertSavedPlacement();
        AssertVector(piece.RectTransform.anchoredPosition3D, restingPosition);
        AssertVector(piece.RectTransform.localScale, restingScale);
    }

    [TestCase(false)]
    [TestCase(true)]
    public void ClosingDuringFeedback_RestoresTheRestingPoseAndPreservesProgress(bool returning)
    {
        PlacePiece();
        Vector3 restingPosition = piece.RectTransform.anchoredPosition3D;
        if (returning)
        {
            BeginDrag();
            DropAt(OutsidePosition());
        }
        DOTween.Goto(piece.RectTransform, 0.08f);

        popup.Hide();
        popup.Show();

        Assert.That(DOTween.IsTweening(piece.RectTransform), Is.False);
        AssertVector(piece.RectTransform.localScale, slot.SnapTarget.localScale);
        AssertVector(piece.RectTransform.anchoredPosition3D, restingPosition);
        AssertSavedPlacement();
    }

    [Test]
    public void ResetDuringFeedback_CancelsTheTweenAndClearsPlacementProgress()
    {
        Transform initialParent = piece.transform.parent;
        Vector3 initialPosition = piece.RectTransform.anchoredPosition3D;
        Vector3 initialScale = piece.RectTransform.localScale;
        PlacePiece();
        DOTween.Goto(piece.RectTransform, 0.08f);

        popup.ResetPuzzle();

        Assert.That(DOTween.IsTweening(piece.RectTransform), Is.False);
        Assert.That(piece.CurrentSlot, Is.Null);
        Assert.That(piece.transform.parent, Is.SameAs(initialParent));
        AssertVector(piece.RectTransform.anchoredPosition3D, initialPosition);
        AssertVector(piece.RectTransform.localScale, initialScale);
        Assert.That(fixture.PuzzleProgress.TryGetPlacement(controller.PuzzleId, piece.PlacementId, out _), Is.False);
    }

    [Test]
    public void InitialLayout_RegistersTheSevenOrganizedPiecesAndKeepsDriverLocked()
    {
        string[] organizedIds = { "BluePencil", "GreenPencil", "Eraser02", "Clips02", "Clips03", "Clips08", "Clips13" };
        PlacementPuzzlePiece[] allPieces = popup.GetComponentsInChildren<PlacementPuzzlePiece>(true);

        Assert.That(allPieces.Where(candidate => candidate.CurrentSlot != null).Select(candidate => candidate.PlacementId),
            Is.EquivalentTo(organizedIds));
        foreach (PlacementPuzzlePiece organized in allPieces.Where(candidate => candidate.CurrentSlot != null))
        {
            Assert.That(organized.CurrentSlot.AcceptedPlacementId, Is.EqualTo(organized.PlacementId));
            Assert.That(fixture.PuzzleProgress.TryGetPlacement(controller.PuzzleId, organized.PlacementId, out string savedSlot), Is.True);
            Assert.That(savedSlot, Is.EqualTo(organized.PlacementId));
        }
        Assert.That(allPieces.Single(candidate => candidate.PlacementId == "Driver").RequiredForCompletion, Is.False);
        Assert.That(popup.IsItemPickupEnabled, Is.False);
    }

    [TestCase("Nipper", 8)]
    [TestCase("BluePencil", 7)]
    public void OlderPartialSave_PreservesPlacementAndAddsMissingStartingPieces(string savedPieceId, int expectedPlaced)
    {
        fixture.PuzzleProgress.ClearPlacementProgress(controller.PuzzleId);
        fixture.PuzzleProgress.SavePlacement(controller.PuzzleId, savedPieceId, savedPieceId);

        popup.InitializePuzzle(controller);

        PlacementPuzzlePiece[] allPieces = popup.GetComponentsInChildren<PlacementPuzzlePiece>(true);
        Assert.That(allPieces.Count(candidate => candidate.CurrentSlot != null), Is.EqualTo(expectedPlaced));
        PlacementPuzzlePiece restored = allPieces.Single(candidate => candidate.PlacementId == savedPieceId);
        Assert.That(restored.CurrentSlot.AcceptedPlacementId, Is.EqualTo(savedPieceId));
        Assert.That(fixture.PuzzleProgress.TryGetPlacement(controller.PuzzleId, savedPieceId, out string savedSlot), Is.True);
        Assert.That(savedSlot, Is.EqualTo(savedPieceId));
        Assert.That(piece.CurrentSlot, Is.Null);
        Assert.That(controller.State, Is.EqualTo(PuzzleState.InProgress));

        popup.InitializePuzzle(controller);

        Assert.That(allPieces.Count(candidate => candidate.CurrentSlot != null), Is.EqualTo(expectedPlaced));
    }

    private void BeginDrag()
    {
        pointer.position = ScreenPosition(piece.RectTransform.position);
        piece.OnBeginDrag(pointer);
    }

    private void PlacePiece()
    {
        BeginDrag();
        pointer.position = ScreenPosition(slot.SnapTarget.position);
        piece.OnDrag(pointer);
        slot.OnDrop(pointer);
        piece.OnEndDrag(pointer);
        Assert.That(piece.CurrentSlot, Is.SameAs(slot));
    }

    private void DropAt(Vector2 position)
    {
        pointer.position = position;
        piece.OnDrag(pointer);
        piece.OnEndDrag(pointer);
    }

    private Vector2 OutsidePosition()
    {
        return ScreenPosition(board.TransformPoint(new Vector3(board.rect.xMax + 500f, board.rect.yMax + 500f)));
    }

    private Vector2 FindFreePosition()
    {
        PlacementPuzzleSlot[] slots = popup.GetComponentsInChildren<PlacementPuzzleSlot>(true);
        for (int x = 1; x < 10; x++)
        {
            for (int y = 1; y < 10; y++)
            {
                Vector2 localPosition = Rect.NormalizedToPoint(board.rect, new Vector2(x / 10f, y / 10f));
                Vector2 screenPosition = ScreenPosition(board.TransformPoint(localPosition));
                if (slots.All(candidate => !RectTransformUtility.RectangleContainsScreenPoint((RectTransform)candidate.transform, screenPosition)))
                {
                    return screenPosition;
                }
            }
        }
        Assert.Fail("The clutter board must contain a position outside the placement slots.");
        return Vector2.zero;
    }

    private void AssertSavedPlacement()
    {
        Assert.That(piece.CurrentSlot, Is.SameAs(slot));
        Assert.That(slot.CurrentPiece, Is.SameAs(piece));
        Assert.That(fixture.PuzzleProgress.TryGetPlacement(controller.PuzzleId, piece.PlacementId, out string slotId), Is.True);
        Assert.That(slotId, Is.EqualTo(slot.AcceptedPlacementId));
    }

    private static Vector2 ScreenPosition(Vector3 position)
    {
        return RectTransformUtility.WorldToScreenPoint(null, position);
    }

    private static void AssertVector(Vector3 actual, Vector3 expected)
    {
        Assert.That(Vector3.Distance(actual, expected), Is.LessThan(0.001f));
    }

    private static void InvokeAwake(MonoBehaviour component)
    {
        component.GetType().GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(component, null);
    }
}
