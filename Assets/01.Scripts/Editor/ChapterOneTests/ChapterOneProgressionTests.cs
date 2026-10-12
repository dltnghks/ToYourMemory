using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

[Category("CH1")]
public sealed class ChapterOneProgressionTests
{
    private ChapterOneFlowTestFixture fixture;

    [SetUp]
    public void SetUp()
    {
        fixture = new ChapterOneFlowTestFixture();
    }

    [TearDown]
    public void TearDown()
    {
        fixture?.Dispose();
        fixture = null;
    }

    [Test]
    public void SceneStartToChapterClear_FollowsRealDialogueRewardsAndAlbumRules()
    {
        PrepareLightRoom();
        fixture.ClickSebastian();
        fixture.FinishDialogue("ch01.room.curtain");
        Assert.That(fixture.Dialogue.IsPlaying, Is.False, "Guide dialogue must wait for confirmation.");
        fixture.ConfirmTutorial("CH01_Tutorial_Action");
        fixture.FinishDialogue("ch01.room.guide_after");
        ItemDefinition handkerchief = fixture.Database.FindEvent("get_handkerchief").ItemDefinition;
        Assert.That(fixture.Inventory.HasItem(handkerchief), Is.True);

        // CompletionInputRunner replaces puzzle gestures, not unlocks, inventory, or flow events.
        fixture.CompletePuzzle("attic_heightchart");
        AssertMemoryAcquired("ch01.album.photo.height_chart");
        fixture.CompletePuzzle("attic_desklock");
        fixture.CompletePuzzle("attic_winder");
        fixture.CompletePuzzle("attic_musicbox");
        AssertMemoryAcquired("ch01.album.photo.music_box");
        Assert.That(fixture.Inventory.HasItem(fixture.Puzzle("attic_musicbox").Definition.Rewards.Single().Item), Is.True,
            "Collect the sewing kit before starting the repair puzzle.");
        fixture.CompletePuzzle("attic_repair");
        fixture.AttachCorrectSuitDataToReward();

        fixture.ClickSebastian();
        Assert.That(fixture.Inventory.HasItem(fixture.Doorknob), Is.False);
        fixture.FinishDialogue("ch01.room.repair_suit");
        Assert.That(fixture.Inventory.HasItem(fixture.Doorknob), Is.True);

        fixture.CompletePuzzle("attic_ladder");
        Assert.That(fixture.Inventory.HasItem(LadderItem), Is.True, "Completing the ladder must grant the required ladder item.");
        fixture.PlaceLadder();
        fixture.ClickPuzzle("attic_door");
        fixture.FinishDialogue("ch01.room.door");
        Assert.That(fixture.Album.IsAcquired(fixture.Rule("ch01.album.card.sebastian").SuccessActions.Single().AlbumEntry), Is.False);
        fixture.ConfirmTutorial("CH01_Tutorial_Inventory");
        Assert.That(fixture.Album.IsAcquired(fixture.Rule("ch01.album.card.sebastian").SuccessActions.Single().AlbumEntry), Is.True);
        fixture.CompletePuzzle("attic_door");

        Assert.That(fixture.SceneFlow.IsChapterCompleted(ChapterId.Attic), Is.True);
        Assert.That(fixture.ChapterCompletedCount, Is.EqualTo(1));
        AssertMemoryAcquired("ch01.album.photo.bed");
    }

    [Test]
    public void MoveTutorialConfirmation_AcquiresLoloCard()
    {
        fixture.StartChapter();
        Assert.That(fixture.Sebastian.activeSelf, Is.True);
        fixture.FinishDialogue(fixture.Rule("ch01.scene.dark").SuccessActions.Single().DialogueGroup.GroupId);
        AlbumEntryDefinition lolo = fixture.Rule("ch01.album.card.lolo").SuccessActions.Single().AlbumEntry;
        Assert.That(fixture.Album.IsAcquired(lolo), Is.False);

        fixture.ConfirmTutorial("CH01_Tutorial_Move");

        Assert.That(fixture.Album.IsAcquired(lolo), Is.True);
    }

    [Test]
    public void BeforeCurtain_OtherPuzzleClickPlaysDarkDialogueAndDoesNotOpenPuzzle()
    {
        StartAndConfirmMove();

        fixture.ClickPuzzle("attic_repair");

        Assert.That(fixture.Puzzle("attic_repair").IsPuzzleOpen, Is.False);
        Assert.That(fixture.Dialogue.CurrentGroup.GroupId, Is.EqualTo("ch01.room.dark"));
        fixture.FinishDialogue("ch01.room.dark");
        fixture.ClickPuzzle("attic_repair");
        Assert.That(fixture.Dialogue.CurrentGroup.GroupId, Is.EqualTo("ch01.room.dark"), "Dark feedback must remain repeatable.");
    }

    [Test]
    public void CurtainCompletion_RevealsClickableSebastianWithoutAutoStartingDialogue()
    {
        PrepareLightRoom();

        Assert.That(fixture.Sebastian.activeInHierarchy, Is.True);
        Assert.That(fixture.ChapterFlow.CanTalkToSebastian, Is.True);
        Assert.That(fixture.Dialogue.IsPlaying, Is.False);
        AssertMemoryAcquired("ch01.album.photo.sebastian_lolo");
        fixture.ClickSebastian();
        Assert.That(fixture.Dialogue.CurrentGroup.GroupId, Is.EqualTo("ch01.room.curtain"));
    }

    [Test]
    public void SebastianIntroduction_ConfirmsTutorialBeforeGuideAndHandkerchief()
    {
        PrepareLightRoom();
        ItemDefinition handkerchief = fixture.Database.FindEvent("get_handkerchief").ItemDefinition;
        fixture.ClickSebastian();
        fixture.FinishDialogue("ch01.room.curtain");
        Assert.That(fixture.Dialogue.IsPlaying, Is.False);
        Assert.That(fixture.Inventory.HasItem(handkerchief), Is.False);

        fixture.ConfirmTutorial("CH01_Tutorial_Action");

        Assert.That(fixture.Dialogue.CurrentGroup.GroupId, Is.EqualTo("ch01.room.guide_after"));
        Assert.That(fixture.Inventory.HasItem(handkerchief), Is.False);
        fixture.FinishDialogue("ch01.room.guide_after");
        Assert.That(fixture.Inventory.GetQuantity(handkerchief), Is.EqualTo(1));
    }

    [Test]
    public void CorrectSuit_GrantsDoorknobAtDialogueRewardAndStopsFurtherInteraction()
    {
        PrepareLightRoom();
        fixture.SeedPuzzleState("attic_repair", PuzzleState.Completed);
        fixture.SeedSuit(true);
        Collider clickCollider = fixture.Sebastian.GetComponentInChildren<Collider>(true);

        fixture.ClickSebastian();

        AssertSebastianAttire(true);
        Assert.That(fixture.Sebastian.activeInHierarchy, Is.True);
        Assert.That(fixture.Sebastian.GetComponentInChildren<Collider>(true), Is.SameAs(clickCollider));
        FlowFlagKey acceptedFlag = ChapterOneFlowTestFixture.ReadReference(fixture.ChapterFlow, "repairedSuitAcceptedFlag") as FlowFlagKey;
        Assert.That(fixture.FlowProgress.GetFlag(fixture.Flow.Definition, acceptedFlag), Is.True);
        Assert.That(fixture.Dialogue.CurrentGroup.GroupId, Is.EqualTo("ch01.room.repair_suit"));
        Assert.That(fixture.Inventory.HasItem(fixture.Doorknob), Is.False);
        fixture.FinishDialogue("ch01.room.repair_suit");
        Assert.That(fixture.Inventory.GetQuantity(fixture.Doorknob), Is.EqualTo(1));
        Assert.That(fixture.ChapterFlow.CanTalkToSebastian, Is.False);
    }

    [Test]
    public void CompletedRepairAndOwnedCorrectSuit_DoNotChangeAttireBeforeHandIn()
    {
        PrepareLightRoom();
        fixture.SeedPuzzleState("attic_repair", PuzzleState.Completed);
        fixture.SeedSuit(true);

        AssertSebastianAttire(false);
    }

    [Test]
    public void IncorrectSuit_CannotInvokeFormalAttireAction()
    {
        PrepareLightRoom();
        fixture.SeedSuit(false);
        FlowActionKey dressAction = ChapterOneFlowTestFixture.ReadReference(fixture.ChapterFlow, "dressSebastianAction") as FlowActionKey;

        Assert.That(fixture.ChapterFlow.ExecuteAction(dressAction), Is.False);
        fixture.ClickSebastian();

        AssertSebastianAttire(false);
    }

    [Test]
    public void AcceptedSuit_RestoresFormalAttireOnSceneReentryWithoutTheItem()
    {
        PrepareLightRoom();
        fixture.SeedSuit(true);
        fixture.ClickSebastian();
        fixture.FinishDialogue("ch01.room.repair_suit");
        fixture.Inventory.RemoveItem(fixture.InspectedSuit);
        fixture.SebastianCasualAttire.SetActive(true);
        fixture.SebastianFormalAttire.SetActive(false);
        GameObject reentryObject = new GameObject("SebastianSceneReentryTest");
        try
        {
            ChapterOneDialogueFlow reentryFlow = reentryObject.AddComponent<ChapterOneDialogueFlow>();
            EditorUtility.CopySerialized(fixture.ChapterFlow, reentryFlow);
            typeof(ChapterOneDialogueFlow).GetMethod("Start", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(reentryFlow, null);

            AssertSebastianAttire(true);
            Assert.That(reentryFlow.CanTalkToSebastian, Is.False);
        }
        finally
        {
            Object.DestroyImmediate(reentryObject);
        }
    }

    [Test]
    public void ClearingFlowProgress_RestoresCasualAttire()
    {
        PrepareLightRoom();
        fixture.SeedSuit(true);
        fixture.ClickSebastian();
        AssertSebastianAttire(true);

        fixture.FlowProgress.ClearAll();

        AssertSebastianAttire(false);
        Assert.That(fixture.Sebastian.activeSelf, Is.True);
    }

    [Test]
    public void IncorrectSuit_RemovesSuitClearsDetailedProgressAndAllowsRetry()
    {
        PrepareLightRoom();
        PuzzleController repair = fixture.Puzzle("attic_repair");
        repair.SetAvailable();
        fixture.CompletePuzzle("attic_repair");
        fixture.SeedSuit(false);
        fixture.PuzzleProgress.SavePlacement(repair.PuzzleId, "fabric.test", "Cardigan");
        fixture.PuzzleProgress.SaveCutProgress(repair.PuzzleId, "Cardigan");
        fixture.PuzzleProgress.SaveSewProgress(repair.PuzzleId, "Cardigan");
        fixture.PuzzleProgress.SaveScrewProgress(repair.PuzzleId, "screw.test");

        fixture.ClickSebastian();

        Assert.That(fixture.Inventory.HasItem(fixture.Doorknob), Is.False);
        Assert.That(fixture.Inventory.HasItem(fixture.InspectedSuit), Is.False);
        Assert.That(repair.State, Is.EqualTo(PuzzleState.Available));
        Assert.That(fixture.PuzzleProgress.TryGetPlacement(repair.PuzzleId, "fabric.test", out _), Is.False);
        Assert.That(fixture.PuzzleProgress.IsCutCompleted(repair.PuzzleId, "Cardigan"), Is.False);
        Assert.That(fixture.PuzzleProgress.IsSewCompleted(repair.PuzzleId, "Cardigan"), Is.False);
        Assert.That(fixture.PuzzleProgress.IsScrewTightened(repair.PuzzleId, "screw.test"), Is.False);
        Assert.That(repair.enabled, Is.True, "A rewarded controller must be re-enabled when a failed suit resets the puzzle.");
        // Dialogue selection is checked separately; this test isolates the reset and retry state.
        fixture.Dialogue.Stop();

        Assert.That(repair.CanOpenPuzzle(null), Is.True, "The player must be able to retry after the failure dialogue.");
    }

    [Test]
    public void IncorrectSuit_PlaysFailureDialogueInsteadOfIntroduction()
    {
        PrepareLightRoom();
        fixture.SeedPuzzleState("attic_repair", PuzzleState.Completed);
        fixture.SeedSuit(false);

        fixture.ClickSebastian();

        Assert.That(fixture.Dialogue.CurrentGroup, Is.Not.Null, "Suit rejection must show its failure dialogue.");
        Assert.That(fixture.Dialogue.CurrentGroup.GroupId, Is.EqualTo("ch01.room.repair_suit_fail"),
            "Suit rejection must not fall through to Sebastian's introduction.");
    }

    [TestCase("attic_heightchart", "ch01.album.photo.height_chart")]
    [TestCase("attic_musicbox", "ch01.album.photo.music_box")]
    public void PuzzleCompletion_AwardsAssociatedAlbumMemory(string puzzleId, string ruleId)
    {
        PrepareLightRoom();
        AlbumMemoryDefinition memory = fixture.Rule(ruleId).SuccessActions.Single().AlbumMemory;
        Assert.That(fixture.Album.IsAcquired(memory), Is.False);
        fixture.SeedPuzzleState(puzzleId, PuzzleState.InProgress);

        Assert.That(fixture.Puzzle(puzzleId).CompletePuzzle(), Is.True);

        AssertMemoryAcquired(ruleId);
    }

    [TestCase(false, true, true)]
    [TestCase(true, false, true)]
    [TestCase(true, true, false)]
    public void DoorInteraction_MissingAnyPrerequisiteBlocksProgress(bool repairCompleted, bool hasDoorknob, bool hasLadder)
    {
        PrepareLightRoom();
        fixture.SeedPuzzleState("attic_repair", repairCompleted ? PuzzleState.Completed : PuzzleState.Available);
        if (hasDoorknob)
        {
            fixture.Inventory.AddItem(DoorItem("attic_doorknob"));
        }
        if (hasLadder)
        {
            fixture.Inventory.AddItem(LadderItem);
            fixture.PlaceLadder();
        }

        FlowRule door = fixture.Rule("ch01.door.introduction");
        FlowCheckResult result = fixture.Flow.TryCheckInteraction(door.Trigger.ObjectDefinition, FlowInteractionType.OpenPuzzle, null, null);

        Assert.That(result, Is.EqualTo(FlowCheckResult.Blocked));
        Assert.That(fixture.Dialogue.IsPlaying, Is.False);
        Assert.That(fixture.SceneFlow.IsChapterCompleted(ChapterId.Attic), Is.False);
    }

    [Test]
    public void DoorCompletion_CompletesChapterAndAwardsBedPhotoOnce()
    {
        PrepareLightRoom();
        fixture.SeedPuzzleState("attic_repair", PuzzleState.Completed);
        fixture.Inventory.AddItem(DoorItem("attic_doorknob"));
        fixture.Inventory.AddItem(LadderItem);
        fixture.PlaceLadder();
        fixture.Puzzle("attic_door").SetAvailable();
        fixture.ClickPuzzle("attic_door");
        fixture.FinishDialogue("ch01.room.door");
        AlbumEntryDefinition sebastianCard = fixture.Rule("ch01.album.card.sebastian").SuccessActions.Single().AlbumEntry;
        Assert.That(fixture.Album.IsAcquired(sebastianCard), Is.False);
        fixture.ConfirmTutorial("CH01_Tutorial_Inventory");
        Assert.That(fixture.Album.IsAcquired(sebastianCard), Is.True);

        fixture.CompletePuzzle("attic_door");
        fixture.SceneFlow.CompleteChapter(ChapterId.Attic);

        Assert.That(fixture.SceneFlow.IsChapterCompleted(ChapterId.Attic), Is.True);
        Assert.That(fixture.ChapterCompletedCount, Is.EqualTo(1));
        AssertMemoryAcquired("ch01.album.photo.bed");
    }

    [Test]
    public void AfterGuide_RequiredPuzzleRootsAreAvailableWithoutTestUnlocks()
    {
        PrepareLightRoom();
        fixture.ClickSebastian();
        fixture.FinishDialogue("ch01.room.curtain");
        fixture.ConfirmTutorial("CH01_Tutorial_Action");
        fixture.FinishDialogue("ch01.room.guide_after");
        string[] required = { "attic_heightchart", "attic_desklock", "attic_winder", "attic_repair", "attic_ladder" };
        string[] blocked = required.Where(id => !fixture.Puzzle(id).CanOpenPuzzle(null)).Select(id => id + "=" + fixture.Puzzle(id).State).ToArray();

        Assert.That(blocked, Is.Empty, "Required CH1 puzzles remain blocked after the introduction: " + string.Join(", ", blocked));
    }

    private void StartAndConfirmMove()
    {
        fixture.StartChapter();
        Assert.That(fixture.Sebastian.activeSelf, Is.True);
        fixture.FinishDialogue(fixture.Rule("ch01.scene.dark").SuccessActions.Single().DialogueGroup.GroupId);
        fixture.ConfirmTutorial("CH01_Tutorial_Move");
    }

    private void PrepareLightRoom()
    {
        StartAndConfirmMove();
        fixture.CompletePuzzle("attic_curtains");
    }

    [Test]
    public void DoorInteraction_OwnedLadderDoesNotAllowAccessUntilPlaced()
    {
        PrepareLightRoom();
        fixture.SeedPuzzleState("attic_repair", PuzzleState.Completed);
        fixture.Inventory.AddItem(fixture.Doorknob);
        fixture.Inventory.AddItem(LadderItem);
        fixture.Puzzle("attic_door").SetAvailable();

        fixture.ClickPuzzle("attic_door");

        Assert.That(fixture.Puzzle("attic_door").IsPuzzleOpen, Is.False);
        Assert.That(fixture.Dialogue.IsPlaying, Is.False);
        Assert.That(fixture.FlowProgress.WasExecuted(fixture.Flow.Definition, "ch01.door.introduction"), Is.False);

        fixture.PlaceLadder();
        fixture.ClickPuzzle("attic_door");

        Assert.That(fixture.Inventory.HasItem(LadderItem), Is.False);
        Assert.That(fixture.Dialogue.CurrentGroup, Is.Not.Null, "The installed ladder must unlock the door after its item is consumed.");
        Assert.That(fixture.Dialogue.CurrentGroup.GroupId, Is.EqualTo("ch01.room.door"));
        fixture.FinishDialogue("ch01.room.door");
        fixture.ConfirmTutorial("CH01_Tutorial_Inventory");
        fixture.ClickPuzzle("attic_door");
        Assert.That(fixture.Puzzle("attic_door").IsPuzzleOpen, Is.True);
    }

    [Test]
    public void DoorInteraction_RechecksPlacementAfterIntroductionHasExecuted()
    {
        PrepareLightRoom();
        fixture.PlaceLadder();
        fixture.FlowProgress.MarkExecuted(fixture.Flow.Definition, "ch01.door.introduction");
        fixture.Puzzle("attic_ladder").ResetProgressToAvailable();
        fixture.Puzzle("attic_door").SetAvailable();

        fixture.ClickPuzzle("attic_door");

        Assert.That(fixture.LadderPlacement.IsPlaced, Is.False);
        Assert.That(fixture.Puzzle("attic_door").IsPuzzleOpen, Is.False);
        Assert.That(fixture.Dialogue.IsPlaying, Is.False);
    }

    private void AssertSebastianAttire(bool formal)
    {
        Assert.That(fixture.SebastianCasualAttire.activeSelf, Is.EqualTo(!formal));
        Assert.That(fixture.SebastianFormalAttire.activeSelf, Is.EqualTo(formal));
    }

    private ItemDefinition LadderItem => ChapterOneFlowTestFixture.ReadReference(fixture.LadderPlacement, "ladderItem") as ItemDefinition;

    private ItemDefinition DoorItem(string name)
    {
        ItemDefinition item = fixture.Rule("ch01.door.introduction").Conditions
            .Where(c => c.Type == FlowConditionType.ItemOwned).Select(c => c.ItemDefinition).SingleOrDefault(i => i != null && i.name == name);
        Assert.That(item, Is.Not.Null, "Missing door prerequisite: " + name);
        return item;
    }

    private void AssertMemoryAcquired(string ruleId)
    {
        AlbumMemoryDefinition memory = fixture.Rule(ruleId).SuccessActions.Single().AlbumMemory;
        Assert.That(memory, Is.Not.Null, ruleId);
        Assert.That(fixture.Album.IsAcquired(memory), Is.True, ruleId);
    }
}
