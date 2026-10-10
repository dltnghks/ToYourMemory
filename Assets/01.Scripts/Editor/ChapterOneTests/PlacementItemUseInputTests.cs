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

    private void PlacePiece()
    {
        piece.OnBeginDrag(pointer);
        slot.OnDrop(pointer);
        piece.OnEndDrag(pointer);
        Assert.That(piece.CurrentSlot, Is.SameAs(slot));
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
