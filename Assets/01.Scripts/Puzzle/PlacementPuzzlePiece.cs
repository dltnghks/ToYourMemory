using UnityEngine;
using UnityEngine.EventSystems;

[DisallowMultipleComponent]
public sealed class PlacementPuzzlePiece : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    [SerializeField] private string placementId;
    [Tooltip("Optional pieces can be moved without being required to complete the puzzle.")]
    [SerializeField] private bool requiredForCompletion = true;

    private RectTransform rectTransform;
    private CanvasGroup canvasGroup;
    private Transform dragOriginParent;
    private Vector2 dragOriginPosition;
    private Quaternion dragOriginWorldRotation;
    private int dragOriginSiblingIndex;
    private bool hasDragOrigin;
    private PlacementPuzzleSlot currentSlot;
    private PlacementPuzzlePopup popup;

    public string PlacementId => placementId;
    public bool RequiredForCompletion => requiredForCompletion;
    public RectTransform RectTransform => rectTransform != null ? rectTransform : (rectTransform = GetComponent<RectTransform>());
    public PlacementPuzzleSlot CurrentSlot => currentSlot;

    private void Awake()
    {
        rectTransform = GetComponent<RectTransform>();
        canvasGroup = GetComponent<CanvasGroup>();
        popup = GetComponentInParent<PlacementPuzzlePopup>();
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        popup = popup != null ? popup : GetComponentInParent<PlacementPuzzlePopup>();
        if (popup == null || !popup.BeginDrag(this, eventData))
        {
            return;
        }

        SetRaycastsBlocked(true);
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (popup != null)
        {
            popup.Drag(this, eventData);
        }
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        if (popup != null)
        {
            popup.EndDrag(this, eventData);
        }

        SetRaycastsBlocked(false);
        hasDragOrigin = false;
    }

    internal void SetCurrentSlot(PlacementPuzzleSlot slot)
    {
        currentSlot = slot;
    }

    internal void CacheDragOrigin()
    {
        dragOriginParent = RectTransform.parent;
        dragOriginPosition = RectTransform.anchoredPosition;
        dragOriginWorldRotation = RectTransform.rotation;
        dragOriginSiblingIndex = RectTransform.GetSiblingIndex();
        hasDragOrigin = true;
    }

    internal void RestoreDragRotation()
    {
        if (hasDragOrigin)
        {
            RectTransform.rotation = dragOriginWorldRotation;
        }
    }

    internal void RestoreDragOrigin()
    {
        if (!hasDragOrigin || dragOriginParent == null)
        {
            return;
        }

        RectTransform.SetParent(dragOriginParent, false);
        RectTransform.SetSiblingIndex(Mathf.Clamp(dragOriginSiblingIndex, 0, dragOriginParent.childCount - 1));
        RectTransform.anchoredPosition = dragOriginPosition;
        RectTransform.rotation = dragOriginWorldRotation;
    }

    internal void SnapTo(PlacementPuzzleSlot slot)
    {
        RectTransform snapTarget = slot.SnapTarget;
        if (snapTarget == null)
        {
            return;
        }

        RectTransform.SetParent(snapTarget.parent, false);
        RectTransform.SetSiblingIndex(Mathf.Max(0, snapTarget.GetSiblingIndex() + 1));
        RectTransform.anchoredPosition = snapTarget.anchoredPosition;
        RectTransform.localRotation = snapTarget.localRotation;
        RectTransform.localScale = snapTarget.localScale;
    }

    internal void SetRaycastsBlocked(bool blocked)
    {
        if (canvasGroup == null)
        {
            canvasGroup = GetComponent<CanvasGroup>();
        }

        if (canvasGroup != null)
        {
            canvasGroup.blocksRaycasts = !blocked;
            canvasGroup.interactable = !blocked;
        }
    }
}
