using UnityEngine;
using UnityEngine.EventSystems;

[DisallowMultipleComponent]
public sealed class PuzzleItemPickup : MonoBehaviour, IPointerClickHandler
{
    [Header("Item")]
    [SerializeField] private ItemDefinition item;
    [Min(1)]
    [SerializeField] private int quantity = 1;
    [SerializeField] private ItemAcquiredPopup acquiredPopupPrefab;

    [Header("Interaction")]
    [SerializeField] private bool requirePuzzleCompletion = true;
    [SerializeField] private bool hideAfterPickup = true;

    private PuzzlePopupBase puzzlePopup;
    private bool pickedUp;

    private void Awake()
    {
        puzzlePopup = GetComponentInParent<PuzzlePopupBase>();
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (!CanPickup())
        {
            return;
        }

        InventoryManager inventory = GameServices.Inventory;
        if (inventory == null || !inventory.AddItem(item, quantity))
        {
            return;
        }

        pickedUp = true;
        ShowAcquiredPopup();
        if (hideAfterPickup)
        {
            gameObject.SetActive(false);
        }
    }

    private void ShowAcquiredPopup()
    {
        if (acquiredPopupPrefab == null || GameServices.UI == null)
        {
            return;
        }

        ItemAcquiredPopup popup = GameServices.UI.GetPopup(acquiredPopupPrefab);
        if (popup == null)
        {
            return;
        }

        popup.SetItem(item, quantity);
        GameServices.UI.OpenPopup(popup);
    }

    private bool CanPickup()
    {
        if (pickedUp || item == null || !isActiveAndEnabled)
        {
            return false;
        }

        return !requirePuzzleCompletion || (puzzlePopup != null && puzzlePopup.IsPuzzleCompleted);
    }
}
