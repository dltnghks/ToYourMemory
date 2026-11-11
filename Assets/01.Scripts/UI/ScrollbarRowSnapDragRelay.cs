using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(Scrollbar))]
public sealed class ScrollbarRowSnapDragRelay : MonoBehaviour, IBeginDragHandler, IEndDragHandler, IPointerDownHandler, IPointerUpHandler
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

    public void OnPointerDown(PointerEventData eventData)
    {
        Scrollbar scrollbar = GetComponent<Scrollbar>();
        if (rowSnap != null && rowSnap.isActiveAndEnabled && scrollbar.IsActive()
            && scrollbar.IsInteractable() && eventData.button == PointerEventData.InputButton.Left)
        {
            rowSnap.BeginUserScroll();
        }
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left && rowSnap != null)
        {
            rowSnap.EndUserScroll();
        }
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        EndDrag(eventData);
    }

    private void OnDisable()
    {
        if (rowSnap != null)
        {
            rowSnap.EndUserScroll(false);
        }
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
