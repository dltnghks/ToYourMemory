using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using Object = UnityEngine.Object;

[Category("CH1")]
public sealed class PlacementPuzzleDevelopmentControlsTests
{
    private ChapterOneFlowTestFixture fixture;
    private PlacementPuzzlePopup popup;
    private PuzzleController controller;

    [SetUp]
    public void SetUp()
    {
        fixture = new ChapterOneFlowTestFixture();
    }

    [TearDown]
    public void TearDown()
    {
        if (popup != null)
        {
            Object.DestroyImmediate(popup.gameObject);
        }

        fixture?.Dispose();
    }

    [TestCase("attic_clutter")]
    [TestCase("attic_ladder")]
    [TestCase("attic_repair")]
    public void SecretButton_ClearsPuzzleAndSavesProgressAndRewards(string puzzleId)
    {
        CreatePopup(puzzleId);
        PlacementPuzzleDevelopmentControls controls = popup.GetComponentInChildren<PlacementPuzzleDevelopmentControls>();
        ClickTitle(controls, 4);
        Assert.That(ClearButton(), Is.Null);
        ClickTitle(controls, 1);
        UnityEngine.UI.Button button = ClearButton();
        Assert.That(button, Is.Not.Null);
        Assert.That(button.gameObject.activeInHierarchy, Is.True);
        button.onClick.Invoke();

        foreach (PlacementPuzzlePiece piece in RequiredPieces())
        {
            Assert.That(piece.CurrentSlot, Is.Not.Null, piece.PlacementId);
            Assert.That(fixture.PuzzleProgress.TryGetPlacement(puzzleId, piece.PlacementId, out string savedSlot), Is.True);
            Assert.That(savedSlot, Is.EqualTo(piece.CurrentSlot.AcceptedPlacementId));
        }

        Assert.That(controller.State == PuzzleState.Completed || controller.State == PuzzleState.Rewarded, Is.True);
        Assert.That(button.interactable, Is.False);
        if (popup is RepairPuzzlePopup)
        {
            AssertCorrectFabrics();
            Assert.That(popup.GetComponentsInChildren<RepairCutTarget>(true).All(target => target.IsComplete &&
                fixture.PuzzleProgress.IsCutCompleted(puzzleId, target.ProgressId)), Is.True);
            Assert.That(popup.GetComponentsInChildren<RepairSewTarget>(true).All(target => target.IsComplete &&
                fixture.PuzzleProgress.IsSewCompleted(puzzleId, target.ProgressId)), Is.True);
            ItemDefinition suit = controller.Definition.Rewards.Single().Item;
            Assert.That(fixture.Inventory.TryGetItemData(suit, out RepairedSuitFabricData data), Is.True);
            Assert.That(((RepairPuzzleDefinition)controller.Definition).IsCorrect(data), Is.True);
        }

        if (popup is LadderPuzzlePopup)
        {
            Assert.That(popup.GetComponentsInChildren<LadderScrewTarget>(true).All(target => target.IsTightened &&
                fixture.PuzzleProgress.IsScrewTightened(puzzleId, target.ScrewId)), Is.True);
            Assert.That(fixture.Inventory.HasItem(controller.Definition.Rewards.Single().Item), Is.True);
        }

        if (popup is ClutterPuzzlePopup)
        {
            PlacementPuzzlePiece optional = popup.GetComponentsInChildren<PlacementPuzzlePiece>(true).Single(piece => !piece.RequiredForCompletion);
            Assert.That(optional.CurrentSlot, Is.Null);
            Assert.That(fixture.Inventory.HasItem(AssetDatabase.LoadAssetAtPath<ItemDefinition>(
                "Assets/08.ScriptableObjects/Core/ChapterContent/Attic/Inventory/Attic_Driver.asset")), Is.True);
        }
    }

    [Test]
    public void SecretButton_IgnoresRightClicksAndHidesAgainOnReopen()
    {
        CreatePopup("attic_ladder");
        PlacementPuzzleDevelopmentControls controls = popup.GetComponentInChildren<PlacementPuzzleDevelopmentControls>();
        ClickTitle(controls, 5, PointerEventData.InputButton.Right);
        Assert.That(ClearButton(), Is.Null);
        ClickTitle(controls, 4);
        popup.Hide();
        popup.Show();
        ClickTitle(controls, 1);
        Assert.That(ClearButton(), Is.Null, "The click count must reset when closing the puzzle.");
        ClickTitle(controls, 4);
        Assert.That(ClearButton().gameObject.activeSelf, Is.True);
        popup.Hide();
        popup.Show();
        Assert.That(ClearButton().gameObject.activeSelf, Is.False);
        Assert.That(popup.GetComponentsInChildren<PlacementPuzzleDevelopmentControls>(true).Length, Is.EqualTo(1));
    }

    [Test]
    public void Ladder_ReversedPieceOrderPreservesInitialPlacementsAndTightenedScrews()
    {
        CreatePopup("attic_ladder");
        Dictionary<PlacementPuzzlePiece, PlacementPuzzleSlot> placed = RequiredPieces()
            .Where(piece => piece.CurrentSlot != null).ToDictionary(piece => piece, piece => piece.CurrentSlot);
        Dictionary<LadderScrewTarget, bool> tightened = popup.GetComponentsInChildren<LadderScrewTarget>(true)
            .ToDictionary(target => target, target => target.IsTightened);
        SerializedObject settings = new SerializedObject(popup);
        SerializedProperty pieces = settings.FindProperty("pieces");
        PlacementPuzzlePiece[] reversed = RequiredPieces().Reverse().ToArray();
        pieces.arraySize = reversed.Length;
        for (int i = 0; i < reversed.Length; i++)
        {
            pieces.GetArrayElementAtIndex(i).objectReferenceValue = reversed[i];
        }
        settings.ApplyModifiedPropertiesWithoutUndo();

        Assert.That(popup.AutoPlaceForDevelopment(), Is.True);

        Assert.That(RequiredPieces().All(piece => piece.CurrentSlot != null), Is.True);
        foreach (KeyValuePair<PlacementPuzzlePiece, PlacementPuzzleSlot> pair in placed)
        {
            Assert.That(pair.Key.CurrentSlot, Is.SameAs(pair.Value));
        }
        foreach (KeyValuePair<LadderScrewTarget, bool> pair in tightened)
        {
            Assert.That(pair.Key.IsTightened, Is.EqualTo(pair.Value), "Auto placement must not tighten screws.");
        }
        Assert.That(controller.State, Is.EqualTo(PuzzleState.InProgress));
        Assert.That(popup.AutoPlaceForDevelopment(), Is.False, "Repeated activation must preserve the placed state.");
    }

    [Test]
    public void FullClear_AlsoFinishesAnAlreadyPlacedLadder()
    {
        CreatePopup("attic_ladder");
        popup.AutoPlaceForDevelopment();
        Assert.That(popup.CanAutoPlaceForDevelopment, Is.False);
        Assert.That(popup.CanClearForDevelopment, Is.True);
        PlacementPuzzleDevelopmentControls controls = popup.GetComponentInChildren<PlacementPuzzleDevelopmentControls>();
        ClickTitle(controls, 5);

        ClearButton().onClick.Invoke();

        Assert.That(controller.State, Is.EqualTo(PuzzleState.Rewarded));
        Assert.That(popup.GetComponentsInChildren<LadderScrewTarget>(true).All(target => target.IsTightened), Is.True);
    }

    [Test]
    public void FullClear_RepairRewardCapacityFailureAllowsRetryWithCorrectSuitData()
    {
        CreatePopup("attic_repair");
        ItemDefinition suit = controller.Definition.Rewards.Single().Item;
        fixture.Inventory.AddItem(suit);

        Assert.That(popup.ClearForDevelopment(), Is.False);

        Assert.That(controller.State, Is.EqualTo(PuzzleState.InProgress));
        Assert.That(popup.CanClearForDevelopment, Is.True);
        fixture.Inventory.RemoveItem(suit);
        Assert.That(popup.ClearForDevelopment(), Is.True);
        Assert.That(controller.State, Is.EqualTo(PuzzleState.Rewarded));
        Assert.That(fixture.Inventory.GetQuantity(suit), Is.EqualTo(1));
        Assert.That(fixture.Inventory.TryGetItemData(suit, out RepairedSuitFabricData data), Is.True);
        Assert.That(((RepairPuzzleDefinition)controller.Definition).IsCorrect(data), Is.True);
    }

    [TestCase(false)]
    [TestCase(true)]
    public void AutoPlacement_RestoresActiveDragAndCancelsSelectedTool(bool selectDriver)
    {
        CreatePopup("attic_ladder");
        PlacementPuzzlePiece piece = RequiredPieces().First(candidate => candidate.CurrentSlot == null && candidate.PlacementId.StartsWith("LadderBoard"));
        CanvasGroup group = piece.gameObject.AddComponent<CanvasGroup>();
        piece.OnBeginDrag(new PointerEventData(null) { pointerDrag = piece.gameObject });
        Assert.That(group.blocksRaycasts, Is.False);
        PuzzleItemUseController itemUse = popup.GetComponent<PuzzleItemUseController>();
        if (selectDriver)
        {
            ItemDefinition driver = AssetDatabase.LoadAssetAtPath<ItemDefinition>("Assets/08.ScriptableObjects/Core/ChapterContent/Attic/Inventory/Attic_Driver.asset");
            fixture.Inventory.AddItem(driver);
            Assert.That(itemUse.BeginUse(driver), Is.True);
        }

        Assert.That(popup.AutoPlaceForDevelopment(), Is.True);

        Assert.That(itemUse.IsUsingItem, Is.False);
        Assert.That(group.blocksRaycasts, Is.True);
        Assert.That(group.interactable, Is.True);
        Assert.That(RequiredPieces().All(candidate => candidate.CurrentSlot != null), Is.True);
    }

    [Test]
    public void Repair_CorrectsWrongFabricsAndPreservesOnlyMatchingCutAndSewProgress()
    {
        CreatePopup("attic_repair");
        foreach (PlacementPuzzlePiece piece in RequiredPieces())
        {
            PlacementPuzzleSlot slot = popup.GetComponentsInChildren<PlacementPuzzleSlot>(true)
                .Single(candidate => candidate.AcceptedPlacementId == piece.PlacementId);
            PointerEventData pointer = new PointerEventData(null) { pointerDrag = piece.gameObject };
            piece.OnBeginDrag(pointer);
            slot.OnDrop(pointer);
            piece.OnEndDrag(pointer);
        }
        foreach (RepairCutTarget target in popup.GetComponentsInChildren<RepairCutTarget>(true))
        {
            fixture.PuzzleProgress.SaveCutProgress(controller.PuzzleId, target.ProgressId);
        }
        fixture.PuzzleProgress.SaveSewProgress(controller.PuzzleId, RepairedSuitFabricData.NecktieId);
        popup.Hide();
        popup.InitializePuzzle(controller);
        popup.Show();

        Assert.That(popup.AutoPlaceForDevelopment(), Is.True);
        AssertCorrectFabrics();

        foreach (RepairCutTarget target in popup.GetComponentsInChildren<RepairCutTarget>(true))
        {
            bool kept = target.ProgressId == RepairedSuitFabricData.NecktieId;
            Assert.That(fixture.PuzzleProgress.IsCutCompleted(controller.PuzzleId, target.ProgressId), Is.EqualTo(kept));
            Assert.That(fixture.PuzzleProgress.IsSewCompleted(controller.PuzzleId, target.ProgressId), Is.EqualTo(kept));
        }
        popup.Hide();
        popup.InitializePuzzle(controller);
        popup.Show();
        AssertCorrectFabrics();
        Assert.That(popup.GetComponentsInChildren<RepairSewTarget>(true).Single(target => target.ProgressId == RepairedSuitFabricData.NecktieId).IsComplete, Is.True);
        Assert.That(controller.State, Is.EqualTo(PuzzleState.InProgress));
    }

    [TestCase(PuzzleState.Available)]
    [TestCase(PuzzleState.Solved)]
    [TestCase(PuzzleState.Rewarded)]
    public void AutoPlacement_OnlyRunsInAnOpenInProgressPuzzle(PuzzleState state)
    {
        CreatePopup("attic_ladder");
        popup.Hide();
        Assert.That(popup.AutoPlaceForDevelopment(), Is.False);
        popup.Show();
        fixture.SeedPuzzleState(controller.PuzzleId, state);
        Assert.That(popup.AutoPlaceForDevelopment(), Is.False);
    }

    private void CreatePopup(string puzzleId)
    {
        controller = fixture.Puzzle(puzzleId);
        fixture.SeedPuzzleState(puzzleId, PuzzleState.InProgress);
        SerializedObject definition = new SerializedObject(controller.Definition);
        definition.FindProperty("autoClosePopupOnComplete").boolValue = false;
        definition.ApplyModifiedPropertiesWithoutUndo();
        popup = Object.Instantiate(controller.Definition.PopupPrefab) as PlacementPuzzlePopup;
        Assert.That(popup, Is.Not.Null);
        SerializedObject popupSettings = new SerializedObject(popup);
        popupSettings.FindProperty("itemPickupDelayAfterCompletion").floatValue = 5f;
        popupSettings.ApplyModifiedPropertiesWithoutUndo();
        ((RectTransform)popup.transform).sizeDelta = new Vector2(1920f, 1080f);
        foreach (PlacementPuzzlePiece piece in popup.GetComponentsInChildren<PlacementPuzzlePiece>(true))
        {
            InvokeAwake(piece);
        }
        foreach (PlacementPuzzleSlot slot in popup.GetComponentsInChildren<PlacementPuzzleSlot>(true))
        {
            InvokeAwake(slot);
        }
        foreach (LadderScrewTarget target in popup.GetComponentsInChildren<LadderScrewTarget>(true))
        {
            InvokeAwake(target);
        }
        foreach (RepairCutTarget target in popup.GetComponentsInChildren<RepairCutTarget>(true))
        {
            InvokeAwake(target);
        }
        foreach (RepairSewTarget target in popup.GetComponentsInChildren<RepairSewTarget>(true))
        {
            InvokeAwake(target);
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
    }

    private IEnumerable<PlacementPuzzlePiece> RequiredPieces()
    {
        return popup.GetComponentsInChildren<PlacementPuzzlePiece>(true).Where(piece => piece.RequiredForCompletion);
    }

    private void AssertCorrectFabrics()
    {
        Dictionary<string, FabricType> fabrics = popup.GetComponentsInChildren<RepairCutTarget>(true)
            .ToDictionary(target => target.ProgressId, target => target.AppliedFabricType);
        Assert.That(((RepairPuzzleDefinition)controller.Definition).IsCorrect(new RepairedSuitFabricData(fabrics)), Is.True);
    }

    private UnityEngine.UI.Button ClearButton()
    {
        return popup.GetComponentsInChildren<UnityEngine.UI.Button>(true).SingleOrDefault(button => button.name == "DevelopmentClearButton");
    }

    private static void ClickTitle(PlacementPuzzleDevelopmentControls controls, int clicks,
        PointerEventData.InputButton button = PointerEventData.InputButton.Left)
    {
        PointerEventData pointer = new PointerEventData(null) { button = button };
        for (int i = 0; i < clicks; i++)
        {
            ExecuteEvents.Execute(controls.gameObject, pointer, ExecuteEvents.pointerClickHandler);
        }
    }

    private static void InvokeAwake(MonoBehaviour component)
    {
        component.GetType().GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(component, null);
    }
}
