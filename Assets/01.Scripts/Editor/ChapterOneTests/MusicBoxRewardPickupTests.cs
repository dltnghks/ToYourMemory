using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

[Category("CH1")]
public sealed class MusicBoxRewardPickupTests
{
    private ChapterOneFlowTestFixture fixture;
    private PuzzleController controller;
    private MusicBoxPuzzlePopup popup;
    private PuzzleItemPickup pickup;
    private ItemDefinition sewingKit;

    [SetUp]
    public void SetUp()
    {
        fixture = new ChapterOneFlowTestFixture();
        controller = fixture.Puzzle("attic_musicbox");
        fixture.SeedPuzzleState(controller.PuzzleId, PuzzleState.InProgress);
        sewingKit = controller.Definition.Rewards.Single().Item;
        popup = Object.Instantiate(controller.Definition.PopupPrefab) as MusicBoxPuzzlePopup;
        Assert.That(popup, Is.Not.Null);
        pickup = popup.GetComponentsInChildren<PuzzleItemPickup>(true).Single();
        typeof(PuzzleItemPickup).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(pickup, null);
        popup.InitializePuzzle(controller);
    }

    [TearDown]
    public void TearDown()
    {
        if (popup != null)
        {
            Object.DestroyImmediate(popup.gameObject);
        }

        fixture?.Dispose();
        fixture = null;
    }

    [Test]
    public void Completion_WaitsForImageClickAndGrantsTheRewardOnce()
    {
        int acquiredEvents = 0;
        int rewardedEvents = 0;
        int completedEvents = 0;
        EventBus.Subscribe<ItemAcquiredEvent>(_ => acquiredEvents++);
        EventBus.Subscribe<PuzzleRewardedEvent>(_ => rewardedEvents++);
        EventBus.Subscribe<PuzzleCompletedEvent>(_ => completedEvents++);
        Assert.That(controller.Definition.AutoGrantRewardsOnComplete, Is.False);
        Assert.That(controller.Definition.AutoClosePopupOnComplete, Is.False);

        Assert.That(controller.SolvePuzzle(), Is.True);
        popup.InitializePuzzle(controller);

        Assert.That(controller.State, Is.EqualTo(PuzzleState.Solved));
        Assert.That(fixture.Inventory.GetQuantity(sewingKit), Is.Zero);
        Assert.That(acquiredEvents, Is.Zero);
        Assert.That(completedEvents, Is.Zero);
        Assert.That(pickup.gameObject.activeInHierarchy, Is.True);
        Assert.That(pickup.GetComponent<UnityEngine.UI.Image>().raycastTarget, Is.True);
        CanvasGroup rewardCanvas = pickup.GetComponent<CanvasGroup>();
        Assert.That(rewardCanvas.alpha, Is.EqualTo(1f));
        Assert.That(rewardCanvas.interactable && rewardCanvas.blocksRaycasts, Is.True);

        pickup.OnPointerClick(null);
        pickup.OnPointerClick(null);

        Assert.That(fixture.Inventory.GetQuantity(sewingKit), Is.EqualTo(1));
        Assert.That(controller.State, Is.EqualTo(PuzzleState.Rewarded));
        Assert.That(acquiredEvents, Is.EqualTo(1));
        Assert.That(rewardedEvents, Is.EqualTo(1));
        Assert.That(completedEvents, Is.EqualTo(1));
        Assert.That(pickup.gameObject.activeSelf, Is.False);
        Assert.That(popup.gameObject.activeSelf, Is.False, "Collecting the reward closes the rhythm popup.");
    }

    [TestCase(PuzzleState.Locked)]
    [TestCase(PuzzleState.Available)]
    [TestCase(PuzzleState.InProgress)]
    public void BeforeCompletion_ImageClickDoesNotGrantReward(PuzzleState state)
    {
        fixture.SeedPuzzleState(controller.PuzzleId, state);
        pickup.gameObject.SetActive(true);

        pickup.OnPointerClick(null);

        Assert.That(fixture.Inventory.GetQuantity(sewingKit), Is.Zero);
        Assert.That(controller.State, Is.EqualTo(state));
    }

    [Test]
    public void CloseBeforePickup_ReopeningRestoresTheRewardWithoutReplayingRhythm()
    {
        controller.SolvePuzzle();
        popup.InitializePuzzle(controller);
        popup.Close();

        popup.gameObject.SetActive(true);
        popup.InitializePuzzle(controller);
        popup.StartPlayback();

        Assert.That(popup.IsRhythmPlaying, Is.False);
        Assert.That(pickup.gameObject.activeInHierarchy, Is.True);
        Assert.That(popup.CanClaimReward, Is.True);
        Transform clear = popup.GetComponentInChildren<PuzzleClearPresentation>(true).transform;
        Assert.That(clear.Find("ClosedMusicBox").gameObject.activeSelf, Is.False);
        Assert.That(clear.Find("OpenedMusicBox").gameObject.activeSelf, Is.True);
        pickup.OnPointerClick(null);
        Assert.That(fixture.Inventory.GetQuantity(sewingKit), Is.EqualTo(1));
    }

    [Test]
    public void RewardedPuzzle_ReopeningHidesTheCollectedImageAndCannotGrantAgain()
    {
        controller.SolvePuzzle();
        popup.InitializePuzzle(controller);
        pickup.OnPointerClick(null);

        popup.gameObject.SetActive(true);
        popup.InitializePuzzle(controller);
        popup.StartPlayback();
        pickup.OnPointerClick(null);

        Assert.That(pickup.gameObject.activeSelf, Is.False);
        Assert.That(popup.IsRhythmPlaying, Is.False);
        Assert.That(popup.CanClaimReward, Is.False);
        Assert.That(fixture.Inventory.GetQuantity(sewingKit), Is.EqualTo(1));
    }

    [Test]
    public void FullItemStack_KeepsRewardPendingUntilItCanBeCollected()
    {
        Assert.That(fixture.Inventory.AddItem(sewingKit, sewingKit.MaxStack), Is.True);
        controller.SolvePuzzle();
        popup.InitializePuzzle(controller);

        pickup.OnPointerClick(null);

        Assert.That(controller.State, Is.EqualTo(PuzzleState.Solved));
        Assert.That(pickup.gameObject.activeInHierarchy, Is.True);
        Assert.That(popup.CanClaimReward, Is.False);
        Assert.That(fixture.Inventory.RemoveItem(sewingKit, sewingKit.MaxStack), Is.True);
        pickup.OnPointerClick(null);
        Assert.That(controller.State, Is.EqualTo(PuzzleState.Rewarded));
        Assert.That(fixture.Inventory.GetQuantity(sewingKit), Is.EqualTo(1));
    }

    [Test]
    public void CompletedReward_CanvasGroupsAllowPointerInput()
    {
        controller.SolvePuzzle();
        popup.InitializePuzzle(controller);
        Vector2 screenPosition = RectTransformUtility.WorldToScreenPoint(null, pickup.transform.position);
        UnityEngine.UI.Image rewardImage = pickup.GetComponent<UnityEngine.UI.Image>();
        PuzzleClearPresentation clear = popup.GetComponentInChildren<PuzzleClearPresentation>(true);

        Assert.That(rewardImage.Raycast(screenPosition, null), Is.True, "Parent CanvasGroups must allow reward clicks.");
        Assert.That(clear.GetComponent<UnityEngine.UI.Image>().raycastTarget, Is.False,
            "The transparent clear overlay must not block the reward or close button.");
    }

    [Test]
    public void DefaultCompletionTiming_StillGrantsItsRewardAutomatically()
    {
        PuzzleController deskLock = fixture.Puzzle("attic_desklock");
        SerializedObject settings = new SerializedObject(deskLock.Definition);
        settings.FindProperty("completionTiming").enumValueIndex = (int)PuzzleCompletionTiming.WhenSolved;
        settings.FindProperty("autoGrantRewardsOnComplete").boolValue = true;
        settings.ApplyModifiedPropertiesWithoutUndo();
        Assert.That(deskLock.Definition.AutoGrantRewardsOnComplete, Is.True);
        deskLock.SolvePuzzle();

        Assert.That(deskLock.State, Is.EqualTo(PuzzleState.Rewarded));
        foreach (PuzzleReward reward in deskLock.Definition.Rewards)
        {
            Assert.That(fixture.Inventory.GetQuantity(reward.Item), Is.EqualTo(reward.Quantity));
        }
    }
}
