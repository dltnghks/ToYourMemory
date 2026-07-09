using UnityEngine;

[DisallowMultipleComponent]
public sealed class ItemPickupInteractable : MonoBehaviour, IPlayerCharacterInteractable, IMouseInteractable
{
    [SerializeField] private ItemDefinition item;
    [Min(1)]
    [SerializeField] private int quantity = 1;
    [SerializeField] private string interactionPrompt = "Pick up";
    [SerializeField] private bool disableAfterPickup = true;
    [SerializeField] private bool destroyAfterPickup;
    [SerializeField] private GameObject activateOnPickup;
    [SerializeField] private GameObject deactivateOnPickup;

    private bool pickedUp;

    public string InteractionPrompt => interactionPrompt;
    public Transform InteractionTransform => transform;

    public bool CanPlayerInteract(GameObject actor)
    {
        return CanPickup();
    }

    public void PlayerInteract(GameObject actor)
    {
        TryPickup(actor, "Player");
    }

    public bool CanMouseInteract(GameObject actor)
    {
        return CanPickup();
    }

    public void MouseInteract(GameObject actor)
    {
        TryPickup(actor, "Mouse");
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

        InventoryManager inventory = ResolveInventory();
        if (inventory == null || !inventory.AddItem(item, quantity))
        {
            EventBus.Publish(new InteractionBlockedEvent("아이템을 획득할 수 없어."));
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

    private InventoryManager ResolveInventory()
    {
        if (GameManager.Instance != null && GameManager.Instance.Inventory != null)
        {
            return GameManager.Instance.Inventory;
        }

        return FindAnyObjectByType<InventoryManager>();
    }
}
