using UnityEngine;
using UnityEngine.EventSystems;

[DisallowMultipleComponent]
public sealed class WinderHandleTarget : MonoBehaviour, IPointerClickHandler, IPuzzleItemUseTarget
{
    [SerializeField] private ItemDefinition acceptedItem;

    private WinderPuzzlePopup popup;

    public bool ConsumeItem => popup != null && popup.IsPuzzleCompleted;

    private void Awake()
    {
        popup = GetComponentInParent<WinderPuzzlePopup>();
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (popup == null)
        {
            popup = GetComponentInParent<WinderPuzzlePopup>();
        }

        popup?.GetComponentInParent<PuzzleItemUseController>()?.TryUseOnTarget(this);
    }

    public bool CanUseItem(ItemDefinition item)
    {
        // The handle can be selected and attempted on any side. Only side 2 succeeds.
        return item != null && item == acceptedItem && popup != null && !popup.IsPuzzleCompleted;
    }

    public bool UseItem(ItemDefinition item)
    {
        return CanUseItem(item) && popup.TryConnectHandle(item);
    }
}
