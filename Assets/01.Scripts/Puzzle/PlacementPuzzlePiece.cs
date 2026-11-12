using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;

[DisallowMultipleComponent]
public sealed class PlacementPuzzlePiece : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    [SerializeField] private string placementId;
    [SerializeField] private string placementGroupId;
    [SerializeField] private FabricType fabricType;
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
    private Vector2 initialAnchorMin;
    private Vector2 initialAnchorMax;
    private Vector2 initialPosition;
    private Vector2 initialSizeDelta;
    private Vector2 initialOffsetMin;
    private Vector2 initialOffsetMax;
    private Vector2 initialPivot;
    private Quaternion initialWorldRotation;
    private Vector3 initialLocalScale;
    private int initialSiblingIndex;
    private PlacementPuzzleSlot currentSlot;
    private PlacementPuzzlePopup popup;
    private Tween feedbackTween;
    private Vector3 feedbackRestingPosition;
    private Vector3 feedbackRestingScale;
    private bool hasFeedbackTransform;

    public string PlacementId => placementId;
    public string PlacementGroupId => placementGroupId;
    public FabricType FabricType => fabricType;
    public bool RequiredForCompletion => requiredForCompletion;
    public RectTransform RectTransform => rectTransform != null ? rectTransform : (rectTransform = GetComponent<RectTransform>());
    public PlacementPuzzleSlot CurrentSlot => currentSlot;

    private void Awake()
    {
        rectTransform = GetComponent<RectTransform>();
        canvasGroup = GetComponent<CanvasGroup>();
        popup = GetComponentInParent<PlacementPuzzlePopup>();
        initialParent = rectTransform.parent;
        initialAnchorMin = rectTransform.anchorMin;
        initialAnchorMax = rectTransform.anchorMax;
        initialPosition = rectTransform.anchoredPosition;
        initialSizeDelta = rectTransform.sizeDelta;
        initialOffsetMin = rectTransform.offsetMin;
        initialOffsetMax = rectTransform.offsetMax;
        initialPivot = rectTransform.pivot;
        initialWorldRotation = rectTransform.rotation;
        initialLocalScale = rectTransform.localScale;
        initialSiblingIndex = rectTransform.GetSiblingIndex();
    }

    private void OnDisable()
    {
        StopPlacementFeedback();
    }

    private void OnDestroy()
    {
        StopPlacementFeedback();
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
        StopPlacementFeedback();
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
        StopPlacementFeedback();
        if (initialParent == null)
        {
            return;
        }

        gameObject.SetActive(true);
        RectTransform.SetParent(initialParent, false);
        RectTransform.SetSiblingIndex(Mathf.Clamp(initialSiblingIndex, 0, initialParent.childCount - 1));
        RestoreInitialTransform();
    }

    internal void RestoreToInitialPoint(PlacementPuzzleInitialPoint initialPoint)
    {
        StopPlacementFeedback();
        if (initialPoint == null || initialPoint.RectTransform == null)
        {
            RestoreInitialLayout();
            return;
        }

        gameObject.SetActive(true);
        RectTransform.SetParent(initialParent, false);
        RectTransform.SetSiblingIndex(Mathf.Clamp(initialSiblingIndex, 0, initialParent.childCount - 1));
        RestoreInitialTransform();
        RectTransform.position = initialPoint.RectTransform.position;
        RectTransform.rotation = initialPoint.RectTransform.rotation;
    }

    private void RestoreInitialTransform()
    {
        RectTransform.anchorMin = initialAnchorMin;
        RectTransform.anchorMax = initialAnchorMax;
        RectTransform.pivot = initialPivot;
        RectTransform.sizeDelta = initialSizeDelta;
        RectTransform.offsetMin = initialOffsetMin;
        RectTransform.offsetMax = initialOffsetMax;
        RectTransform.anchoredPosition = initialPosition;
        RectTransform.rotation = initialWorldRotation;
        RectTransform.localScale = initialLocalScale;
    }

    internal void SnapTo(PlacementPuzzleSlot slot)
    {
        StopPlacementFeedback();
        gameObject.SetActive(true);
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

    internal void PlayAcceptedFeedback(float scale, float duration)
    {
        StopPlacementFeedback();
        if (!isActiveAndEnabled || duration <= 0f || scale <= 1f)
        {
            return;
        }

        CaptureFeedbackTransform();
        Sequence sequence = DOTween.Sequence().SetUpdate(true).SetTarget(RectTransform);
        sequence.Append(RectTransform.DOScale(feedbackRestingScale * scale, duration * 0.4f).SetEase(Ease.OutQuad));
        sequence.Append(RectTransform.DOScale(feedbackRestingScale, duration * 0.6f).SetEase(Ease.InOutQuad));
        sequence.OnComplete(FinishPlacementFeedback);
        feedbackTween = sequence;
    }

    internal void PlayReturnFeedback(Vector3 releasePosition, float duration)
    {
        StopPlacementFeedback();
        if (!isActiveAndEnabled || duration <= 0f)
        {
            return;
        }

        // Placement and saved progress already point to the origin; only its visual return is delayed.
        CaptureFeedbackTransform();
        RectTransform.position = releasePosition;
        feedbackTween = RectTransform.DOAnchorPos3D(feedbackRestingPosition, duration)
            .SetEase(Ease.OutCubic)
            .SetUpdate(true)
            .OnComplete(FinishPlacementFeedback);
    }

    internal void StopPlacementFeedback()
    {
        feedbackTween?.Kill();
        FinishPlacementFeedback();
    }

    private void CaptureFeedbackTransform()
    {
        feedbackRestingPosition = RectTransform.anchoredPosition3D;
        feedbackRestingScale = RectTransform.localScale;
        hasFeedbackTransform = true;
    }

    private void FinishPlacementFeedback()
    {
        feedbackTween = null;
        if (!hasFeedbackTransform)
        {
            return;
        }

        RectTransform.anchoredPosition3D = feedbackRestingPosition;
        RectTransform.localScale = feedbackRestingScale;
        hasFeedbackTransform = false;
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
