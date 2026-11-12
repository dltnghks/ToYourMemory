using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[Category("CH1")]
public sealed class ChapterOneContentTests
{
    [TestCase("ch01.mailo_room.wakeup")]
    [TestCase("ch01.room.dark")]
    [TestCase("ch01.room.curtain")]
    [TestCase("ch01.room.guide_after")]
    [TestCase("ch01.room.hint")]
    [TestCase("ch01.room.repair_suit")]
    [TestCase("ch01.room.repair_suit_fail")]
    [TestCase("ch01.room.door")]
    [TestCase("ch01.room.door_miss")]
    public void RequiredDialogueGroups_HavePlayableLines(string groupId)
    {
        DialogueDatabase database = ChapterOneFlowTestFixture.LoadAsset<DialogueDatabase>(ChapterOneFlowTestFixture.DatabasePath);
        DialogueGroupAsset group = database.FindGroup(groupId);
        Assert.That(group, Is.Not.Null, "Missing CH1 dialogue: " + groupId);
        Assert.That(group.Lines, Is.Not.Empty, "DialogueManager rejects empty dialogue groups: " + groupId);
        Assert.That(group.Lines.All(line => line != null && !string.IsNullOrWhiteSpace(line.Text)), Is.True,
            "CH1 dialogue contains an empty line: " + groupId);
    }

    [Test]
    public void ActionTutorial_HasOneSourceAndAConfirmationGatedFollowup()
    {
        FlowDefinition flow = ChapterOneFlowTestFixture.LoadAsset<FlowDefinition>(ChapterOneFlowTestFixture.FlowPath);
        FlowRule rule = flow.Rules.Single(r => r.RuleId == "ch01.curtain.guide_after");
        FlowAction followup = rule.SuccessActions.Single(a => a.Type == FlowActionType.ShowTutorialThenDialogue);
        Assert.That(followup.TutorialDefinition, Is.Not.Null);
        Assert.That(followup.FollowupDialogueGroup, Is.Not.Null);
        Assert.That(followup.FollowupDialogueGroup.GroupId, Is.EqualTo("ch01.room.guide_after"));
        DialogueGroupAsset introduction = rule.Trigger.DialogueGroup;
        Assert.That(introduction, Is.Not.Null);
        int lineSources = introduction.Lines.Count(line => line.EventDefinition != null &&
            line.EventDefinition.EventType == DialogueEventType.ShowTutorial &&
            line.EventDefinition.TutorialDefinition == followup.TutorialDefinition);
        int flowSources = flow.Rules.Where(r => r.Trigger.Type == FlowTriggerType.DialogueFinished && r.Trigger.DialogueGroup == introduction)
            .Sum(r => r.SuccessActions.Count(a => a.Type == FlowActionType.ShowTutorialThenDialogue && a.TutorialDefinition == followup.TutorialDefinition));

        Assert.That(lineSources + flowSources, Is.EqualTo(1),
            "The action tutorial is requested by both the introduction's line event and Flow. Keep one source so it opens once.");
    }

    [Test]
    public void RepairReward_UsesTheSameSuitAssetAsSebastianInspection()
    {
        Scene preview = EditorSceneManager.OpenPreviewScene(ChapterOneFlowTestFixture.ScenePath);
        try
        {
            ChapterOneDialogueFlow extension = Components<ChapterOneDialogueFlow>(preview).Single();
            ItemDefinition inspectedSuit = ChapterOneFlowTestFixture.ReadReference(extension, "repairedSuitItem") as ItemDefinition;
            RepairPuzzleDefinition repair = ChapterOneFlowTestFixture.ReadReference(extension, "repairPuzzleDefinition") as RepairPuzzleDefinition;
            FlowDefinition flow = ChapterOneFlowTestFixture.LoadAsset<FlowDefinition>(ChapterOneFlowTestFixture.FlowPath);
            ItemDefinition flowSuit = flow.Rules.Single(r => r.RuleId == "ch01.sebastian.repair_success").Conditions
                .Single(c => c.Type == FlowConditionType.ItemOwned).ItemDefinition;

            Assert.That(inspectedSuit, Is.Not.Null);
            Assert.That(inspectedSuit.ItemId, Is.EqualTo("attic_repaired_suit"), "The canonical CH1 repaired suit item must be attic_repaired_suit.");
            Assert.That(repair, Is.Not.Null);
            Assert.That(flowSuit, Is.SameAs(inspectedSuit), "Flow and Sebastian must inspect the same suit SO.");
            Assert.That(repair.Rewards.Any(r => r.Item == inspectedSuit), Is.True,
                "The repair reward is a different SO from the suit required by Sebastian. Matching ItemId strings are insufficient.");

            GameObject sebastian = ChapterOneFlowTestFixture.ReadReference(extension, "sebastian") as GameObject;
            GameObject casual = ChapterOneFlowTestFixture.ReadReference(extension, "sebastianCasualAttire") as GameObject;
            GameObject formal = ChapterOneFlowTestFixture.ReadReference(extension, "sebastianFormalAttire") as GameObject;
            FlowActionKey dressAction = ChapterOneFlowTestFixture.ReadReference(extension, "dressSebastianAction") as FlowActionKey;
            Assert.That(sebastian, Is.Not.Null);
            Assert.That(casual, Is.Not.Null);
            Assert.That(formal, Is.Not.Null);
            Assert.That(casual.transform.IsChildOf(sebastian.transform), Is.True);
            Assert.That(formal.transform.IsChildOf(sebastian.transform), Is.True);
            Assert.That(formal.name, Is.EqualTo("CH01_NPC_Sebastian_Formal_Attire"));
            Assert.That(casual.activeSelf, Is.True);
            Assert.That(formal.activeSelf, Is.False);
            Assert.That(ChapterOneFlowTestFixture.ReadReference(extension, "repairedSuitAcceptedFlag"), Is.Not.Null);
            Assert.That(dressAction, Is.Not.Null);
            Assert.That(flow.Rules.Single(r => r.RuleId == "ch01.sebastian.repair_success").SuccessActions
                .Any(a => a.Type == FlowActionType.Invoke && a.ActionKey == dressAction), Is.True);
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(preview);
        }
    }

    [Test]
    public void LadderCompletion_GrantsTheItemWhosePlacementUnlocksDoorFlow()
    {
        FlowDefinition flow = ChapterOneFlowTestFixture.LoadAsset<FlowDefinition>(ChapterOneFlowTestFixture.FlowPath);
        GameObject currentMap = ChapterOneFlowTestFixture.LoadAsset<GameObject>("Assets/04.Prefabs/Chapter01/CH01_Map.prefab");
        ChapterOneLadderPlacement placement = currentMap.GetComponentInChildren<ChapterOneLadderPlacement>(true);
        ItemDefinition ladderItem = ChapterOneFlowTestFixture.ReadReference(placement, "ladderItem") as ItemDefinition;
        FlowFlagKey placedFlag = ChapterOneFlowTestFixture.ReadReference(placement, "ladderPlacedFlag") as FlowFlagKey;
        Assert.That(ladderItem, Is.Not.Null);
        Assert.That(placedFlag, Is.Not.Null);
        FlowRule access = flow.Rules.Single(r => r.RuleId == "ch01.door.access");
        Assert.That(access.ExecutionPolicy, Is.EqualTo(FlowExecutionPolicy.Repeatable));
        Assert.That(access.Conditions.Any(c => c.Type == FlowConditionType.FlagValue && c.FlagKey == placedFlag && c.FlagValue), Is.True);
        GameObject map = ChapterOneFlowTestFixture.LoadAsset<GameObject>(ChapterOneFlowTestFixture.MapPath);
        PuzzleDefinition ladder = map.GetComponentsInChildren<PuzzleController>(true).Single(p => p.PuzzleId == "attic_ladder").Definition;

        Assert.That(ladder.Rewards.Any(r => r.Item == ladderItem), Is.True,
            "Ladder completion must grant the item used by world ladder placement.");
    }

    [Test]
    public void MusicBoxChart_HasNotesInsideItsAssignedSong()
    {
        GameObject map = ChapterOneFlowTestFixture.LoadAsset<GameObject>(ChapterOneFlowTestFixture.MapPath);
        PuzzleDefinition definition = map.GetComponentsInChildren<PuzzleController>(true).Single(p => p.PuzzleId == "attic_musicbox").Definition;
        MusicBoxPuzzlePopup popup = definition.PopupPrefab as MusicBoxPuzzlePopup;
        Assert.That(popup, Is.Not.Null);
        MusicBoxRhythmChart chart = popup.RhythmChart;
        Assert.That(chart, Is.Not.Null);
        Assert.That(chart.MusicClip, Is.Not.Null);
        Assert.That(chart.NoteTimes, Is.Not.Empty, "An empty rhythm chart makes StartPlayback return without playing the puzzle.");
        float previous = float.NegativeInfinity;
        for (int i = 0; i < chart.NoteTimes.Count; i++)
        {
            float time = chart.NoteTimes[i];
            Assert.That(float.IsNaN(time) || float.IsInfinity(time), Is.False, "Invalid note value at index " + i);
            Assert.That(time, Is.GreaterThanOrEqualTo(0f).And.LessThan(chart.MusicClip.length),
                "Note " + (i + 1) + " lies outside the " + chart.MusicClip.length + "s song.");
            Assert.That(time, Is.GreaterThanOrEqualTo(previous), "Chart notes must be sorted.");
            previous = time;
        }
    }

    [Test]
    public void ChapterDialogueEvents_AreRegisteredAndHaveRequiredPayloads()
    {
        DialogueDatabase database = ChapterOneFlowTestFixture.LoadAsset<DialogueDatabase>(ChapterOneFlowTestFixture.DatabasePath);
        foreach (DialogueGroupAsset group in database.Groups.Where(g => g != null && g.GroupId.StartsWith("ch01.")))
        {
            foreach (DialogueLineDefinition line in group.Lines.Where(l => l.EventDefinition != null))
            {
                DialogueEventDefinition effect = line.EventDefinition;
                Assert.That(database.Events.Contains(effect), Is.True, group.GroupId + "/" + line.DialogueId);
                if (effect.EventType == DialogueEventType.AcquireItem)
                {
                    Assert.That(effect.ItemDefinition, Is.Not.Null, effect.EventId);
                }
                else if (effect.EventType == DialogueEventType.ShowTutorial)
                {
                    Assert.That(effect.TutorialDefinition, Is.Not.Null, effect.EventId);
                    Assert.That(effect.TutorialDefinition.PopupPrefab, Is.Not.Null, effect.EventId);
                }
            }
        }
    }

    [Test]
    public void ChapterScene_WiresFlowActorsTutorialBindingsAndRewards()
    {
        Scene preview = EditorSceneManager.OpenPreviewScene(ChapterOneFlowTestFixture.ScenePath);
        try
        {
            FlowSystem flow = Components<FlowSystem>(preview).Single();
            ChapterOneDialogueFlow extension = Components<ChapterOneDialogueFlow>(preview).Single();
            Assert.That(flow.Definition, Is.SameAs(ChapterOneFlowTestFixture.LoadAsset<FlowDefinition>(ChapterOneFlowTestFixture.FlowPath)));
            Assert.That(ChapterOneFlowTestFixture.ReadReference(flow, "extensionBehaviour"), Is.SameAs(extension));
            Transform[] transforms = Components<Transform>(preview);
            Assert.That(transforms.Count(t => t.name == "Sebastian"), Is.EqualTo(1));
            Assert.That(Components<PlayerStateController>(preview).Any(player => player.CompareTag("Player")), Is.True,
                "The chapter player actor is missing.");
            Assert.That(Components<DialogueItemRewardReceiver>(preview).Length, Is.EqualTo(1));
            ChapterOneTutorialPresenter tutorial = Components<ChapterOneTutorialPresenter>(preview).Single();
            DialogueEffectBinding[] bindings = Components<DialogueEffectBinding>(preview);
            foreach (string eventId in new[] { "show_tutorial_move", "show_tutorial_action", "show_tutorial_inventory" })
            {
                DialogueEffectBinding binding = bindings.Single(b => b.EventDefinition != null && b.EventDefinition.EventId == eventId);
                Assert.That(binding.TryGetConfigurationError(out string error), Is.False, error);
                SerializedProperty receivers = new SerializedObject(binding).FindProperty("receivers");
                Assert.That(Enumerable.Range(0, receivers.arraySize).Any(i => receivers.GetArrayElementAtIndex(i).objectReferenceValue == tutorial), Is.True, eventId);
            }

            foreach (PuzzleInteractable interaction in Components<PuzzleInteractable>(preview))
            {
                Assert.That(interaction.PuzzleController, Is.Not.Null, interaction.name);
                Assert.That(interaction.FlowObjectDefinition, Is.Not.Null, "Missing pre-curtain flow gate: " + interaction.name);
            }
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(preview);
        }
    }

    private static T[] Components<T>(Scene scene) where T : Component
    {
        return scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true)).ToArray();
    }
}
