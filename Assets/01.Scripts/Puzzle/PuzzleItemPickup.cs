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

    [Header("Highlight")]
    [SerializeField] private UIPickupOutline pickupOutline;

    private PuzzlePopupBase puzzlePopup;
    private bool pickedUp;

    private void Awake()
    {
        puzzlePopup = GetComponentInParent<PuzzlePopupBase>();
        pickupOutline = pickupOutline != null ? pickupOutline : GetComponentInChildren<UIPickupOutline>(true);
    }

    private void OnEnable()
    {
        RefreshHighlight();
    }

    private void LateUpdate()
    {
        RefreshHighlight();
    }

    private void OnDisable()
    {
        pickupOutline?.SetHighlighted(false);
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
        RefreshHighlight();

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

        if (requirePuzzleCompletion && (puzzlePopup == null || !puzzlePopup.IsItemPickupEnabled))
        {
            return false;
        }

        InventoryManager inventory = GameServices.Inventory;
        return inventory != null && inventory.CanAddItem(item, quantity);
    }

    private void RefreshHighlight()
    {
        pickupOutline?.SetHighlighted(CanPickup());
    }
}
