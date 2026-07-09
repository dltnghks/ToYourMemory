using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class InteractableObject : MonoBehaviour, IPlayerCharacterInteractable, IMouseInteractable
{
    [SerializeField] private string interactionPrompt = "조사하기";
    [SerializeField] private bool canInteract = true;
    [SerializeField] private List<InventoryRequirement> requiredItems = new List<InventoryRequirement>();
    [SerializeField] private string missingItemMessage = "필요한 아이템이 없어.";
    [SerializeField] private bool disableAfterInteract;
    [SerializeField] private GameObject activateOnInteract;
    [SerializeField] private GameObject deactivateOnInteract;

    public string InteractionPrompt => interactionPrompt;
    public Transform InteractionTransform => transform;

    public bool CanPlayerInteract(GameObject actor)
    {
        return canInteract && isActiveAndEnabled && HasRequiredItems();
    }

    public void PlayerInteract(GameObject actor)
    {
        ExecuteInteraction(actor, "Player");
    }

    public bool CanMouseInteract(GameObject actor)
    {
        return canInteract && isActiveAndEnabled;
    }

    public void MouseInteract(GameObject actor)
    {
        ExecuteInteraction(actor, "Mouse");
    }

    private void ExecuteInteraction(GameObject actor, string source)
    {
        if (!canInteract || !isActiveAndEnabled)
        {
            return;
        }

        InventoryManager inventory = ResolveInventory();
        if (inventory != null && !inventory.HasRequirements(requiredItems))
        {
            EventBus.Publish(new InteractionBlockedEvent(missingItemMessage));
            return;
        }

        if (inventory != null && !inventory.TryConsumeRequirements(requiredItems))
        {
            EventBus.Publish(new InteractionBlockedEvent(missingItemMessage));
            return;
        }

        if (activateOnInteract != null)
        {
            activateOnInteract.SetActive(true);
        }

        if (deactivateOnInteract != null)
        {
            deactivateOnInteract.SetActive(false);
        }

        if (disableAfterInteract)
        {
            canInteract = false;
        }

        GameDebugger.Log($"{source} interact: {name}", this);
    }

    private bool HasRequiredItems()
    {
        InventoryManager inventory = ResolveInventory();
        return inventory == null || inventory.HasRequirements(requiredItems);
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
