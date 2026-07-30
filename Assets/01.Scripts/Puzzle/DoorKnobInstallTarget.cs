using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class DoorKnobInstallTarget : MonoBehaviour, IPointerClickHandler, IPuzzleItemUseTarget
{
    [SerializeField] private ItemDefinition acceptedItem;
    [SerializeField] private Image targetImage;

    private DoorPuzzlePopup popup;

    public bool ConsumeItem => true;

    private void Awake()
    {
        popup = GetComponentInParent<DoorPuzzlePopup>();
        targetImage = targetImage != null ? targetImage : GetComponent<Image>();
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        popup = popup != null ? popup : GetComponentInParent<DoorPuzzlePopup>();
        GetComponentInParent<PuzzleItemUseController>()?.TryUseOnTarget(this);
    }

    public bool CanUseItem(ItemDefinition item)
    {
        return popup != null && item == acceptedItem && popup.CanInstallDoorknob(item);
    }

    public bool UseItem(ItemDefinition item)
    {
        return popup != null && popup.InstallDoorknob(item);
    }

    internal void SetInteractable(bool interactable)
    {
        if (targetImage != null)
        {
            targetImage.raycastTarget = interactable;
        }
    }
}
