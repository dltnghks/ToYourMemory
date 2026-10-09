using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class ItemAcquiredPopupPresenter : UIPresenterBase
{
    private readonly Queue<ItemAcquiredEvent> pendingAcquisitions = new Queue<ItemAcquiredEvent>();
    private ItemAcquiredPopup activePopup;
    private Coroutine popupWaitRoutine;

    private void OnEnable()
    {
        EventBus.Subscribe<ItemAcquiredEvent>(HandleItemAcquired);
    }

    private void OnDisable()
    {
        EventBus.Unsubscribe<ItemAcquiredEvent>(HandleItemAcquired);
        pendingAcquisitions.Clear();

        if (popupWaitRoutine != null)
        {
            StopCoroutine(popupWaitRoutine);
            popupWaitRoutine = null;
        }

        activePopup = null;
    }

    private void HandleItemAcquired(ItemAcquiredEvent acquiredEvent)
    {
        if (acquiredEvent.Item == null || acquiredEvent.Quantity <= 0)
        {
            return;
        }

        pendingAcquisitions.Enqueue(acquiredEvent);
        TryShowNextPopup();
    }

    private void TryShowNextPopup()
    {
        if (Manager == null || activePopup != null || pendingAcquisitions.Count == 0)
        {
            return;
        }

        ItemAcquiredEvent acquiredEvent = pendingAcquisitions.Dequeue();
        activePopup = Manager.GetPopup<ItemAcquiredPopup>();
        if (activePopup == null)
        {
            return;
        }

        CancelPuzzleItemUse();
        activePopup.SetItem(acquiredEvent.Item, acquiredEvent.Quantity);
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

    private IEnumerator WaitForPopupClose(ItemAcquiredPopup popup)
    {
        while (popup != null && popup.IsOpen)
        {
            yield return null;
        }

        popupWaitRoutine = null;
        activePopup = null;
        TryShowNextPopup();
    }
}
