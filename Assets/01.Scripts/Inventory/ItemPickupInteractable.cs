using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(RendererInteractionHighlight))]
public sealed class ItemPickupInteractable : MonoBehaviour, IPointerInteractable
{
    [SerializeField] private ItemDefinition item;
    [Min(1)]
    [SerializeField] private int quantity = 1;
    [SerializeField] private string interactionPrompt = "Pick up";
    [SerializeField] private string pickupBlockedMessage = "You cannot pick up this item.";
    [SerializeField] private bool disableAfterPickup = true;
    [SerializeField] private bool destroyAfterPickup;
    [SerializeField] private GameObject activateOnPickup;
    [SerializeField] private GameObject deactivateOnPickup;

    private bool pickedUp;

    public string InteractionPrompt => interactionPrompt;
    public Transform InteractionTransform => transform;

    private void Awake()
    {
        if (GetComponent<RendererInteractionHighlight>() == null)
        {
            gameObject.AddComponent<RendererInteractionHighlight>();
        }
    }

    public bool CanPointerInteract(GameObject actor)
    {
        return CanPickup();
    }

    public void PointerInteract(GameObject actor)
    {
        TryPickup(actor, "Pointer");
    }

    private bool CanPickup()
    {
        return !pickedUp && item != null && isActiveAndEnabled;
    }

    private void TryPickup(GameObject actor, string source)
    {
        if (!CanPickup())
        {
            return;
        }

        InventoryManager inventory = GameServices.Inventory;
        if (inventory == null || !inventory.AddItem(item, quantity))
        {
            EventBus.Publish(new InteractionBlockedEvent(pickupBlockedMessage));
            return;
        }

        pickedUp = true;
        if (activateOnPickup != null)
        {
            activateOnPickup.SetActive(true);
        }

        if (deactivateOnPickup != null)
        {
            deactivateOnPickup.SetActive(false);
        }

        GameDebugger.Log($"{source} pickup: {item.DisplayName} x{quantity}", this);

        if (destroyAfterPickup)
        {
            Destroy(gameObject);
            return;
        }

        if (disableAfterPickup)
        {
            gameObject.SetActive(false);
        }
    }
}
