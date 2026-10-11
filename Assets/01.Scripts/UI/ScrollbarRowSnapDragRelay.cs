using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(Scrollbar))]
public sealed class ScrollbarRowSnapDragRelay : MonoBehaviour, IBeginDragHandler, IEndDragHandler
{
    private ScrollRectRowSnap rowSnap;
    private bool isDragging;

    public void SetRowSnap(ScrollRectRowSnap target)
    {
        rowSnap = target;
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        Scrollbar scrollbar = GetComponent<Scrollbar>();
        if (rowSnap == null || !rowSnap.isActiveAndEnabled || !scrollbar.IsActive()
            || !scrollbar.IsInteractable() || eventData.button != PointerEventData.InputButton.Left)
        {
            return;
        }

        isDragging = true;
        rowSnap.OnBeginDrag(eventData);
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        EndDrag(eventData);
    }

    private void OnDisable()
    {
        EndDrag(null);
    }

    private void EndDrag(PointerEventData eventData)
    {
        if (!isDragging)
        {
            return;
        }

        isDragging = false;
        if (rowSnap != null && rowSnap.isActiveAndEnabled)
        {
            rowSnap.OnEndDrag(eventData);
        }
    }
}
