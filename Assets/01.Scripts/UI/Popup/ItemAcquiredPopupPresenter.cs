using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class ItemAcquiredPopupPresenter : UIPresenterBase
{
    [SerializeField] private ItemAcquiredPopup popupPrefab;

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
        if (Manager == null || popupPrefab == null || activePopup != null || pendingAcquisitions.Count == 0)
        {
            return;
        }

        ItemAcquiredEvent acquiredEvent = pendingAcquisitions.Dequeue();
        activePopup = Manager.GetPopup(popupPrefab);
        if (activePopup == null)
        {
            return;
        }

        activePopup.SetItem(acquiredEvent.Item, acquiredEvent.Quantity);
        Manager.OpenPopup(activePopup);
        activePopup.transform.SetParent(Manager.RootCanvas.transform, false);
        activePopup.transform.SetAsLastSibling();
        popupWaitRoutine = StartCoroutine(WaitForPopupClose(activePopup));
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
