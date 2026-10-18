using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class FlowProgressManager : MonoBehaviour
{
    private readonly Dictionary<FlowDefinition, HashSet<string>> executedRules =
        new Dictionary<FlowDefinition, HashSet<string>>();
    private readonly Dictionary<FlowDefinition, Dictionary<FlowFlagKey, bool>> flags =
        new Dictionary<FlowDefinition, Dictionary<FlowFlagKey, bool>>();
    private readonly HashSet<ItemDefinition> acquiredItems = new HashSet<ItemDefinition>();
    private readonly HashSet<DialogueGroupAsset> completedDialogues = new HashSet<DialogueGroupAsset>();
    private readonly Dictionary<string, HashSet<string>> completedMilestones =
        new Dictionary<string, HashSet<string>>();
    private readonly Dictionary<HintChecklistDefinition, HashSet<HintChecklistEntry>> presentedChecklistEntries =
        new Dictionary<HintChecklistDefinition, HashSet<HintChecklistEntry>>();

    public bool WasChecklistEntryPresented(HintChecklistDefinition definition, HintChecklistEntry entry)
    {
        return definition != null && entry != null &&
            presentedChecklistEntries.TryGetValue(definition, out HashSet<HintChecklistEntry> entries) &&
            entries.Contains(entry);
    }

    public void MarkChecklistEntryPresented(HintChecklistDefinition definition, HintChecklistEntry entry)
    {
        if (definition == null || entry == null)
        {
            return;
        }

        if (!presentedChecklistEntries.TryGetValue(definition, out HashSet<HintChecklistEntry> entries))
        {
            entries = new HashSet<HintChecklistEntry>();
            presentedChecklistEntries.Add(definition, entries);
        }

        if (entries.Add(entry))
        {
            PlaytestLog.Record(PlaytestEventNames.HintCheckPresented, definition, targetId: entry.EntryId);
            EventBus.Publish(new SessionProgressChangedEvent());
        }
    }

    private void OnEnable()
    {
        EventBus.Subscribe<ItemAcquiredEvent>(HandleItemAcquired);
        EventBus.Subscribe<DialogueFinishedEvent>(HandleDialogueFinished);
    }

    private void OnDisable()
    {
        EventBus.Unsubscribe<ItemAcquiredEvent>(HandleItemAcquired);
        EventBus.Unsubscribe<DialogueFinishedEvent>(HandleDialogueFinished);
    }

    public bool WasItemAcquired(ItemDefinition item)
    {
        return item != null && acquiredItems.Contains(item);
    }

    public bool WasDialogueCompleted(DialogueGroupAsset dialogue)
    {
        return dialogue != null && completedDialogues.Contains(dialogue);
    }

    public bool WasPuzzleMilestoneCompleted(string puzzleId, string milestoneId)
    {
        return !string.IsNullOrWhiteSpace(puzzleId) && !string.IsNullOrWhiteSpace(milestoneId) &&
            completedMilestones.TryGetValue(puzzleId, out HashSet<string> milestones) &&
            milestones.Contains(milestoneId);
    }

    public void MarkPuzzleMilestoneCompleted(string puzzleId, string milestoneId)
    {
        if (string.IsNullOrWhiteSpace(puzzleId) || string.IsNullOrWhiteSpace(milestoneId))
        {
            return;
        }

        if (!completedMilestones.TryGetValue(puzzleId, out HashSet<string> milestones))
        {
            milestones = new HashSet<string>();
            completedMilestones.Add(puzzleId, milestones);
        }

        if (milestones.Add(milestoneId))
        {
            PlaytestLog.Record(PlaytestEventNames.PuzzleMilestone, this, puzzleId: puzzleId, targetId: milestoneId);
            PublishChanged();
        }
    }

    public bool WasExecuted(FlowDefinition definition, string ruleId)
    {
        return definition != null && !string.IsNullOrWhiteSpace(ruleId) &&
            executedRules.TryGetValue(definition, out HashSet<string> ruleIds) &&
            ruleIds.Contains(ruleId);
    }

    public void MarkExecuted(FlowDefinition definition, string ruleId)
    {
        if (definition == null || string.IsNullOrWhiteSpace(ruleId))
        {
            return;
        }

        if (!executedRules.TryGetValue(definition, out HashSet<string> ruleIds))
        {
            ruleIds = new HashSet<string>();
            executedRules.Add(definition, ruleIds);
        }

        if (ruleIds.Add(ruleId)) { EventBus.Publish(new SessionProgressChangedEvent()); }
    }

    public bool GetFlag(FlowDefinition definition, FlowFlagKey flagKey)
    {
        return definition != null && flagKey != null &&
            flags.TryGetValue(definition, out Dictionary<FlowFlagKey, bool> values) &&
            values.TryGetValue(flagKey, out bool value) && value;
    }

    public void SetFlag(FlowDefinition definition, FlowFlagKey flagKey, bool value)
    {
        if (definition == null || flagKey == null)
        {
            return;
        }

        if (!flags.TryGetValue(definition, out Dictionary<FlowFlagKey, bool> values))
        {
            values = new Dictionary<FlowFlagKey, bool>();
            flags.Add(definition, values);
        }

        if (values.TryGetValue(flagKey, out bool previous) && previous == value) { return; }
        values[flagKey] = value;
        PlaytestLog.Record(PlaytestEventNames.FlowFlagChanged, definition, targetId: flagKey.FlagId, value: value.ToString());
        EventBus.Publish(new SessionProgressChangedEvent());
    }

    public void ClearAll()
    {
        executedRules.Clear();
        flags.Clear();
        acquiredItems.Clear();
        completedDialogues.Clear();
        completedMilestones.Clear();
        presentedChecklistEntries.Clear();
        PublishChanged(true);
    }

    private void HandleItemAcquired(ItemAcquiredEvent eventData)
    {
        if (eventData.Item != null && acquiredItems.Add(eventData.Item))
        {
            PublishChanged();
        }
    }

    private void HandleDialogueFinished(DialogueFinishedEvent eventData)
    {
        if (eventData.Group != null && completedDialogues.Add(eventData.Group))
        {
            PublishChanged();
        }
    }

    private void PublishChanged(bool isReset = false)
    {
        EventBus.Publish(new FlowProgressChangedEvent(this, isReset));
        EventBus.Publish(new SessionProgressChangedEvent());
    }

    public void CaptureState(GameSaveData data)
    {
        data.acquiredItems = new List<string>();
        data.completedDialogues = new List<string>();
        data.milestones = new List<GameSaveData.Milestone>();
        data.presentedChecklistEntries = new List<GameSaveData.ChecklistEntry>();
        Dictionary<FlowDefinition, GameSaveData.FlowProgress> savedFlows = new Dictionary<FlowDefinition, GameSaveData.FlowProgress>();
        foreach (KeyValuePair<FlowDefinition, HashSet<string>> pair in executedRules)
        {
            savedFlows.Add(pair.Key, new GameSaveData.FlowProgress { flowId = pair.Key.FlowId, executedRules = new List<string>(pair.Value) });
        }
        foreach (KeyValuePair<FlowDefinition, Dictionary<FlowFlagKey, bool>> pair in flags)
        {
            if (!savedFlows.TryGetValue(pair.Key, out GameSaveData.FlowProgress saved))
            {
                saved = new GameSaveData.FlowProgress { flowId = pair.Key.FlowId };
                savedFlows.Add(pair.Key, saved);
            }
            foreach (KeyValuePair<FlowFlagKey, bool> flag in pair.Value)
            {
                saved.flags.Add(new GameSaveData.Flag { flagId = flag.Key.FlagId, value = flag.Value });
            }
        }
        data.flows = new List<GameSaveData.FlowProgress>(savedFlows.Values);
        foreach (ItemDefinition item in acquiredItems) { data.acquiredItems.Add(item.ItemId); }
        foreach (DialogueGroupAsset dialogue in completedDialogues) { data.completedDialogues.Add(dialogue.GroupId); }
        foreach (KeyValuePair<string, HashSet<string>> pair in completedMilestones)
        {
            data.milestones.Add(new GameSaveData.Milestone { puzzleId = pair.Key, completedIds = new List<string>(pair.Value) });
        }
        foreach (KeyValuePair<HintChecklistDefinition, HashSet<HintChecklistEntry>> pair in presentedChecklistEntries)
        {
            foreach (HintChecklistEntry entry in pair.Value)
            {
                data.presentedChecklistEntries.Add(new GameSaveData.ChecklistEntry { checklistId = pair.Key.ChecklistId, entryId = entry.EntryId });
            }
        }
    }

    public void RestoreState(GameSaveData data, SaveAssetCatalog catalog)
    {
        // SaveDataValidator resolves every ID before the session is replaced.
        executedRules.Clear();
        flags.Clear();
        acquiredItems.Clear();
        completedDialogues.Clear();
        completedMilestones.Clear();
        presentedChecklistEntries.Clear();
        foreach (GameSaveData.FlowProgress saved in data.flows)
        {
            FlowDefinition definition = catalog.GetFlow(saved.flowId);
            executedRules.Add(definition, new HashSet<string>(saved.executedRules));
            Dictionary<FlowFlagKey, bool> values = new Dictionary<FlowFlagKey, bool>();
            foreach (GameSaveData.Flag flag in saved.flags) { values.Add(catalog.GetFlag(flag.flagId), flag.value); }
            flags.Add(definition, values);
        }
        foreach (string id in data.acquiredItems) { acquiredItems.Add(catalog.GetItem(id)); }
        foreach (string id in data.completedDialogues) { completedDialogues.Add(catalog.GetDialogue(id)); }
        foreach (GameSaveData.Milestone milestone in data.milestones) { completedMilestones.Add(milestone.puzzleId, new HashSet<string>(milestone.completedIds)); }
        foreach (GameSaveData.ChecklistEntry saved in data.presentedChecklistEntries)
        {
            HintChecklistDefinition definition = catalog.GetChecklist(saved.checklistId);
            if (!presentedChecklistEntries.TryGetValue(definition, out HashSet<HintChecklistEntry> entries))
            {
                entries = new HashSet<HintChecklistEntry>();
                presentedChecklistEntries.Add(definition, entries);
            }
            entries.Add(catalog.GetChecklistEntry(saved.checklistId, saved.entryId));
        }
    }
}
