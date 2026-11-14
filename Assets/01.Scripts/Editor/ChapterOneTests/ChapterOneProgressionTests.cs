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
        fixture.StandOnLadder();
        fixture.ClickPuzzle("attic_door");
        Assert.That(fixture.Dialogue.IsPlaying, Is.False);
        Assert.That(fixture.Tutorial.PendingTutorial, Is.Null);
        fixture.CompletePuzzle("attic_door");

        Assert.That(fixture.SceneFlow.IsChapterCompleted(ChapterId.Attic), Is.True);
        Assert.That(fixture.ChapterCompletedCount, Is.EqualTo(1));
        AssertMemoryAcquired("ch01.album.photo.bed");
    }

    [Test]
    public void UnlockedTreasureChest_ClutterOpensAndReopensWithoutDoorknob()
    {
        fixture.SeedPuzzleState("attic_curtains", PuzzleState.Completed);
        fixture.SeedPuzzleState("attic_treasurechest", PuzzleState.Completed);
        fixture.SeedPuzzleState("attic_clutter", PuzzleState.Available);
        PuzzleController clutter = fixture.Puzzle("attic_clutter");
        Assert.That(fixture.Inventory.HasItem(fixture.Doorknob), Is.False);

        for (int attempt = 0; attempt < 2; attempt++)
        {
            Assert.That(clutter.CanOpenPuzzle(fixture.Sebastian), Is.True,
                "Unlocking the chest must allow sorting before the later doorknob reward.");
            Assert.That(clutter.OpenPuzzle(fixture.Sebastian), Is.True);
            Assert.That(clutter.IsPuzzleOpen, Is.True);
            Assert.That(clutter.State, Is.EqualTo(PuzzleState.InProgress));
            Assert.That(fixture.BlockedMessages, Is.Empty);

            clutter.ClosePuzzle();
            Assert.That(clutter.IsPuzzleOpen, Is.False);
        }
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

        Assert.That(fixture.Tutorial.PendingPage.name, Is.EqualTo("CH01_Tutorial_Rotation"));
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

    [TestCase(false)]
    [TestCase(true)]
    public void DoorInteraction_MissingPlacedLadderBlocksProgressRegardlessOfKnob(bool hasDoorknob)
    {
        PrepareLightRoom();
        fixture.SeedPuzzleState("attic_repair", PuzzleState.Available);
        if (hasDoorknob)
        {
            fixture.Inventory.AddItem(fixture.Doorknob);
        }
        FlowRule door = fixture.Rule("ch01.door.introduction");
        FlowCheckResult result = fixture.Flow.TryCheckInteraction(door.Trigger.ObjectDefinition, FlowInteractionType.OpenPuzzle, null, null);

        Assert.That(result, Is.EqualTo(FlowCheckResult.Blocked));
        Assert.That(fixture.Dialogue.IsPlaying, Is.False);
        Assert.That(fixture.BlockedMessages.Last(), Is.EqualTo("문 앞에서 인벤토리의 사다리를 사용해 설치해야 해."));
        Assert.That(fixture.SceneFlow.IsChapterCompleted(ChapterId.Attic), Is.False);
    }

    [TestCase(false)]
    [TestCase(true)]
    public void DoorClose_WithoutInstalledKnobDoesNotStartMissDialogue(bool ownsKnob)
    {
        if (ownsKnob)
        {
            fixture.Inventory.AddItem(fixture.Doorknob);
        }
        fixture.Puzzle("attic_door").SetAvailable();
        Assert.That(fixture.Puzzle("attic_door").OpenPuzzle(null), Is.True);
        fixture.Puzzle("attic_door").ClosePuzzle();
        Assert.That(fixture.Dialogue.IsPlaying, Is.False);
        Assert.That(fixture.StartedDialogues, Does.Not.Contain("ch01.room.door_miss"));
    }

    [Test]
    public void DoorClose_WithInstalledKnobKeepsMissDialogueAfterRestore()
    {
        fixture.Puzzle("attic_door").SetAvailable();
        fixture.PuzzleProgress.SavePlacement("attic_door", DoorPuzzlePopup.DoorknobPlacementId, DoorPuzzlePopup.DoorknobSlotId);
        GameSaveData restored = JsonUtility.FromJson<GameSaveData>(JsonUtility.ToJson(
            new GameSaveData { puzzles = fixture.PuzzleProgress.CaptureState() }));
        fixture.PuzzleProgress.ClearAll();
        fixture.PuzzleProgress.RestoreState(restored.puzzles);
        Assert.That(fixture.Puzzle("attic_door").OpenPuzzle(null), Is.True);
        fixture.Puzzle("attic_door").ClosePuzzle();
        Assert.That(fixture.StartedDialogues, Does.Contain("ch01.room.door_miss"));
    }

    [TestCase(PuzzleState.Completed)]
    [TestCase(PuzzleState.Rewarded)]
    public void CompletedDoor_OnAtticReturnRoutesToStairsWithoutLadderGuide(PuzzleState state)
    {
        DataRegistry data = fixture.SceneFlow.gameObject.AddComponent<DataRegistry>();
        data.Initialize();
        typeof(GameServices).GetField("data", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, data);
        fixture.SceneFlow.InitializeSceneAudio(SceneId.Chapter01Attic);
        fixture.SceneFlow.CompleteChapter(ChapterId.Attic);
        fixture.SeedPuzzleState("attic_door", state);
        PuzzleInteractable interaction = fixture.Interaction("attic_door");
        GameObject door = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/04.Prefabs/Chapter01/Gameplay/Puzzles/CH01_Door.prefab");
        EditorUtility.CopySerialized(door.GetComponentInChildren<PuzzleInteractable>(true), interaction);
        interaction.SetPuzzleController(fixture.Puzzle("attic_door"));
        SerializedProperty destination = new SerializedObject(interaction).FindProperty("completedTravelChapter");
        Assert.That(destination, Is.Not.Null);
        Assert.That(destination.enumValueIndex, Is.EqualTo((int)ChapterId.Stairs));
        PuzzleWorldState world = Object.Instantiate(door).GetComponent<PuzzleWorldState>();
        try
        {
            PuzzleController worldController = world.GetComponent<PuzzleController>();
            typeof(PuzzleController).GetField("state", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(worldController, state);
            world.RefreshState();
            Assert.That(world.GetComponentInChildren<PuzzleInteractable>(true).isActiveAndEnabled, Is.True);
        }
        finally
        {
            Object.DestroyImmediate(world.gameObject);
        }
        Assert.That(fixture.SceneFlow.CanTravelToChapter(ChapterId.Stairs), Is.True);
        Assert.That(fixture.CanClickPuzzle("attic_door"), Is.True);
        fixture.ClickPuzzle("attic_door");
        Assert.That(fixture.Puzzle("attic_door").IsPuzzleOpen, Is.False);
        Assert.That(fixture.Dialogue.IsPlaying, Is.False);
        Assert.That(fixture.Tutorial.PendingTutorial, Is.Null);
        Assert.That(fixture.BlockedMessages, Is.Empty);
    }

    [Test]
    public void DoorCompletion_CompletesChapterAndAwardsBedPhotoOnce()
    {
        PrepareLightRoom();
        fixture.SeedPuzzleState("attic_repair", PuzzleState.Completed);
        fixture.Inventory.AddItem(fixture.Doorknob);
        fixture.Inventory.AddItem(LadderItem);
        fixture.PlaceLadder();
        fixture.StandOnLadder();
        fixture.Puzzle("attic_door").SetAvailable();
        fixture.ClickPuzzle("attic_door");
        Assert.That(fixture.Dialogue.IsPlaying, Is.False);
        Assert.That(fixture.Tutorial.PendingTutorial, Is.Null);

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
        fixture.FinishDialogue("ch01.room.door");
        fixture.ConfirmTutorial("CH01_Tutorial_Inventory");
        Assert.That(fixture.FlowProgress.WasExecuted(fixture.Flow.Definition, "ch01.door.introduction"), Is.True);

        fixture.ClickPuzzle("attic_door");

        Assert.That(fixture.Puzzle("attic_door").IsPuzzleOpen, Is.False);
        Assert.That(fixture.Dialogue.IsPlaying, Is.False);
        Assert.That(fixture.BlockedMessages.Last(), Is.EqualTo("문 앞에서 인벤토리의 사다리를 사용해 설치해야 해."));

        fixture.PlaceLadder();
        fixture.StandOnLadder();
        fixture.ClickPuzzle("attic_door");

        Assert.That(fixture.Inventory.HasItem(LadderItem), Is.False);
        Assert.That(fixture.Dialogue.IsPlaying, Is.False);
        Assert.That(fixture.Tutorial.PendingTutorial, Is.Null);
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

    [Test]
    public void DoorInteraction_RequiresThePlayerToRemainOnTheLadderTop()
    {
        fixture.SeedPuzzleState("attic_curtains", PuzzleState.Completed);
        fixture.Puzzle("attic_door").SetAvailable();
        fixture.PlaceLadder();
        fixture.FlowProgress.MarkExecuted(fixture.Flow.Definition, "ch01.door.introduction");

        fixture.StandOnFloor();
        Assert.That(fixture.LadderPlacement.IsPlayerOnTop, Is.False);
        Assert.That(fixture.CanClickPuzzle("attic_door"), Is.True);
        fixture.ClickPuzzle("attic_door");
        Assert.That(fixture.Puzzle("attic_door").IsPuzzleOpen, Is.False);
        Assert.That(fixture.BlockedMessages, Is.Empty, "The climb gate must not add a new message.");

        fixture.StandOnLowerRung();
        Assert.That(fixture.LadderPlacement.IsPlayerOnTop, Is.False, "A lower rung cannot reach the doorknob.");
        fixture.ClickPuzzle("attic_door");
        Assert.That(fixture.Puzzle("attic_door").IsPuzzleOpen, Is.False);

        fixture.StandOnOtherSupport();
        Assert.That(fixture.LadderPlacement.IsPlayerOnTop, Is.False, "Equal height on another object is not ladder support.");
        fixture.ClickPuzzle("attic_door");
        Assert.That(fixture.Puzzle("attic_door").IsPuzzleOpen, Is.False);

        fixture.StandOnLadder();
        Assert.That(fixture.LadderPlacement.IsPlayerOnTop, Is.True);
        fixture.JumpFromSupport();
        Assert.That(fixture.LadderPlacement.IsPlayerOnTop, Is.False, "An airborne player is not standing on the ladder.");
        fixture.ClickPuzzle("attic_door");
        Assert.That(fixture.Puzzle("attic_door").IsPuzzleOpen, Is.False);

        fixture.StandOnLadder();
        Assert.That(fixture.LadderPlacement.IsPlayerOnTop, Is.True);
        Assert.That(fixture.Dialogue.IsPlaying, Is.False);
        fixture.ClickPuzzle("attic_door");
        Assert.That(fixture.Puzzle("attic_door").IsPuzzleOpen, Is.True);
        fixture.Puzzle("attic_door").ClosePuzzle();
        if (fixture.Dialogue.IsPlaying)
        {
            fixture.FinishDialogue("ch01.room.door_miss");
        }

        fixture.StandOnFloor();
        fixture.ClickPuzzle("attic_door");
        Assert.That(fixture.Puzzle("attic_door").IsPuzzleOpen, Is.False, "Leaving the ladder must immediately block re-entry.");
        Assert.That(fixture.BlockedMessages, Is.Empty, "The climb gate must not add a new message.");
        Assert.That(fixture.Inventory.GetQuantity(LadderItem), Is.Zero);
    }

    [Test]
    public void DoorInteraction_RestoredLadderStillRequiresCurrentTopSupport()
    {
        fixture.SeedPuzzleState("attic_curtains", PuzzleState.Completed);
        fixture.Puzzle("attic_door").SetAvailable();
        fixture.PlaceLadder();
        fixture.StandOnLadder();
        fixture.FlowProgress.MarkExecuted(fixture.Flow.Definition, "ch01.door.introduction");
        GameSaveData saved = new GameSaveData { puzzles = fixture.PuzzleProgress.CaptureState() };
        fixture.FlowProgress.CaptureState(saved);
        string json = JsonUtility.ToJson(saved);

        fixture.StandOnFloor();
        fixture.PuzzleProgress.ClearAll();
        fixture.FlowProgress.ClearAll();
        fixture.LadderPlacement.RefreshState();
        GameSaveData restored = JsonUtility.FromJson<GameSaveData>(json);
        SaveAssetCatalog catalog = ScriptableObject.CreateInstance<SaveAssetCatalog>();
        try
        {
            SerializedObject settings = new SerializedObject(catalog);
            SerializedProperty flows = settings.FindProperty("flows");
            flows.arraySize = 1;
            flows.GetArrayElementAtIndex(0).objectReferenceValue = fixture.Flow.Definition;
            SerializedProperty flags = settings.FindProperty("flags");
            flags.arraySize = 1;
            flags.GetArrayElementAtIndex(0).objectReferenceValue = ChapterOneFlowTestFixture.ReadReference(fixture.LadderPlacement, "ladderPlacedFlag");
            SerializedProperty items = settings.FindProperty("items");
            items.arraySize = 1;
            items.GetArrayElementAtIndex(0).objectReferenceValue = LadderItem;
            settings.ApplyModifiedPropertiesWithoutUndo();
            fixture.PuzzleProgress.RestoreState(restored.puzzles);
            fixture.FlowProgress.RestoreState(restored, catalog);
        }
        finally
        {
            Object.DestroyImmediate(catalog);
        }

        fixture.LadderPlacement.RefreshState();
        Assert.That(fixture.LadderPlacement.IsPlaced, Is.True);
        Assert.That(fixture.FlowProgress.WasExecuted(fixture.Flow.Definition, "ch01.door.introduction"), Is.True);
        fixture.ClickPuzzle("attic_door");
        Assert.That(fixture.Puzzle("attic_door").IsPuzzleOpen, Is.False);
        Assert.That(fixture.BlockedMessages, Is.Empty, "The climb gate must not add a new message.");
        fixture.StandOnLadder();
        Assert.That(fixture.LadderPlacement.IsPlayerOnTop, Is.True);
        Assert.That(fixture.Dialogue.IsPlaying, Is.False);
        fixture.ClickPuzzle("attic_door");
        Assert.That(fixture.Puzzle("attic_door").IsPuzzleOpen, Is.True);
        Assert.That(fixture.Inventory.GetQuantity(LadderItem), Is.Zero);
    }

    private void AssertSebastianAttire(bool formal)
    {
        Assert.That(fixture.SebastianCasualAttire.activeSelf, Is.EqualTo(!formal));
        Assert.That(fixture.SebastianFormalAttire.activeSelf, Is.EqualTo(formal));
    }

    private ItemDefinition LadderItem => ChapterOneFlowTestFixture.ReadReference(fixture.LadderPlacement, "ladderItem") as ItemDefinition;

    [TestCase(false, false)]
    [TestCase(false, true)]
    [TestCase(true, false)]
    [TestCase(true, true)]
    public void DoorInteraction_NoOwnedKnobOpensOnlyWhenLadderIsInstalled(bool repairCompleted, bool ladderPlaced)
    {
        fixture.SeedPuzzleState("attic_curtains", PuzzleState.Completed);
        fixture.Puzzle("attic_door").SetAvailable();
        fixture.SeedPuzzleState("attic_repair", repairCompleted ? PuzzleState.Completed : PuzzleState.Available);
        if (ladderPlaced)
        {
            fixture.PlaceLadder();
            fixture.StandOnLadder();
        }

        for (int attempt = 0; attempt < 2; attempt++)
        {
            Assert.That(fixture.CanClickPuzzle("attic_door"), Is.True, "An absent knob must not disable the click target.");
            fixture.ClickPuzzle("attic_door");

            Assert.That(fixture.Inventory.HasItem(fixture.Doorknob), Is.False);
            Assert.That(fixture.Puzzle("attic_door").IsPuzzleOpen, Is.EqualTo(ladderPlaced));
            Assert.That(fixture.Dialogue.IsPlaying, Is.False);
            Assert.That(fixture.Tutorial.PendingTutorial, Is.Null);
            if (ladderPlaced)
            {
                Assert.That(fixture.BlockedMessages, Is.Empty);
                fixture.Puzzle("attic_door").ClosePuzzle();
                if (fixture.Dialogue.IsPlaying)
                {
                    fixture.FinishDialogue("ch01.room.door_miss");
                }
            }
            else
            {
                Assert.That(fixture.BlockedMessages.Count, Is.EqualTo(attempt + 1));
                Assert.That(fixture.BlockedMessages.Last(), Is.EqualTo("문 앞에서 인벤토리의 사다리를 사용해 설치해야 해."));
            }
            Assert.That(fixture.FlowProgress.WasExecuted(fixture.Flow.Definition, "ch01.door.introduction"), Is.False);
        }
    }

    [TestCase(false, false)]
    [TestCase(false, true)]
    [TestCase(true, false)]
    [TestCase(true, true)]
    public void DoorTutorial_OwnedLadderShowsOnceRegardlessOfKnobAndRepair(bool repairCompleted, bool hasDoorknob)
    {
        fixture.SeedPuzzleState("attic_curtains", PuzzleState.Completed);
        fixture.Puzzle("attic_door").SetAvailable();
        fixture.SeedPuzzleState("attic_repair", repairCompleted ? PuzzleState.Completed : PuzzleState.Available);
        fixture.Inventory.AddItem(LadderItem);
        if (hasDoorknob)
        {
            fixture.Inventory.AddItem(fixture.Doorknob);
        }

        fixture.ClickPuzzle("attic_door");

        fixture.FinishDialogue("ch01.room.door");
        fixture.ConfirmTutorial("CH01_Tutorial_Inventory");
        Assert.That(fixture.FlowProgress.WasExecuted(fixture.Flow.Definition, "ch01.door.introduction"), Is.True);

        fixture.ClickPuzzle("attic_door");

        Assert.That(fixture.Puzzle("attic_door").IsPuzzleOpen, Is.False, "The owned ladder must be installed before entry.");
        Assert.That(fixture.Dialogue.IsPlaying, Is.False);
        Assert.That(fixture.Tutorial.PendingTutorial, Is.Null);
        Assert.That(fixture.BlockedMessages.Last(), Is.EqualTo("문 앞에서 인벤토리의 사다리를 사용해 설치해야 해."));
        Assert.That(fixture.Tutorial.Requests.Count, Is.EqualTo(1));
    }

    [Test]
    public void DoorInteraction_PastKnobAcquisitionDoesNotGateEntry()
    {
        fixture.SeedPuzzleState("attic_curtains", PuzzleState.Completed);
        fixture.SeedPuzzleState("attic_repair", PuzzleState.Completed);
        fixture.Puzzle("attic_door").SetAvailable();
        fixture.PlaceLadder();
        fixture.StandOnLadder();
        fixture.Inventory.AddItem(fixture.Doorknob);
        fixture.Inventory.UseItem(fixture.Doorknob);

        fixture.ClickPuzzle("attic_door");

        Assert.That(fixture.FlowProgress.WasItemAcquired(fixture.Doorknob), Is.True);
        Assert.That(fixture.Puzzle("attic_door").IsPuzzleOpen, Is.True);
        Assert.That(fixture.Dialogue.IsPlaying, Is.False);
        Assert.That(fixture.Tutorial.PendingTutorial, Is.Null);
        Assert.That(fixture.BlockedMessages, Is.Empty);
    }

    [Test]
    public void DoorTutorial_LadderOnlyGuidesInstallationThenDoorOpensWithoutKnob()
    {
        fixture.SeedPuzzleState("attic_curtains", PuzzleState.Completed);
        fixture.Puzzle("attic_door").SetAvailable();
        fixture.Inventory.AddItem(LadderItem);

        fixture.ClickPuzzle("attic_door");
        fixture.FinishDialogue("ch01.room.door");
        fixture.ConfirmTutorial("CH01_Tutorial_Inventory");
        fixture.ClickPuzzle("attic_door");
        Assert.That(fixture.BlockedMessages.Last(), Is.EqualTo("문 앞에서 인벤토리의 사다리를 사용해 설치해야 해."));

        fixture.PlaceLadder();
        fixture.StandOnLadder();
        Assert.That(fixture.CanClickPuzzle("attic_door"), Is.True);
        fixture.ClickPuzzle("attic_door");
        Assert.That(fixture.Dialogue.IsPlaying, Is.False);
        Assert.That(fixture.Inventory.HasItem(fixture.Doorknob), Is.False);
        Assert.That(fixture.Puzzle("attic_door").IsPuzzleOpen, Is.True);
        Assert.That(fixture.Tutorial.Requests.Count, Is.EqualTo(1));
        Assert.That(fixture.Tutorial.PendingTutorial, Is.Null);
    }

    [TestCase(false)]
    [TestCase(true)]
    public void DoorTutorial_ConsumedKnobAllowsReentryWithoutGuideIncludingRestoredHistory(bool restoreHistory)
    {
        fixture.SeedPuzzleState("attic_curtains", PuzzleState.Completed);
        fixture.Puzzle("attic_door").SetAvailable();
        fixture.Inventory.AddItem(fixture.Doorknob);
        Assert.That(fixture.Inventory.UseItem(fixture.Doorknob), Is.True);
        fixture.PuzzleProgress.SavePlacement("attic_door", DoorPuzzlePopup.DoorknobPlacementId, DoorPuzzlePopup.DoorknobSlotId);
        Assert.That(fixture.FlowProgress.WasItemAcquired(fixture.Doorknob), Is.True);
        if (restoreHistory)
        {
            GameSaveData saved = new GameSaveData();
            fixture.FlowProgress.CaptureState(saved);
            string json = JsonUtility.ToJson(saved);
            fixture.FlowProgress.ClearAll();
            Assert.That(fixture.FlowProgress.WasItemAcquired(fixture.Doorknob), Is.False);
            SaveAssetCatalog catalog = ScriptableObject.CreateInstance<SaveAssetCatalog>();
            try
            {
                // Resolve saved IDs back to this fixture's isolated Flow and its referenced assets.
                SerializedObject settings = new SerializedObject(catalog);
                SerializedProperty flows = settings.FindProperty("flows");
                flows.arraySize = 1;
                flows.GetArrayElementAtIndex(0).objectReferenceValue = fixture.Flow.Definition;
                SerializedProperty items = settings.FindProperty("items");
                items.arraySize = 1;
                items.GetArrayElementAtIndex(0).objectReferenceValue = fixture.Doorknob;
                SerializedProperty flags = settings.FindProperty("flags");
                flags.arraySize = 1;
                flags.GetArrayElementAtIndex(0).objectReferenceValue = ChapterOneFlowTestFixture.ReadReference(fixture.LadderPlacement, "ladderPlacedFlag");
                settings.ApplyModifiedPropertiesWithoutUndo();
                fixture.FlowProgress.RestoreState(JsonUtility.FromJson<GameSaveData>(json), catalog);
            }
            finally
            {
                Object.DestroyImmediate(catalog);
            }
        }

        fixture.SeedPuzzleState("attic_repair", PuzzleState.Available);
        fixture.PlaceLadder();
        fixture.StandOnLadder();
        for (int attempt = 0; attempt < 2; attempt++)
        {
            fixture.ClickPuzzle("attic_door");

            Assert.That(fixture.Inventory.HasItem(fixture.Doorknob), Is.False);
            Assert.That(fixture.Dialogue.IsPlaying, Is.False);
            Assert.That(fixture.Tutorial.PendingTutorial, Is.Null);
            Assert.That(fixture.BlockedMessages, Is.Empty, "An installed knob must not produce missing-ladder feedback.");
            Assert.That(fixture.Puzzle("attic_door").IsPuzzleOpen, Is.True);
            fixture.Puzzle("attic_door").ClosePuzzle();
            if (fixture.Dialogue.IsPlaying)
            {
                fixture.FinishDialogue("ch01.room.door_miss");
            }
        }
    }

    private void AssertMemoryAcquired(string ruleId)
    {
        AlbumMemoryDefinition memory = fixture.Rule(ruleId).SuccessActions.Single().AlbumMemory;
        Assert.That(memory, Is.Not.Null, ruleId);
        Assert.That(fixture.Album.IsAcquired(memory), Is.True, ruleId);
    }
}
