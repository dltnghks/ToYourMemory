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
    public void Assembly_RequiresAllBoardsThenAllBracketsBeforeScrews()
    {
        popup.ResetPuzzle();
        PlacementPuzzlePiece bracket = UnplacedParts("LadderBracket").First();
        AssertPlacementBlocked(bracket);
        AssertPlacementBlocked(piece);

        PlacementPuzzlePiece[] boards = UnplacedParts("LadderBoard").Reverse().ToArray();
        TryPlacePart(boards[0]);
        AssertPlacementBlocked(bracket);
        AssertPlacementBlocked(piece);

        PlaceSupportingParts("LadderBoard");
        TryPlacePart(bracket);
        Assert.That(bracket.CurrentSlot, Is.Not.Null);
        AssertPlacementBlocked(piece);

        PlaceSupportingParts("LadderBracket");
        PlacePiece();
        Assert.That(piece.GetComponent<LadderScrewTarget>().CanUseItem(driver), Is.True);
        Assert.That(controller.State, Is.EqualTo(PuzzleState.InProgress));
    }

    [TestCase("LadderBoard")]
    [TestCase("LadderBracket")]
    [TestCase("LadderScrew")]
    public void Reopening_RestoresPlacementAndTheCurrentAssemblyStage(string stage)
    {
        popup.ResetPuzzle();
        if (stage != "LadderBoard")
        {
            PlaceSupportingParts("LadderBoard");
        }

        if (stage == "LadderScrew")
        {
            PlaceSupportingParts("LadderBracket");
        }

        PlacementPuzzlePiece placedPart = UnplacedParts(stage).First();
        TryPlacePart(placedPart);
        Assert.That(placedPart.CurrentSlot, Is.Not.Null);
        popup.Hide();
        popup.InitializePuzzle(controller);
        popup.Show();

        Assert.That(placedPart.CurrentSlot, Is.Not.Null);
        Assert.That(fixture.PuzzleProgress.TryGetPlacement(controller.PuzzleId, placedPart.PlacementId, out _), Is.True);
        if (stage == "LadderBoard")
        {
            AssertPlacementBlocked(UnplacedParts("LadderBracket").First());
        }

        if (stage != "LadderScrew")
        {
            AssertPlacementBlocked(UnplacedParts("LadderScrew").First());
        }

        PlacementPuzzlePiece nextPart = UnplacedParts(stage).Last();
        TryPlacePart(nextPart);
        Assert.That(nextPart.CurrentSlot, Is.Not.Null);
    }

    [TestCase("LadderBoard")]
    [TestCase("LadderBracket")]
    public void MissingSupport_BlocksPlacedScrewUseUntilRestored(string placementIdPrefix)
    {
        PlacePiece();
        PlacementPuzzlePiece support = popup.GetComponentsInChildren<PlacementPuzzlePiece>(true)
            .First(candidate => candidate.PlacementId.StartsWith(placementIdPrefix) &&
                candidate.CurrentSlot != null && !IsInitialPlacement(candidate));
        fixture.PuzzleProgress.RemovePlacement(controller.PuzzleId, support.PlacementId);
        popup.InitializePuzzle(controller);

        Assert.That(support.CurrentSlot, Is.Null);
        Assert.That(piece.CurrentSlot, Is.SameAs(slot));
        Assert.That(piece.GetComponent<LadderScrewTarget>().CanUseItem(driver), Is.False);

        TryPlacePart(support);

        Assert.That(support.CurrentSlot, Is.Not.Null);
        Assert.That(piece.GetComponent<LadderScrewTarget>().CanUseItem(driver), Is.True);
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
