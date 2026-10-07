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

        entries.Add(entry);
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

        ruleIds.Add(ruleId);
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

        values[flagKey] = value;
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
    }
}
