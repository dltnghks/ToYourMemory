using UnityEngine;
using UnityEngine.EventSystems;

[DisallowMultipleComponent]
public sealed class PlacementPuzzlePiece : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    [SerializeField] private string placementId;
    [SerializeField] private string placementGroupId;
    [Tooltip("Optional pieces can be moved without being required to complete the puzzle.")]
    [SerializeField] private bool requiredForCompletion = true;

    private RectTransform rectTransform;
    private CanvasGroup canvasGroup;
    private Transform dragOriginParent;
    private Vector2 dragOriginPosition;
    private Quaternion dragOriginWorldRotation;
    private int dragOriginSiblingIndex;
    private bool hasDragOrigin;
    private Transform initialParent;
    private Vector2 initialPosition;
    private Quaternion initialWorldRotation;
    private Vector3 initialLocalScale;
    private int initialSiblingIndex;
    private PlacementPuzzleSlot currentSlot;
    private PlacementPuzzlePopup popup;

    public string PlacementId => placementId;
    public string PlacementGroupId => placementGroupId;
    public bool RequiredForCompletion => requiredForCompletion;
    public RectTransform RectTransform => rectTransform != null ? rectTransform : (rectTransform = GetComponent<RectTransform>());
    public PlacementPuzzleSlot CurrentSlot => currentSlot;

    private void Awake()
    {
        rectTransform = GetComponent<RectTransform>();
        canvasGroup = GetComponent<CanvasGroup>();
        popup = GetComponentInParent<PlacementPuzzlePopup>();
        initialParent = rectTransform.parent;
        initialPosition = rectTransform.anchoredPosition;
        initialWorldRotation = rectTransform.rotation;
        initialLocalScale = rectTransform.localScale;
        initialSiblingIndex = rectTransform.GetSiblingIndex();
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

    internal void RestoreInitialLayout()
    {
        if (initialParent == null)
        {
            return;
        }

        RectTransform.SetParent(initialParent, false);
        RectTransform.SetSiblingIndex(Mathf.Clamp(initialSiblingIndex, 0, initialParent.childCount - 1));
        RectTransform.anchoredPosition = initialPosition;
        RectTransform.rotation = initialWorldRotation;
        RectTransform.localScale = initialLocalScale;
    }

    internal void RestoreToInitialPoint(PlacementPuzzleInitialPoint initialPoint)
    {
        if (initialPoint == null || initialPoint.RectTransform == null)
        {
            RestoreInitialLayout();
            return;
        }

        RectTransform.SetParent(initialParent, true);
        RectTransform.position = initialPoint.RectTransform.position;
        RectTransform.rotation = initialPoint.RectTransform.rotation;
        RectTransform.localScale = initialLocalScale;
    }


    internal void SnapTo(PlacementPuzzleSlot slot)
    {
        RectTransform snapTarget = slot.SnapTarget;
        if (snapTarget == null)
        {
            return;
        }

        RectTransform.SetParent(slot.transform, false);
        RectTransform.SetAsLastSibling();
        RectTransform.anchoredPosition = slot.transform == snapTarget
            ? Vector2.zero
            : snapTarget.anchoredPosition;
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
