using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using Object = UnityEngine.Object;

[Category("CH1")]
public sealed class RepairSewingTests
{
    private ChapterOneFlowTestFixture fixture;
    private PuzzleController controller;
    private RepairPuzzlePopup popup;
    private RepairSewTarget[] targets;
    private PuzzleItemUseController itemUse;
    private ItemDefinition sewingKit;
    private ItemDefinition suit;

    [SetUp]
    public void SetUp()
    {
        fixture = new ChapterOneFlowTestFixture();
        controller = fixture.Puzzle("attic_repair");
        fixture.SeedPuzzleState(controller.PuzzleId, PuzzleState.InProgress);
        suit = controller.Definition.Rewards.Single().Item;
        popup = Object.Instantiate(controller.Definition.PopupPrefab) as RepairPuzzlePopup;
        Assert.That(popup, Is.Not.Null);
        targets = popup.GetComponentsInChildren<RepairSewTarget>(true);
        Assert.That(targets.Length, Is.EqualTo(3));
        itemUse = popup.GetComponent<PuzzleItemUseController>();
        ItemDefinition originalTool = (ItemDefinition)new SerializedObject(targets[0]).FindProperty("acceptedTool").objectReferenceValue;
        sewingKit = Object.Instantiate(originalTool);
        SerializedObject toolSettings = new SerializedObject(sewingKit);
        toolSettings.FindProperty("itemUseAnimationClip").objectReferenceValue = null;
        toolSettings.ApplyModifiedPropertiesWithoutUndo();
        foreach (PlacementPuzzlePiece piece in popup.GetComponentsInChildren<PlacementPuzzlePiece>(true))
        {
            InvokeAwake(piece);
        }

        foreach (PlacementPuzzleSlot slot in popup.GetComponentsInChildren<PlacementPuzzleSlot>(true))
        {
            InvokeAwake(slot);
        }

        foreach (RepairSewTarget target in targets)
        {
            SetReference(target.CutTarget, "acceptedTool", sewingKit);
            SetReference(target, "acceptedTool", sewingKit);
            InvokeAwake(target.CutTarget);
            InvokeAwake(target);
        }

        InvokeAwake(itemUse);
        InvokeAwake(popup);
        popup.InitializePuzzle(controller);
        fixture.Inventory.AddItem(sewingKit);
        Assert.That(itemUse.BeginUse(sewingKit), Is.True);
    }

    [TearDown]
    public void TearDown()
    {
        if (popup != null)
        {
            Object.DestroyImmediate(popup.gameObject);
        }

        if (sewingKit != null)
        {
            Object.DestroyImmediate(sewingKit);
        }

        fixture?.Dispose();
        fixture = null;
    }

    [Test]
    public void CuttingAllThree_LeavesSewingGuidesAndDoesNotGrantTheSuit()
    {
        PlaceAllFabrics();
        foreach (RepairSewTarget target in targets)
        {
            Cut(target);
            UnityEngine.UI.Image guide = Guide(target);
            Assert.That(guide.gameObject.activeInHierarchy, Is.True);
            Assert.That(guide.sprite.name, Is.EqualTo("CH01_UI_RepairSewing" + target.ProgressId + "_01"));
            Assert.That(guide.transform.parent, Is.EqualTo(target.transform), "Sewing lines must be outside the exhausted cutting mask.");
            Assert.That(guide.raycastTarget, Is.False);
            Assert.That(target.transform.Find("Guideline"), Is.Null, "The cutting guide stays inside GuideMask.");
            Assert.That(target.transform.Find("GuideMask").gameObject.activeSelf, Is.False);
            Assert.That(Garment(target).raycastTarget, Is.True);
            Assert.That(target.CanUseItem(sewingKit), Is.True);
        }

        Assert.That(controller.State, Is.EqualTo(PuzzleState.InProgress));
        Assert.That(fixture.Inventory.HasItem(suit), Is.False);
    }

    [Test]
    public void FinalCutRelease_DoesNotAlsoSewUntilTheNextPress()
    {
        PlaceAllFabrics();
        RepairSewTarget target = targets[0];
        target.OnPointerDown(null);
        Cut(target);

        target.OnPointerClick(null);

        Assert.That(target.IsComplete, Is.False);
        ClickToSew(target);
        Assert.That(target.IsComplete, Is.True);
        Assert.That(Guide(target).gameObject.activeSelf, Is.False);
        Assert.That(Garment(target).sprite.name, Is.EqualTo(FinishedSpriteName(target)));
    }

    [Test]
    public void Sewing_RequiresCuttingAndTheSelectedSewingKit()
    {
        PlaceAllFabrics();
        RepairSewTarget target = targets[0];
        Assert.That(target.UseItem(sewingKit), Is.False);
        Cut(target);
        itemUse.CancelUse();
        ClickToSew(target);
        Assert.That(target.IsComplete, Is.False);
        fixture.Inventory.AddItem(fixture.Doorknob);
        itemUse.BeginUse(fixture.Doorknob);
        ClickToSew(target);
        Assert.That(target.IsComplete, Is.False);
        itemUse.BeginUse(sewingKit);
        ClickToSew(target);
        Assert.That(target.IsComplete, Is.True);
    }

    [TestCase(false)]
    [TestCase(true)]
    public void ThirdSewnGarment_AutomaticallyGrantsOneSuitWithTheChosenFabricCombination(bool correctCombination)
    {
        PlaceAllFabrics(correctCombination);
        int acquiredEvents = 0;
        EventBus.Subscribe<ItemAcquiredEvent>(_ => acquiredEvents++);
        for (int i = 0; i < targets.Length; i++)
        {
            Cut(targets[i]);
            ClickToSew(targets[i]);
            if (i < targets.Length - 1)
            {
                Assert.That(controller.State, Is.EqualTo(PuzzleState.InProgress));
                Assert.That(fixture.Inventory.HasItem(suit), Is.False);
            }
        }

        Assert.That(controller.State, Is.EqualTo(PuzzleState.Rewarded));
        Assert.That(fixture.Inventory.GetQuantity(suit), Is.EqualTo(1));
        Assert.That(acquiredEvents, Is.EqualTo(1));
        Assert.That(fixture.Inventory.GetQuantity(sewingKit), Is.EqualTo(1));
        Assert.That(fixture.Inventory.TryGetItemData(suit, out RepairedSuitFabricData data), Is.True);
        foreach (RepairSewTarget target in targets)
        {
            Assert.That(data.TryGetFabric(target.ProgressId, out FabricType fabric), Is.True);
            Assert.That(fabric, Is.EqualTo(target.CutTarget.AppliedFabricType));
            Assert.That(Garment(target).sprite.name, Is.EqualTo(FinishedSpriteName(target)));
            ClickToSew(target);
            Assert.That(target.UseItem(sewingKit), Is.False);
        }

        Assert.That(((RepairPuzzleDefinition)controller.Definition).IsCorrect(data), Is.EqualTo(correctCombination));
        Assert.That(acquiredEvents, Is.EqualTo(1));
    }

    [Test]
    public void ItemPickupCompletion_WaitsForClaimAndRetainsChosenSuitFabricsAfterReopening()
    {
        SerializedObject settings = new SerializedObject(controller.Definition);
        settings.FindProperty("completionTiming").enumValueIndex = (int)PuzzleCompletionTiming.AfterItemPickup;
        settings.FindProperty("autoGrantRewardsOnComplete").boolValue = false;
        settings.ApplyModifiedPropertiesWithoutUndo();
        PlaceAllFabrics(true);
        foreach (RepairSewTarget target in targets)
        {
            Cut(target);
            ClickToSew(target);
        }

        Assert.That(controller.State, Is.EqualTo(PuzzleState.Solved));
        Assert.That(fixture.Inventory.HasItem(suit), Is.False);
        popup.Close();
        popup.gameObject.SetActive(true);
        popup.InitializePuzzle(controller);
        Assert.That(popup.ClaimReward(), Is.True);

        Assert.That(controller.State, Is.EqualTo(PuzzleState.Rewarded));
        Assert.That(fixture.Inventory.GetQuantity(suit), Is.EqualTo(1));
        Assert.That(fixture.Inventory.TryGetItemData(suit, out RepairedSuitFabricData data), Is.True);
        Assert.That(((RepairPuzzleDefinition)controller.Definition).IsCorrect(data), Is.True);
        Assert.That(popup.ClaimReward(), Is.False);
        Assert.That(fixture.Inventory.GetQuantity(suit), Is.EqualTo(1));
    }

    [Test]
    public void Reopening_RestoresCutOnlyAndSewnGarmentsSeparately()
    {
        PlaceAllFabrics(true);
        Cut(targets[0]);
        ClickToSew(targets[0]);
        Cut(targets[1]);
        popup.Close();
        fixture.SeedPuzzleState(controller.PuzzleId, PuzzleState.Available);
        popup.gameObject.SetActive(true);
        popup.InitializePuzzle(controller);

        Assert.That(targets[0].IsComplete, Is.True);
        Assert.That(Garment(targets[0]).sprite.name, Is.EqualTo(FinishedSpriteName(targets[0])));
        Assert.That(targets[1].IsReadyToSew, Is.True);
        Assert.That(Guide(targets[1]).gameObject.activeInHierarchy, Is.True);
        Assert.That(targets[2].CutTarget.IsComplete, Is.False);
        Assert.That(Garment(targets[1]).raycastTarget, Is.False);
        Assert.That(controller.OpenPuzzle(null), Is.True);
        Assert.That(Garment(targets[1]).raycastTarget, Is.True);
    }

    [Test]
    public void Reset_ClearsPlacementCutAndSewingAndRestoresDraggableFabric()
    {
        PlaceAllFabrics();
        Cut(targets[0]);
        ClickToSew(targets[0]);
        Cut(targets[1]);

        popup.ResetPuzzle();

        Assert.That(itemUse.IsUsingItem, Is.False);
        Assert.That(controller.HasPlacementProgress, Is.False);
        foreach (RepairSewTarget target in targets)
        {
            Assert.That(target.IsComplete || target.CutTarget.IsComplete, Is.False);
            Assert.That(fixture.PuzzleProgress.IsCutCompleted(controller.PuzzleId, target.ProgressId), Is.False);
            Assert.That(fixture.PuzzleProgress.IsSewCompleted(controller.PuzzleId, target.ProgressId), Is.False);
            Assert.That(Guide(target).gameObject.activeSelf, Is.False);
        }

        foreach (PlacementPuzzlePiece piece in popup.GetComponentsInChildren<PlacementPuzzlePiece>(true))
        {
            Assert.That(piece.gameObject.activeInHierarchy, Is.True);
            Assert.That(piece.CurrentSlot, Is.Null);
            Assert.That(piece.GetComponent<CanvasGroup>().alpha, Is.EqualTo(1f));
        }
    }

    [Test]
    public void FullRewardStack_KeepsLastGarmentReadyForRetry()
    {
        PlaceAllFabrics();
        foreach (RepairSewTarget target in targets)
        {
            Cut(target);
        }

        ClickToSew(targets[0]);
        ClickToSew(targets[1]);
        fixture.Inventory.AddItem(suit);
        ClickToSew(targets[2]);
        Assert.That(targets[2].IsReadyToSew, Is.True);
        Assert.That(controller.State, Is.EqualTo(PuzzleState.InProgress));
        fixture.Inventory.RemoveItem(suit);
        ClickToSew(targets[2]);
        Assert.That(controller.State, Is.EqualTo(PuzzleState.Rewarded));
        Assert.That(fixture.Inventory.GetQuantity(suit), Is.EqualTo(1));
    }

    private void PlaceAllFabrics(bool correctCombination = false)
    {
        PlacementPuzzlePiece[] pieces = popup.GetComponentsInChildren<PlacementPuzzlePiece>(true);
        RepairPuzzleDefinition definition = controller.Definition as RepairPuzzleDefinition;
        SerializedObject answers = new SerializedObject(definition);
        foreach (RepairSewTarget target in targets)
        {
            string answerField = char.ToLowerInvariant(target.ProgressId[0]) + target.ProgressId.Substring(1) + "Answer";
            FabricType answer = (FabricType)answers.FindProperty(answerField).enumValueIndex;
            PlacementPuzzlePiece piece = correctCombination
                ? pieces.Single(candidate => candidate.FabricType == answer)
                : pieces.Single(candidate => candidate.PlacementId == target.ProgressId);
            PointerEventData drag = new PointerEventData(null) { pointerDrag = piece.gameObject };
            piece.OnBeginDrag(drag);
            PlacementPuzzleSlot slot = target.GetComponent<PlacementPuzzleSlot>();
            slot.OnDrop(drag);
            piece.OnEndDrag(drag);
            Assert.That(piece.CurrentSlot, Is.EqualTo(slot));
        }
    }

    private void Cut(RepairSewTarget target)
    {
        RepairCutTarget cut = target.CutTarget;
        SerializedProperty path = new SerializedObject(cut).FindProperty("requiredPath");
        Vector2 first = path.GetArrayElementAtIndex(0).vector2Value;
        Vector2 second = path.GetArrayElementAtIndex(1).vector2Value;
        cut.OnPointerDown(PointerAt(cut, Vector2.Lerp(first, second, 0.1f)));
        for (int i = 1; i < path.arraySize; i++)
        {
            Vector2 start = path.GetArrayElementAtIndex(i - 1).vector2Value;
            Vector2 end = path.GetArrayElementAtIndex(i).vector2Value;
            for (int step = 1; step <= 10; step++)
            {
                cut.OnDrag(PointerAt(cut, Vector2.Lerp(start, end, step / 10f)));
            }
        }

        cut.OnDrag(PointerAt(cut, first));
        cut.OnPointerUp(PointerAt(cut, first));
        Assert.That(cut.IsComplete, Is.True, "The actual cutting path must reach the sewing stage: " + target.ProgressId);
        Assert.That(fixture.PuzzleProgress.IsCutCompleted(controller.PuzzleId, target.ProgressId), Is.True);
    }

    private static PointerEventData PointerAt(RepairCutTarget cut, Vector2 point)
    {
        RectTransform transform = (RectTransform)cut.transform;
        Rect rect = transform.rect;
        Vector2 local = new Vector2(Mathf.Lerp(rect.xMin, rect.xMax, point.x), Mathf.Lerp(rect.yMin, rect.yMax, point.y));
        return new PointerEventData(null)
        {
            button = PointerEventData.InputButton.Left,
            position = RectTransformUtility.WorldToScreenPoint(null, transform.TransformPoint(local))
        };
    }

    private static void ClickToSew(RepairSewTarget target)
    {
        target.OnPointerDown(null);
        target.OnPointerClick(null);
    }

    private static UnityEngine.UI.Image Garment(RepairSewTarget target)
    {
        return (UnityEngine.UI.Image)new SerializedObject(target).FindProperty("garmentImage").objectReferenceValue;
    }

    private static UnityEngine.UI.Image Guide(RepairSewTarget target)
    {
        return (UnityEngine.UI.Image)new SerializedObject(target).FindProperty("sewingGuideImage").objectReferenceValue;
    }

    private static string FinishedSpriteName(RepairSewTarget target)
    {
        return "CH01_PROP_Repair" + target.CutTarget.AppliedFabricType + target.ProgressId + "_01";
    }

    private static void SetReference(Object target, string field, Object value)
    {
        SerializedObject settings = new SerializedObject(target);
        settings.FindProperty(field).objectReferenceValue = value;
        settings.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void InvokeAwake(MonoBehaviour target)
    {
        target.GetType().GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, null);
    }
}
