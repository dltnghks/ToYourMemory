using UnityEngine;
using UnityEngine.EventSystems;

[DisallowMultipleComponent]
public sealed class PuzzleItemPickup : MonoBehaviour, IPointerClickHandler
{
    [Header("Item")]
    [SerializeField] private ItemDefinition item;
    [Min(1)]
    [SerializeField] private int quantity = 1;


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

        if (hideAfterPickup)
        {
            gameObject.SetActive(false);
        }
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
