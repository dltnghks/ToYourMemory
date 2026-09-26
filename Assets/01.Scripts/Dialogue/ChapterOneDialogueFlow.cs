using UnityEngine;

[DisallowMultipleComponent]
public sealed class ChapterOneDialogueFlow : MonoBehaviour
{
    private const string CurtainPuzzleId = "attic_curtains";
    private const string DoorPuzzleId = "attic_door";
    private const string RepairPuzzleId = "attic_repair";

    private bool hasShownDoorIntroduction;

    private void OnEnable()
    {
        EventBus.Subscribe<PuzzleStartedEvent>(HandlePuzzleStarted);
        EventBus.Subscribe<PuzzleCompletedEvent>(HandlePuzzleCompleted);
        EventBus.Subscribe<PuzzleStateChangedEvent>(HandlePuzzleStateChanged);
    }

    private void OnDisable()
    {
        EventBus.Unsubscribe<PuzzleStartedEvent>(HandlePuzzleStarted);
        EventBus.Unsubscribe<PuzzleCompletedEvent>(HandlePuzzleCompleted);
        EventBus.Unsubscribe<PuzzleStateChangedEvent>(HandlePuzzleStateChanged);
    }

    private void HandlePuzzleStarted(PuzzleStartedEvent eventData)
    {
        if (eventData.PuzzleId != DoorPuzzleId || hasShownDoorIntroduction)
        {
            return;
        }

        hasShownDoorIntroduction = true;
        PlayDialogue("ch01.room.door");
    }

    private void HandlePuzzleCompleted(PuzzleCompletedEvent eventData)
    {
        if (eventData.PuzzleId == CurtainPuzzleId)
        {
            PlayDialogue("ch01.room.guide_after");
        }
        else if (eventData.PuzzleId == RepairPuzzleId)
        {
            PlayDialogue("ch01.room.repair_suit");
        }
    }

    private void HandlePuzzleStateChanged(PuzzleStateChangedEvent eventData)
    {
        if (eventData.Puzzle == null ||
            eventData.Puzzle.PuzzleId != DoorPuzzleId ||
            eventData.PreviousState != PuzzleState.InProgress ||
            eventData.CurrentState != PuzzleState.Available)
        {
            return;
        }

        PlayDialogue("ch01.room.door_miss");
    }

    private void PlayDialogue(string groupId)
    {
        DialogueManager dialogueManager = GameServices.Dialogue;
        if (dialogueManager == null || !dialogueManager.Play(groupId))
        {
            Debug.LogWarning("[ChapterOneDialogueFlow] Could not start dialogue group: " + groupId, this);
        }
    }
}