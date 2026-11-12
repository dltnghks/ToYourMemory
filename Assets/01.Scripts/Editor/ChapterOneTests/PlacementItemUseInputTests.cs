using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

[Category("CH1")]
public sealed class PlacementItemUseInputTests
{
    private const string DriverPath = "Assets/08.ScriptableObjects/Core/ChapterContent/Attic/Inventory/Attic_Driver.asset";
    private ChapterOneFlowTestFixture fixture;
    private PuzzleController controller;
    private LadderPuzzlePopup popup;
    private PuzzleItemUseController itemUse;
    private ItemDefinition driver;
    private ItemDefinition otherTool;
    private PlacementPuzzlePiece piece;
    private PlacementPuzzleSlot slot;
    private PointerEventData pointer;

    [SetUp]
    public void SetUp()
    {
        fixture = new ChapterOneFlowTestFixture();
        controller = fixture.Puzzle("attic_ladder");
        fixture.SeedPuzzleState(controller.PuzzleId, PuzzleState.InProgress);
        popup = Object.Instantiate(controller.Definition.PopupPrefab) as LadderPuzzlePopup;
        Assert.That(popup, Is.Not.Null);
        itemUse = popup.GetComponent<PuzzleItemUseController>();
        driver = Object.Instantiate(AssetDatabase.LoadAssetAtPath<ItemDefinition>(DriverPath));
        SerializedObject driverSettings = new SerializedObject(driver);
        driverSettings.FindProperty("itemUseAnimationClip").objectReferenceValue = null;
        driverSettings.ApplyModifiedPropertiesWithoutUndo();
        otherTool = ScriptableObject.CreateInstance<ItemDefinition>();
        fixture.Inventory.AddItem(driver);
        fixture.Inventory.AddItem(otherTool);

        foreach (PlacementPuzzlePiece candidate in popup.GetComponentsInChildren<PlacementPuzzlePiece>(true))
        {
            InvokeAwake(candidate);
        }

        foreach (PlacementPuzzleSlot candidate in popup.GetComponentsInChildren<PlacementPuzzleSlot>(true))
        {
            InvokeAwake(candidate);
        }

        foreach (LadderScrewTarget screw in popup.GetComponentsInChildren<LadderScrewTarget>(true))
        {
            SerializedObject targetSettings = new SerializedObject(screw);
            targetSettings.FindProperty("acceptedItem").objectReferenceValue = driver;
            targetSettings.ApplyModifiedPropertiesWithoutUndo();
            InvokeAwake(screw);
        }

        InvokeAwake(itemUse);
        InvokeAwake(popup);
        popup.InitializePuzzle(controller);
        PlaceSupportingParts("LadderBoard");
        PlaceSupportingParts("LadderBracket");
        piece = popup.GetComponentsInChildren<PlacementPuzzlePiece>(true)
            .First(candidate => candidate.CurrentSlot == null && candidate.GetComponent<LadderScrewTarget>() != null);
        slot = popup.GetComponentsInChildren<PlacementPuzzleSlot>(true)
            .Single(candidate => candidate.AcceptedPlacementId == piece.PlacementId);
        pointer = new PointerEventData(null)
        {
            button = PointerEventData.InputButton.Left,
            pointerDrag = piece.gameObject,
            position = new Vector2(600f, 300f)
        };

        UIPresentation presentation = popup.GetComponent<UIPresentation>();
        SerializedObject presentationSettings = new SerializedObject(presentation);
        presentationSettings.FindProperty("preset").objectReferenceValue = null;
        presentationSettings.ApplyModifiedPropertiesWithoutUndo();
        popup.Show();
    }

    [TearDown]
    public void TearDown()
    {
        if (popup != null)
        {
            Object.DestroyImmediate(popup.gameObject);
        }

        if (driver != null)
        {
            Object.DestroyImmediate(driver);
        }

        if (otherTool != null)
        {
            Object.DestroyImmediate(otherTool);
        }

        fixture?.Dispose();
    }

    [Test]
    public void SelectingDriver_BlocksDraggingAndDroppingUnplacedPieces()
    {
        Assert.That(driver.BlockPuzzleObjectDrag, Is.True, "The actual driver SO must enable the option.");
        Transform parent = piece.transform.parent;
        Vector2 position = piece.RectTransform.anchoredPosition;
        Assert.That(itemUse.BeginUse(driver), Is.True);

        piece.OnBeginDrag(pointer);
        piece.OnDrag(pointer);
        slot.OnDrop(pointer);
        piece.OnEndDrag(pointer);

        Assert.That(piece.transform.parent, Is.SameAs(parent));
        Assert.That(piece.RectTransform.anchoredPosition, Is.EqualTo(position));
        Assert.That(piece.CurrentSlot, Is.Null);
        Assert.That(slot.CurrentPiece, Is.Null);
        Assert.That(fixture.PuzzleProgress.TryGetPlacement(controller.PuzzleId, piece.PlacementId, out _), Is.False);
        Assert.That(piece.GetComponent<Image>().raycastTarget, Is.True);
    }

    [Test]
    public void Driver_PreservesPlacedScrewsAndAllowsTheirUseTarget()
    {
        PlacePiece();
        Vector2 position = piece.RectTransform.anchoredPosition;
        Assert.That(itemUse.BeginUse(driver), Is.True);

        piece.OnBeginDrag(pointer);
        piece.OnDrag(pointer);
        piece.OnEndDrag(pointer);

        AssertRestoredSlot(position);
        LadderScrewTarget screw = piece.GetComponent<LadderScrewTarget>();
        Assert.That(screw.CanUseItem(driver), Is.True);
        Assert.That(screw.enabled, Is.True);
        Assert.That(piece.GetComponent<Image>().raycastTarget, Is.True);
    }

    [Test]
    public void SelectingDriverDuringDrag_ImmediatelyRestoresSlotAndSavedProgress()
    {
        piece.gameObject.AddComponent<CanvasGroup>();
        PlacePiece();
        Vector2 position = piece.RectTransform.anchoredPosition;
        Quaternion rotation = piece.transform.rotation;
        piece.OnBeginDrag(pointer);
        Assert.That(piece.CurrentSlot, Is.Null);
        Assert.That(fixture.PuzzleProgress.TryGetPlacement(controller.PuzzleId, piece.PlacementId, out _), Is.False);
        Assert.That(piece.GetComponent<CanvasGroup>().blocksRaycasts, Is.False);

        Assert.That(itemUse.BeginUse(driver), Is.True);

        AssertRestoredSlot(position);
        Assert.That(piece.transform.rotation, Is.EqualTo(rotation));
        Assert.That(piece.GetComponent<CanvasGroup>().blocksRaycasts, Is.True);
        piece.OnDrag(pointer);
        slot.OnDrop(pointer);
        piece.OnEndDrag(pointer);
        AssertRestoredSlot(position);
    }

    [Test]
    public void SelectingDriverDuringUnplacedDrag_RestoresItsOriginalPosition()
    {
        Transform parent = piece.transform.parent;
        Vector2 position = piece.RectTransform.anchoredPosition;
        piece.OnBeginDrag(pointer);
        piece.RectTransform.anchoredPosition += new Vector2(100f, 50f);

        Assert.That(itemUse.BeginUse(driver), Is.True);

        Assert.That(piece.transform.parent, Is.SameAs(parent));
        Assert.That(piece.RectTransform.anchoredPosition, Is.EqualTo(position));
        Assert.That(piece.CurrentSlot, Is.Null);
        Assert.That(piece.GetComponent<Image>().raycastTarget, Is.True);
    }

    [Test]
    public void CancelUse_ReenablesPlacementDragging()
    {
        Assert.That(itemUse.BeginUse(driver), Is.True);
        itemUse.CancelUse();

        PlacePiece();

        Assert.That(itemUse.BlocksPuzzleObjectDrag, Is.False);
        Assert.That(piece.CurrentSlot, Is.SameAs(slot));
    }

    [Test]
    public void SwitchingToAnItemWithoutTheOption_ReenablesPlacementDragging()
    {
        Assert.That(otherTool.BlockPuzzleObjectDrag, Is.False);
        Assert.That(itemUse.BeginUse(driver), Is.True);
        Assert.That(itemUse.BeginUse(otherTool), Is.True);

        PlacePiece();

        Assert.That(itemUse.IsUsingItem, Is.True);
        Assert.That(itemUse.BlocksPuzzleObjectDrag, Is.False);
        Assert.That(piece.CurrentSlot, Is.SameAs(slot));
    }

    [Test]
    public void ClosingAndReopeningPopup_ClearsTheSelectedToolAndAllowsDragging()
    {
        Assert.That(itemUse.BeginUse(driver), Is.True);
        popup.Hide();
        Assert.That(itemUse.IsUsingItem, Is.False);
        popup.Show();

        PlacePiece();

        Assert.That(piece.CurrentSlot, Is.SameAs(slot));
    }

    [Test]
    public void Bracket_RequiresAdjacentBoardsRatherThanEveryBoard()
    {
        popup.ResetPuzzle();
        PlacementPuzzlePiece bracket = UnplacedParts("LadderBracket").First(candidate => candidate.PlacementId != "LadderBracket03");
        PlacementPuzzleSlot target = Slot("LadderBracket03");
        Assert.That(Slot("LadderBoard03").CurrentPiece, Is.Not.Null);
        Assert.That(Slot("LadderBoard04").CurrentPiece, Is.Null);
        DropOn(bracket, target, true);
        Assert.That(bracket.CurrentSlot, Is.Null);
        Assert.That(fixture.PuzzleProgress.TryGetPlacement(controller.PuzzleId, bracket.PlacementId, out _), Is.False);
        TryPlacePart(UnplacedParts("LadderBoard04").Single());
        Assert.That(Slot("LadderBoard02").CurrentPiece, Is.Null);
        DropOn(bracket, target, false);
        Assert.That(bracket.CurrentSlot, Is.SameAs(target));
        Assert.That(fixture.PuzzleProgress.TryGetPlacement(controller.PuzzleId, bracket.PlacementId, out string saved), Is.True);
        Assert.That(saved, Is.EqualTo("LadderBracket03"));
    }

    [Test]
    public void Screw_UsesDestinationSupportsEvenForInterchangeablePieces()
    {
        popup.ResetPuzzle();
        PlacementPuzzleSlot supported = Slot("LadderScrew01");
        PlacementPuzzleSlot unsupported = Slot("LadderScrew05");
        Assert.That(supported.CurrentPiece, Is.Null);
        Assert.That(Slot("LadderBoard01").CurrentPiece, Is.Not.Null);
        Assert.That(Slot("LadderBracket01").CurrentPiece, Is.Not.Null);
        PlacementPuzzlePiece screw = UnplacedParts("LadderScrew").First(candidate => candidate.PlacementId != "LadderScrew01" && candidate.PlacementId != "LadderScrew05");
        DropOn(screw, unsupported, true);
        Assert.That(screw.CurrentSlot, Is.Null);
        Assert.That(fixture.PuzzleProgress.TryGetPlacement(controller.PuzzleId, screw.PlacementId, out _), Is.False);
        DropOn(screw, supported, true);
        Assert.That(screw.CurrentSlot, Is.SameAs(supported));
        Assert.That(fixture.PuzzleProgress.TryGetPlacement(controller.PuzzleId, screw.PlacementId, out string saved), Is.True);
        Assert.That(saved, Is.EqualTo("LadderScrew01"));
        Assert.That(screw.GetComponent<LadderScrewTarget>().CanUseItem(driver), Is.True);
    }

    [TestCase("LadderBracket", true)]
    [TestCase("LadderBracket", false)]
    [TestCase("LadderScrew", true)]
    [TestCase("LadderScrew", false)]
    public void LaterPart_CanBeDraggedButReturnsUntilItsSupportsArePlaced(string prefix, bool directDrop)
    {
        popup.ResetPuzzle();
        PlacementPuzzlePiece part = UnplacedParts(prefix).First();
        PlacementPuzzleSlot target = Slot(prefix == "LadderBracket" ? "LadderBracket03" : "LadderScrew05");
        Assert.That(target.CurrentPiece, Is.Null);
        Transform originalParent = part.transform.parent;
        Vector2 originalPosition = part.RectTransform.anchoredPosition;
        part.gameObject.AddComponent<CanvasGroup>();
        PointerEventData drag = new PointerEventData(null)
        {
            button = PointerEventData.InputButton.Left,
            pointerDrag = part.gameObject,
            position = RectTransformUtility.WorldToScreenPoint(null, part.RectTransform.position)
        };

        part.OnBeginDrag(drag);
        Assert.That(part.GetComponent<CanvasGroup>().blocksRaycasts, Is.False, "The part must actually be held.");
        Vector3 heldPosition = part.RectTransform.position;
        drag.position += new Vector2(80f, 40f);
        part.OnDrag(drag);
        Assert.That(Vector3.Distance(part.RectTransform.position, heldPosition), Is.GreaterThan(1f), "The held part must follow the pointer.");
        drag.position = RectTransformUtility.WorldToScreenPoint(null, ((RectTransform)target.transform).TransformPoint(((RectTransform)target.transform).rect.center));
        part.OnDrag(drag);
        if (directDrop)
        {
            target.OnDrop(drag);
        }
        part.OnEndDrag(drag);

        Assert.That(part.CurrentSlot, Is.Null);
        Assert.That(target.CurrentPiece, Is.Null);
        Assert.That(part.transform.parent, Is.SameAs(originalParent));
        Assert.That(Vector2.Distance(part.RectTransform.anchoredPosition, originalPosition), Is.LessThan(0.001f));
        Assert.That(part.GetComponent<CanvasGroup>().blocksRaycasts, Is.True);
        Assert.That(fixture.PuzzleProgress.TryGetPlacement(controller.PuzzleId, part.PlacementId, out _), Is.False);

        PlaceSupportingParts("LadderBoard");
        if (prefix == "LadderScrew")
        {
            PlaceSupportingParts("LadderBracket");
        }
        DropOn(part, target, directDrop);
        Assert.That(part.CurrentSlot, Is.SameAs(target));
        Assert.That(fixture.PuzzleProgress.TryGetPlacement(controller.PuzzleId, part.PlacementId, out string savedSlot), Is.True);
        Assert.That(savedSlot, Is.EqualTo(part.CurrentSlot.AcceptedPlacementId));
    }

    [Test]
    public void Reopening_RestoresLocalPlacementAndKeepsOtherAreasIndependent()
    {
        popup.ResetPuzzle();
        TryPlacePart(UnplacedParts("LadderBoard04").Single());
        PlacementPuzzlePiece placedPart = UnplacedParts("LadderBracket").First();
        DropOn(placedPart, Slot("LadderBracket03"), true);
        Assert.That(placedPart.CurrentSlot, Is.SameAs(Slot("LadderBracket03")));
        popup.Hide();
        popup.InitializePuzzle(controller);
        popup.Show();

        Assert.That(placedPart.CurrentSlot, Is.SameAs(Slot("LadderBracket03")));
        Assert.That(fixture.PuzzleProgress.TryGetPlacement(controller.PuzzleId, placedPart.PlacementId, out string saved), Is.True);
        Assert.That(saved, Is.EqualTo("LadderBracket03"));
        Assert.That(Slot("LadderBoard02").CurrentPiece, Is.Null);
        PlacementPuzzlePiece screw = UnplacedParts("LadderScrew").First();
        DropOn(screw, Slot("LadderScrew05"), true);
        Assert.That(screw.CurrentSlot, Is.Null);
        DropOn(screw, Slot("LadderScrew01"), true);
        Assert.That(screw.CurrentSlot, Is.SameAs(Slot("LadderScrew01")));
    }

    [TestCase("LadderBoard01")]
    [TestCase("LadderBracket01")]
    public void MissingLocalSupport_BlocksPlacedScrewUseUntilRestored(string supportId)
    {
        popup.ResetPuzzle();
        PlacementPuzzlePiece screw = UnplacedParts("LadderScrew").First();
        DropOn(screw, Slot("LadderScrew01"), true);
        Assert.That(screw.CurrentSlot, Is.SameAs(Slot("LadderScrew01")));
        Assert.That(screw.GetComponent<LadderScrewTarget>().CanUseItem(driver), Is.True);
        PlacementPuzzlePiece support = Slot(supportId).CurrentPiece;
        Assert.That(support, Is.Not.Null);
        // Remove the support by dragging it away; this also clears its saved placement.
        PointerEventData drag = new PointerEventData(null) { pointerDrag = support.gameObject };
        support.OnBeginDrag(drag);
        Assert.That(support.CurrentSlot, Is.Null);
        Assert.That(screw.GetComponent<LadderScrewTarget>().CanUseItem(driver), Is.False);
        Slot(supportId).OnDrop(drag);
        support.OnEndDrag(drag);
        Assert.That(support.CurrentSlot, Is.SameAs(Slot(supportId)));
        Assert.That(screw.GetComponent<LadderScrewTarget>().CanUseItem(driver), Is.True);
    }

    [Test]
    public void SavedTightenedScrews_DoNotCompletePuzzleWithAMissingBoard()
    {
        PlaceSupportingParts("LadderScrew");
        foreach (LadderScrewTarget screw in popup.GetComponentsInChildren<LadderScrewTarget>(true))
        {
            fixture.PuzzleProgress.SaveScrewProgress(controller.PuzzleId, screw.ScrewId);
        }

        PlacementPuzzlePiece missingBoard = popup.GetComponentsInChildren<PlacementPuzzlePiece>(true)
            .First(candidate => candidate.PlacementId.StartsWith("LadderBoard") && !IsInitialPlacement(candidate));
        fixture.PuzzleProgress.RemovePlacement(controller.PuzzleId, missingBoard.PlacementId);
        popup.InitializePuzzle(controller);

        Assert.That(missingBoard.CurrentSlot, Is.Null);
        Assert.That(controller.State, Is.EqualTo(PuzzleState.InProgress));
        TryPlacePart(missingBoard);
        Assert.That(controller.IsSolved, Is.True);
    }

    private void PlacePiece()
    {
        piece.OnBeginDrag(pointer);
        slot.OnDrop(pointer);
        piece.OnEndDrag(pointer);
        Assert.That(piece.CurrentSlot, Is.SameAs(slot));
    }

    private PlacementPuzzleSlot Slot(string id)
    {
        return popup.GetComponentsInChildren<PlacementPuzzleSlot>(true)
            .Single(candidate => candidate.AcceptedPlacementId == id);
    }

    private static void DropOn(PlacementPuzzlePiece part, PlacementPuzzleSlot target, bool directDrop)
    {
        RectTransform area = (RectTransform)target.transform;
        PointerEventData drag = new PointerEventData(null)
        {
            button = PointerEventData.InputButton.Left,
            pointerDrag = part.gameObject,
            position = RectTransformUtility.WorldToScreenPoint(null, area.TransformPoint(area.rect.center))
        };
        part.OnBeginDrag(drag);
        if (directDrop)
        {
            target.OnDrop(drag);
        }
        part.OnEndDrag(drag);
    }

    private void PlaceSupportingParts(string placementIdPrefix)
    {
        foreach (PlacementPuzzlePiece support in UnplacedParts(placementIdPrefix).Reverse().ToArray())
        {
            TryPlacePart(support);
            Assert.That(support.CurrentSlot, Is.Not.Null, support.PlacementId);
        }
    }

    private IEnumerable<PlacementPuzzlePiece> UnplacedParts(string placementIdPrefix)
    {
        return popup.GetComponentsInChildren<PlacementPuzzlePiece>(true)
            .Where(candidate => candidate.PlacementId.StartsWith(placementIdPrefix) && candidate.CurrentSlot == null);
    }

    private void TryPlacePart(PlacementPuzzlePiece part)
    {
        PlacementPuzzleSlot[] availableSlots = popup.GetComponentsInChildren<PlacementPuzzleSlot>(true)
            .Where(candidate => candidate.CurrentPiece == null &&
                ((!string.IsNullOrEmpty(part.PlacementGroupId) && candidate.AcceptedGroupId == part.PlacementGroupId) ||
                candidate.AcceptedPlacementId == part.PlacementId)).ToArray();
        PlacementPuzzleSlot partSlot = availableSlots.FirstOrDefault(candidate => candidate.AcceptedPlacementId == part.PlacementId)
            ?? availableSlots.First();
        PointerEventData partPointer = new PointerEventData(null)
        {
            pointerDrag = part.gameObject
        };
        part.OnBeginDrag(partPointer);
        partSlot.OnDrop(partPointer);
        part.OnEndDrag(partPointer);
    }

    private void AssertPlacementBlocked(PlacementPuzzlePiece part)
    {
        Transform parent = part.transform.parent;
        Vector2 position = part.RectTransform.anchoredPosition;
        TryPlacePart(part);
        Assert.That(part.CurrentSlot, Is.Null, part.PlacementId);
        Assert.That(part.transform.parent, Is.SameAs(parent));
        Assert.That(part.RectTransform.anchoredPosition, Is.EqualTo(position));
        Assert.That(fixture.PuzzleProgress.TryGetPlacement(controller.PuzzleId, part.PlacementId, out _), Is.False);
    }

    private bool IsInitialPlacement(PlacementPuzzlePiece part)
    {
        SerializedProperty placements = new SerializedObject(popup).FindProperty("initialPlacements");
        for (int i = 0; i < placements.arraySize; i++)
        {
            if (placements.GetArrayElementAtIndex(i).FindPropertyRelative("piece").objectReferenceValue == part)
            {
                return true;
            }
        }

        return false;
    }

    private void AssertRestoredSlot(Vector2 position)
    {
        Assert.That(piece.CurrentSlot, Is.SameAs(slot));
        Assert.That(slot.CurrentPiece, Is.SameAs(piece));
        Assert.That(piece.transform.parent, Is.SameAs(slot.transform));
        Assert.That(piece.RectTransform.anchoredPosition, Is.EqualTo(position));
        Assert.That(fixture.PuzzleProgress.TryGetPlacement(controller.PuzzleId, piece.PlacementId, out string slotId), Is.True);
        Assert.That(slotId, Is.EqualTo(slot.AcceptedPlacementId));
    }

    private static void InvokeAwake(MonoBehaviour component)
    {
        component.GetType().GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(component, null);
    }
}
