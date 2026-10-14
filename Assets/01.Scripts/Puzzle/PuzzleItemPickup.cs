using UnityEngine;
using UnityEngine.EventSystems;

[DisallowMultipleComponent]
public sealed class PuzzleItemPickup : MonoBehaviour, IPointerClickHandler
{
    [Header("Item")]
    [SerializeField] private string progressId;
    [SerializeField] private ItemDefinition item;
    [Min(1)]
    [SerializeField] private int quantity = 1;


    [Header("Interaction")]
    [Tooltip("Claim the rewards on the puzzle definition instead of directly adding the item above.")]
    [SerializeField] private bool claimPuzzleReward;
    [InspectorName("Require Puzzle Solved")]
    [Tooltip("Wait until the puzzle is solved before allowing this item to be picked up.")]
    [SerializeField] private bool requirePuzzleCompletion = true;
    [Tooltip("Complete a puzzle waiting for item pickup only after this item is successfully acquired.")]
    [SerializeField] private bool completePuzzleOnPickup;
    [SerializeField] private bool hideAfterPickup = true;
    [SerializeField] private bool closePopupAfterPickup;

    [Header("Highlight")]
    [SerializeField] private UIPickupOutline pickupOutline;

    private PuzzlePopupBase puzzlePopup;
    private bool pickedUp;
    public string ProgressId => progressId;

    public void RestoreProgress(PuzzlePopupBase popup, PuzzleController controller)
    {
        puzzlePopup = popup;
        pickupOutline = pickupOutline != null ? pickupOutline : GetComponentInChildren<UIPickupOutline>(true);
        pickedUp = controller != null && controller.IsTargetCompleted(progressId) ||
            claimPuzzleReward && puzzlePopup != null && puzzlePopup.IsPuzzleRewarded || WasCompletionPickupCollected();
        gameObject.SetActive(!hideAfterPickup || !pickedUp);
        RefreshState();
    }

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
            if (inventory == null)
            {
                return;
            }

            bool acquired = puzzlePopup != null
                ? puzzlePopup.AcquireItem(item, quantity)
                : inventory.AddItem(item, quantity);
            if (!acquired)
            {
                return;
            }
        }

        pickedUp = true;
        puzzlePopup?.SavePickupProgress(progressId);
        if (completePuzzleOnPickup)
        {
            puzzlePopup?.CompleteFromItemPickup();
        }

        RefreshState();

        if (hideAfterPickup)
        {
            gameObject.SetActive(false);
        }

        if (closePopupAfterPickup)
        {
            puzzlePopup?.CloseAfterItemPickup();
        }
    }

    private bool CanPickup()
    {
        if (!isActiveAndEnabled)
        {
            return false;
        }

        if (completePuzzleOnPickup && (puzzlePopup == null || !puzzlePopup.IsItemPickupEnabled))
        {
            return false;
        }

        if (claimPuzzleReward)
        {
            return puzzlePopup != null && puzzlePopup.CanClaimReward;
        }

        if (pickedUp || item == null || WasCompletionPickupCollected())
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

        if (hideAfterPickup && ((claimPuzzleReward && puzzlePopup != null && puzzlePopup.IsPuzzleRewarded) ||
            WasCompletionPickupCollected()))
        {
            gameObject.SetActive(false);
        }
    }

    private bool WasCompletionPickupCollected()
    {
        return completePuzzleOnPickup && puzzlePopup != null &&
            (puzzlePopup.IsPuzzleCompleted || puzzlePopup.IsPuzzleRewarded);
    }
}
