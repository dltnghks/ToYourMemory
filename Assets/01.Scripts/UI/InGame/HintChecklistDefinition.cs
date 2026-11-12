using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "ToYourMemory/UI/Hint Checklist", fileName = "HintChecklistDefinition")]
public sealed class HintChecklistDefinition : ScriptableObject
{
    [SerializeField] private string checklistId;
    [SerializeField] private ChapterId chapterId;
    [SerializeField] private List<HintChecklistPage> pages = new List<HintChecklistPage>();

    public ChapterId ChapterId => chapterId;
    public string ChecklistId => checklistId;
    public IReadOnlyList<HintChecklistPage> Pages => pages;

    public int GetPresentedPageIndex(FlowProgressManager flow)
    {
        for (int i = 0; i < pages.Count; i++)
        {
            if (pages[i] == null || pages[i].Entries.Count == 0)
            {
                return i;
            }

            for (int j = 0; j < pages[i].Entries.Count; j++)
            {
                if (flow == null || !flow.WasChecklistEntryPresented(this, pages[i].Entries[j]))
                {
                    return i;
                }
            }
        }

        return pages.Count - 1;
    }

    public int GetCurrentPageIndex(PuzzleProgressManager puzzles, FlowProgressManager flow, InventoryManager inventory)
    {
        for (int i = 0; i < pages.Count; i++)
        {
            if (pages[i] == null || !pages[i].IsCompleted(puzzles, flow, inventory))
            {
                return i;
            }
        }

        return pages.Count - 1;
    }
}

[Serializable]
public sealed class HintChecklistPage
{
    [SerializeField] private List<HintChecklistEntry> entries = new List<HintChecklistEntry>();

    public IReadOnlyList<HintChecklistEntry> Entries => entries;

    public bool IsCompleted(PuzzleProgressManager puzzles, FlowProgressManager flow, InventoryManager inventory)
    {
        if (entries.Count == 0)
        {
            return false;
        }

        for (int i = 0; i < entries.Count; i++)
        {
            if (entries[i] == null || !entries[i].IsCompleted(puzzles, flow, inventory))
            {
                return false;
            }
        }

        return true;
    }
}

public enum HintChecklistConditionType
{
    PuzzleCompleted,
    ItemAcquired,
    DialogueCompleted,
    PuzzleMilestone,
    PuzzleSolved
}

[Serializable]
public sealed class HintChecklistEntry
{
    [SerializeField] private string entryId;
    [SerializeField] private string text;
    [SerializeField] private HintChecklistConditionType conditionType;
    [SerializeField] private PuzzleDefinition puzzle;
    [SerializeField] private ItemDefinition item;
    [SerializeField] private DialogueGroupAsset dialogue;
    [SerializeField] private string milestoneId;

    public string Text => text;
    public string EntryId => entryId;

    public bool IsCompleted(PuzzleProgressManager puzzles, FlowProgressManager flow, InventoryManager inventory)
    {
        switch (conditionType)
        {
            case HintChecklistConditionType.PuzzleCompleted:
                return puzzle != null && puzzles != null &&
                    puzzles.TryGetState(puzzle.PuzzleId, out PuzzleState state) &&
                    (state == PuzzleState.Completed || state == PuzzleState.Rewarded);
            case HintChecklistConditionType.PuzzleSolved:
                return puzzle != null && puzzles != null &&
                    puzzles.TryGetState(puzzle.PuzzleId, out PuzzleState solvedState) &&
                    (solvedState == PuzzleState.Solved || solvedState == PuzzleState.Completed || solvedState == PuzzleState.Rewarded);
            case HintChecklistConditionType.ItemAcquired:
                return item != null && ((flow != null && flow.WasItemAcquired(item)) ||
                    (inventory != null && inventory.HasItem(item)));
            case HintChecklistConditionType.DialogueCompleted:
                return dialogue != null && flow != null && flow.WasDialogueCompleted(dialogue);
            case HintChecklistConditionType.PuzzleMilestone:
                return puzzle != null && flow != null &&
                    flow.WasPuzzleMilestoneCompleted(puzzle.PuzzleId, milestoneId);
            default:
                return false;
        }
    }
}
