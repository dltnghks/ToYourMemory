using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

[Category("CH1")]
public sealed class SebastianHelpDialogueTests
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
    public void CompletedGuide_AllowsRepeatedHelpWithoutDuplicateRewardsOrQueuedDialogue()
    {
        PrepareAfterGuide();
        ItemDefinition handkerchief = fixture.Database.FindEvent("get_handkerchief").ItemDefinition;
        int tutorialCount = fixture.Tutorial.Requests.Count;
        int acquiredEvents = 0;
        EventBus.Subscribe<ItemAcquiredEvent>(_ => acquiredEvents++);
        int startedBefore = fixture.StartedDialogues.Count;

        fixture.ClickSebastian();
        AssertCurrentDialogue("ch01.room.hint");
        ChapterOneSebastianInteractable interactable = fixture.Sebastian.GetComponent<ChapterOneSebastianInteractable>();
        Assert.That(interactable.CanPointerInteract(null), Is.False, "Sebastian is busy while help is playing.");
        interactable.PointerInteract(null);
        AssertCurrentDialogue("ch01.room.hint");
        Assert.That(fixture.StartedDialogues.Count, Is.EqualTo(startedBefore + 1));
        fixture.FinishDialogue("ch01.room.hint");
        Assert.That(fixture.Dialogue.IsPlaying, Is.False, "A click during dialogue must not queue another session.");

        fixture.ClickSebastian();
        AssertCurrentDialogue("ch01.room.hint");
        fixture.FinishDialogue("ch01.room.hint");

        Assert.That(fixture.StartedDialogues.Count(id => id == "ch01.room.hint"), Is.EqualTo(2));
        Assert.That(fixture.Inventory.GetQuantity(handkerchief), Is.EqualTo(1));
        Assert.That(fixture.Inventory.GetQuantity(fixture.Doorknob), Is.Zero);
        Assert.That(acquiredEvents, Is.Zero, "Help must not replay the introduction's item reward.");
        Assert.That(fixture.Tutorial.Requests.Count, Is.EqualTo(tutorialCount));
    }

    [Test]
    public void IntroductionAndTutorial_MustFinishBeforeHelpCanStart()
    {
        PrepareLightRoom();
        fixture.ClickSebastian();
        AssertCurrentDialogue("ch01.room.curtain");
        fixture.FinishDialogue("ch01.room.curtain");
        Assert.That(fixture.Tutorial.PendingTutorial, Is.Not.Null);
        Assert.That(fixture.Tutorial.PendingTutorial.name, Is.EqualTo("CH01_Tutorial_Action"));

        fixture.ClickSebastian();
        Assert.That(fixture.Dialogue.IsPlaying, Is.False, "Help must wait for the tutorial and follow-up dialogue.");
        Assert.That(fixture.Tutorial.PendingTutorial, Is.Not.Null);
        Assert.That(fixture.StartedDialogues, Does.Not.Contain("ch01.room.hint"));

        fixture.ConfirmTutorial("CH01_Tutorial_Action");
        AssertCurrentDialogue("ch01.room.guide_after");
        ChapterOneSebastianInteractable interactable = fixture.Sebastian.GetComponent<ChapterOneSebastianInteractable>();
        interactable.PointerInteract(null);
        AssertCurrentDialogue("ch01.room.guide_after");
        fixture.FinishDialogue("ch01.room.guide_after");

        fixture.ClickSebastian();
        AssertCurrentDialogue("ch01.room.hint");
    }

    [TestCase(true, "ch01.room.repair_suit")]
    [TestCase(false, "ch01.room.repair_suit_fail")]
    public void OwnedSuit_InspectionTakesPriorityOverRepeatableHelp(bool correct, string expectedDialogue)
    {
        PrepareAfterGuide();
        fixture.SeedPuzzleState("attic_repair", PuzzleState.Completed);
        fixture.SeedSuit(correct);

        fixture.ClickSebastian();

        AssertCurrentDialogue(expectedDialogue);
        Assert.That(fixture.StartedDialogues, Does.Not.Contain("ch01.room.hint"));
        fixture.FinishDialogue(expectedDialogue);
        if (correct)
        {
            Assert.That(fixture.Inventory.GetQuantity(fixture.Doorknob), Is.EqualTo(1));
            Assert.That(fixture.ChapterFlow.CanTalkToSebastian, Is.False);
            ChapterOneSebastianInteractable interactable = fixture.Sebastian.GetComponent<ChapterOneSebastianInteractable>();
            Assert.That(interactable.CanPointerInteract(null), Is.False);
            interactable.PointerInteract(null);
            Assert.That(fixture.Dialogue.IsPlaying, Is.False);
            Assert.That(fixture.Inventory.GetQuantity(fixture.Doorknob), Is.EqualTo(1));
        }
        else
        {
            Assert.That(fixture.Puzzle("attic_repair").State, Is.EqualTo(PuzzleState.Available));
            Assert.That(fixture.Inventory.HasItem(fixture.InspectedSuit), Is.False);
            fixture.ClickSebastian();
            AssertCurrentDialogue("ch01.room.hint");
        }
    }

    [Test]
    public void PreviouslyCompletedGuide_SaveRoundTripRestoresRepeatableHelp()
    {
        PrepareAfterGuide();
        DialogueGroupAsset guide = fixture.Database.FindGroup("ch01.room.guide_after");
        Assert.That(fixture.FlowProgress.WasDialogueCompleted(guide), Is.True);
        GameSaveData saved = new GameSaveData();
        fixture.FlowProgress.CaptureState(saved);
        Assert.That(saved.completedDialogues, Does.Contain(guide.GroupId));
        Assert.That(saved.flows.SelectMany(flow => flow.executedRules), Does.Not.Contain("ch01.sebastian.help"),
            "A repeatable help rule must not require a new saved rule or flag.");
        string json = JsonUtility.ToJson(saved);

        fixture.FlowProgress.ClearAll();
        Assert.That(fixture.FlowProgress.WasDialogueCompleted(guide), Is.False);
        FieldInfo executedField = typeof(FlowSystem).GetField("executedRuleIds", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.That(executedField, Is.Not.Null);
        ((HashSet<string>)executedField.GetValue(fixture.Flow)).Clear();

        SaveAssetCatalog catalog = CreateFixtureCatalog(saved);
        try
        {
            fixture.FlowProgress.RestoreState(JsonUtility.FromJson<GameSaveData>(json), catalog);
        }
        finally
        {
            Object.DestroyImmediate(catalog);
        }

        Assert.That(fixture.FlowProgress.WasDialogueCompleted(guide), Is.True);
        Assert.That(fixture.FlowProgress.WasExecuted(fixture.Flow.Definition, "ch01.sebastian.introduction"), Is.True);
        fixture.ClickSebastian();
        AssertCurrentDialogue("ch01.room.hint");
        fixture.FinishDialogue("ch01.room.hint");
        fixture.ClickSebastian();
        AssertCurrentDialogue("ch01.room.hint");
    }

    private void PrepareLightRoom()
    {
        fixture.StartChapter();
        fixture.FinishDialogue(fixture.Rule("ch01.scene.dark").SuccessActions.Single().DialogueGroup.GroupId);
        fixture.ConfirmTutorial("CH01_Tutorial_Move");
        fixture.ConfirmTutorial("CH01_Tutorial_Move");
        fixture.CompletePuzzle("attic_curtains");
    }

    private void PrepareAfterGuide()
    {
        PrepareLightRoom();
        fixture.ClickSebastian();
        fixture.FinishDialogue("ch01.room.curtain");
        fixture.ConfirmTutorial("CH01_Tutorial_Action");
        fixture.FinishDialogue("ch01.room.guide_after");
    }

    private void AssertCurrentDialogue(string groupId)
    {
        Assert.That(fixture.Dialogue.CurrentGroup, Is.Not.Null);
        Assert.That(fixture.Dialogue.CurrentGroup.GroupId, Is.EqualTo(groupId));
    }

    private SaveAssetCatalog CreateFixtureCatalog(GameSaveData saved)
    {
        SaveAssetCatalog defaults = SaveAssetCatalog.GetDefault();
        Assert.That(defaults, Is.Not.Null);
        SaveAssetCatalog catalog = ScriptableObject.CreateInstance<SaveAssetCatalog>();
        SerializedObject settings = new SerializedObject(catalog);
        SetReferences(settings.FindProperty("flows"), new Object[] { fixture.Flow.Definition });
        SetReferences(settings.FindProperty("items"), saved.acquiredItems.Select(id => defaults.GetItem(id)).Cast<Object>().ToArray());
        SetReferences(settings.FindProperty("dialogues"), saved.completedDialogues.Select(id => fixture.Database.FindGroup(id)).Cast<Object>().ToArray());
        SetReferences(settings.FindProperty("flags"), saved.flows.SelectMany(flow => flow.flags)
            .Select(flag => defaults.GetFlag(flag.flagId)).Distinct().Cast<Object>().ToArray());
        settings.ApplyModifiedPropertiesWithoutUndo();
        return catalog;
    }

    private static void SetReferences(SerializedProperty property, Object[] values)
    {
        Assert.That(property, Is.Not.Null);
        property.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++)
        {
            Assert.That(values[i], Is.Not.Null, property.name + " contains an unresolved saved ID.");
            property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }
    }
}
