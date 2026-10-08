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
    [Tooltip("Claim the rewards on the puzzle definition instead of directly adding the item above.")]
    [SerializeField] private bool claimPuzzleReward;
    [SerializeField] private bool requirePuzzleCompletion = true;
    [SerializeField] private bool hideAfterPickup = true;
    [SerializeField] private bool closePopupAfterPickup;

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
        RefreshState();
    }

    private void LateUpdate()
    {
        RefreshState();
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

        if (claimPuzzleReward)
        {
            if (!puzzlePopup.ClaimReward())
            {
                return;
            }
        }
        else
        {
            InventoryManager inventory = GameServices.Inventory;
            if (inventory == null || !inventory.AddItem(item, quantity))
            {
                return;
            }
        }

        pickedUp = true;
        RefreshState();

        if (hideAfterPickup)
        {
            gameObject.SetActive(false);
        }

        if (closePopupAfterPickup)
        {
            puzzlePopup?.Close();
        }
    }

    private bool CanPickup()
    {
        if (!isActiveAndEnabled)
        {
            return false;
        }

        if (claimPuzzleReward)
        {
            return puzzlePopup != null && puzzlePopup.CanClaimReward;
        }

        if (pickedUp || item == null)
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

    public void RefreshState()
    {
        pickupOutline?.SetHighlighted(CanPickup());

        if (claimPuzzleReward && hideAfterPickup && puzzlePopup != null && puzzlePopup.IsPuzzleRewarded)
        {
            gameObject.SetActive(false);
        }
    }
}
