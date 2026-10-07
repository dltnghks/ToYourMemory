using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class DoorKnobPoint : MonoBehaviour, IPointerClickHandler, IPuzzleItemUseTarget
{
    [SerializeField] private Image pointImage;

    private DoorPuzzlePopup popup;
    private bool isRepaired;

    public bool ConsumeItem => false;
    public bool IsRepaired => isRepaired;

    private void Awake()
    {
        popup = GetComponentInParent<DoorPuzzlePopup>();
        pointImage = pointImage != null ? pointImage : GetComponent<Image>();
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
        pointImage.color = Color.clear;
        SetInteractable(false);
    }

    internal void ResetPoint()
    {
        isRepaired = false;
        SetInteractable(false);
    }

    internal void SetInteractable(bool interactable)
    {
        if (pointImage != null)
        {
            pointImage.raycastTarget = interactable && !isRepaired;
        }
    }
}
