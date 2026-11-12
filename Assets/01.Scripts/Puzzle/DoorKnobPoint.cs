using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class DoorKnobPoint : MonoBehaviour, IPointerClickHandler, IPuzzleItemUseTarget
{
    [SerializeField] private string progressId;
    [SerializeField] private Image pointImage;

    private DoorPuzzlePopup popup;
    private bool isRepaired;
    private Color initialColor;
    private bool hasInitialColor;

    public bool ConsumeItem => false;
    public bool IsRepaired => isRepaired;
    public string ProgressId => progressId;

    private void Awake()
    {
        popup = GetComponentInParent<DoorPuzzlePopup>();
        pointImage = pointImage != null ? pointImage : GetComponent<Image>();
        CacheInitialColor();
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        popup = popup != null ? popup : GetComponentInParent<DoorPuzzlePopup>();
        GetComponentInParent<PuzzleItemUseController>()?.TryUseOnTarget(this);
    }

    public bool CanUseItem(ItemDefinition item)
    {
        return popup != null && popup.CanRepairPoint(this, item);
    }

    public bool UseItem(ItemDefinition item)
    {
        return popup != null && popup.TryRepairPoint(this, item);
    }

    internal void MarkRepaired()
    {
        isRepaired = true;
        CacheInitialColor();
        if (pointImage != null) { pointImage.color = Color.clear; }
        SetInteractable(false);
    }

    internal void ResetPoint()
    {
        isRepaired = false;
        CacheInitialColor();
        if (pointImage != null) { pointImage.color = initialColor; }
        SetInteractable(false);
    }

    internal void SetInteractable(bool interactable)
    {
        if (pointImage != null)
        {
            pointImage.raycastTarget = interactable && !isRepaired;
        }
    }

    private void CacheInitialColor()
    {
        if (!hasInitialColor && pointImage != null)
        {
            initialColor = pointImage.color;
            hasInitialColor = true;
        }
    }
}
