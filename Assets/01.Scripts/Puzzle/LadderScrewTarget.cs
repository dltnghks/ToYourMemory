using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(PlacementPuzzlePiece))]
public sealed class LadderScrewTarget : MonoBehaviour, IPointerClickHandler, IPuzzleItemUseTarget
{
    [SerializeField] private ItemDefinition acceptedItem;
    [SerializeField] private float tightenDuration = 0.25f;
    [SerializeField] private float tightenScale = 1.15f;
    [SerializeField] private Vector2 loosePlacementOffset = new Vector2(4f, 6f);

    private LadderPuzzlePopup popup;
    private RectTransform rectTransform;
    private Image image;
    private PlacementPuzzlePiece placementPiece;
    private bool isTightened;
    private bool isTightening;
    private Vector3 initialScale;
    private Vector2 placementPointPosition;
    private Quaternion placementPointRotation;
    private bool hasPlacementPoint;

    public bool ConsumeItem => false;
    public bool IsTightened => isTightened;
    public bool IsPlaced => placementPiece != null && placementPiece.CurrentSlot != null;
    internal PlacementPuzzleSlot CurrentSlot => placementPiece != null ? placementPiece.CurrentSlot : null;
    public string ScrewId => placementPiece != null ? placementPiece.PlacementId : string.Empty;

    private void Awake()
    {
        popup = GetComponentInParent<LadderPuzzlePopup>();
        rectTransform = GetComponent<RectTransform>();
        image = GetComponent<Image>();
        placementPiece = GetComponent<PlacementPuzzlePiece>();
        initialScale = rectTransform.localScale;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        PuzzleItemUseController controller = GetComponentInParent<PuzzleItemUseController>();
        controller?.TryUseOnTarget(this);
    }

    public bool CanUseItem(ItemDefinition item)
    {
        return item != null &&
            item == acceptedItem &&
            popup != null &&
            popup.CanTightenScrew(this) &&
            !isTightened &&
            !isTightening;
    }

    public bool UseItem(ItemDefinition item)
    {
        if (!CanUseItem(item))
        {
            return false;
        }

        GameServices.Audio?.Play(SoundId.ToolUse);
        StartCoroutine(TightenRoutine());
        return true;
    }

    internal void ResetTarget()
    {
        StopAllCoroutines();
        isTightened = false;
        isTightening = false;
        rectTransform.localScale = initialScale;
        if (image != null)
        {
            image.raycastTarget = true;
        }
    }

    internal void ApplyTightenedState()
    {
        StopAllCoroutines();
        isTightening = false;
        isTightened = true;
        rectTransform.localScale = initialScale;
        if (hasPlacementPoint)
        {
            rectTransform.anchoredPosition = placementPointPosition;
            rectTransform.localRotation = placementPointRotation;
        }

        if (image != null)
        {
            image.raycastTarget = false;
        }
    }

    internal void ApplyLoosePlacement(RectTransform snapTarget)
    {
        if (snapTarget == null)
        {
            return;
        }

        placementPointPosition = snapTarget.anchoredPosition;
        placementPointRotation = snapTarget.localRotation;
        hasPlacementPoint = true;
        rectTransform.anchoredPosition = placementPointPosition + loosePlacementOffset;
        rectTransform.localRotation = placementPointRotation;
    }

    private IEnumerator TightenRoutine()
    {
        isTightening = true;
        Vector2 startPosition = rectTransform.anchoredPosition;
        Quaternion targetRotation = hasPlacementPoint ? placementPointRotation : rectTransform.localRotation;
        float elapsed = 0f;

        while (elapsed < tightenDuration)
        {
            elapsed += Time.deltaTime;
            float normalizedTime = Mathf.Clamp01(elapsed / tightenDuration);
            float scaleOffset = Mathf.Sin(normalizedTime * Mathf.PI) * (tightenScale - 1f);
            rectTransform.localScale = initialScale * (1f + scaleOffset);
            if (hasPlacementPoint)
            {
                rectTransform.anchoredPosition = Vector2.Lerp(startPosition, placementPointPosition, normalizedTime);
                rectTransform.localRotation = Quaternion.Euler(0f, 0f, 720f * normalizedTime) * targetRotation;
            }
            yield return null;
        }

        rectTransform.localScale = initialScale;
        if (hasPlacementPoint)
        {
            rectTransform.anchoredPosition = placementPointPosition;
            rectTransform.localRotation = placementPointRotation;
        }
        isTightening = false;
        isTightened = true;
        if (image != null)
        {
            image.raycastTarget = false;
        }

        popup.NotifyScrewTightened(this);
    }
}
