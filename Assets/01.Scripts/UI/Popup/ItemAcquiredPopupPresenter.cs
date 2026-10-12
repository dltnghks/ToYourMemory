using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class ItemAcquiredPopupPresenter : UIPresenterBase
{
    private readonly struct PendingAcquisition
    {
        public PendingAcquisition(ItemAcquiredEvent acquiredEvent)
        {
            Event = acquiredEvent;
            PuzzleController puzzle = acquiredEvent.Source as PuzzleController;
            WaitingPuzzle = puzzle != null && puzzle.Definition != null &&
                puzzle.Definition.ShowItemPopupAfterAutoClose && puzzle.IsSolved && puzzle.IsPuzzleOpen
                ? puzzle
                : null;
        }

        public ItemAcquiredEvent Event { get; }
        private PuzzleController WaitingPuzzle { get; }
        public bool IsWaitingForPuzzleClose => WaitingPuzzle != null && WaitingPuzzle.IsPuzzleOpen;
    }

    private readonly Queue<PendingAcquisition> pendingAcquisitions = new Queue<PendingAcquisition>();
    private ItemAcquiredPopup activePopup;
    private DialogueManager suppressedDialogue;
    private Coroutine popupWaitRoutine;

    private void OnEnable()
    {
        EventBus.Subscribe<ItemAcquiredEvent>(HandleItemAcquired);
        EventBus.Subscribe<DialogueStartedEvent>(HandleDialogueStarted);
    }

    private void OnDisable()
    {
        EventBus.Unsubscribe<ItemAcquiredEvent>(HandleItemAcquired);
        EventBus.Unsubscribe<DialogueStartedEvent>(HandleDialogueStarted);
        pendingAcquisitions.Clear();

        if (popupWaitRoutine != null)
        {
            StopCoroutine(popupWaitRoutine);
            popupWaitRoutine = null;
        }

        activePopup = null;
        RestoreDialogue();
    }

    private void HandleDialogueStarted(DialogueStartedEvent startedEvent)
    {
        if (activePopup != null && activePopup.IsOpen)
        {
            SuppressDialogue();
        }
    }

    private void LateUpdate()
    {
        if (pendingAcquisitions.Count > 0)
        {
            TryShowNextPopup();
        }
    }

    private void HandleItemAcquired(ItemAcquiredEvent acquiredEvent)
    {
        if (acquiredEvent.Item == null || acquiredEvent.Quantity <= 0)
        {
            return;
        }

        pendingAcquisitions.Enqueue(new PendingAcquisition(acquiredEvent));
        TryShowNextPopup();
    }

    private void TryShowNextPopup()
    {
        if (Manager == null || activePopup != null || pendingAcquisitions.Count == 0)
        {
            return;
        }

        // Runner closure is acknowledged after the puzzle popup's hide transition.
        if (pendingAcquisitions.Peek().IsWaitingForPuzzleClose)
        {
            return;
        }

        ItemAcquiredEvent acquiredEvent = pendingAcquisitions.Dequeue().Event;
        activePopup = Manager.GetPopup<ItemAcquiredPopup>();
        if (activePopup == null)
        {
            return;
        }

        CancelPuzzleItemUse();
        activePopup.SetItem(acquiredEvent.Item, acquiredEvent.Quantity);
        SuppressDialogue();
        Manager.OpenPopup(activePopup);
        activePopup.transform.SetParent(Manager.RootCanvas.transform, false);
        activePopup.transform.SetAsLastSibling();
        popupWaitRoutine = StartCoroutine(WaitForPopupClose(activePopup));
    }

    private void CancelPuzzleItemUse()
    {
        RectTransform popupRoot = Manager.PopupRoot;
        if (popupRoot == null)
        {
            return;
        }

        PuzzlePopupBase[] puzzlePopups = popupRoot.GetComponentsInChildren<PuzzlePopupBase>(false);
        for (int i = 0; i < puzzlePopups.Length; i++)
        {
            if (puzzlePopups[i].IsOpen)
            {
                puzzlePopups[i].GetComponent<PuzzleItemUseController>()?.CancelUse();
            }
        }
    }

    private void SuppressDialogue()
    {
        DialogueManager dialogueManager = GameServices.Dialogue;
        if (dialogueManager == null || !dialogueManager.IsPlaying)
        {
            return;
        }

        if (suppressedDialogue != null && suppressedDialogue != dialogueManager)
        {
            suppressedDialogue.SetPresentationSuppressed(false);
        }

        suppressedDialogue = dialogueManager;
        suppressedDialogue.SetPresentationSuppressed(true);
    }

    private void RestoreDialogue()
    {
        if (suppressedDialogue != null)
        {
            suppressedDialogue.SetPresentationSuppressed(false);
        }

        suppressedDialogue = null;
    }

    private IEnumerator WaitForPopupClose(ItemAcquiredPopup popup)
    {
        while (popup != null && popup.IsOpen)
        {
            yield return null;
        }

        popupWaitRoutine = null;
        activePopup = null;
        TryShowNextPopup();
        if (activePopup == null)
        {
            RestoreDialogue();
        }
    }
}
