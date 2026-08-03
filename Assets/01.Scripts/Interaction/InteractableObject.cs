using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class InteractableObject : MonoBehaviour, IPlayerCharacterInteractable, IMouseInteractable, IFlowInteractable
{
    [SerializeField] private string interactionPrompt = "Interact";
    [SerializeField] private string flowObjectId;
    [SerializeField] private bool canInteract = true;
    [SerializeField] private List<InventoryRequirement> requiredItems = new List<InventoryRequirement>();
    [SerializeField] private string missingItemMessage = "You do not have the required item.";
    [SerializeField] private LocalizedText localizedMissingItemMessage = new LocalizedText("interaction.required_item.missing", "You do not have the required item.");
    [SerializeField] private bool disableAfterInteract;
    [SerializeField] private GameObject activateOnInteract;
    [SerializeField] private GameObject deactivateOnInteract;

    public string InteractionPrompt => interactionPrompt;
    public Transform InteractionTransform => transform;
    public string FlowObjectId => flowObjectId;

    public void PublishFlowInteraction(GameObject actor, FlowInteractionType interactionType)
    {
        if (string.IsNullOrWhiteSpace(FlowObjectId))
        {
            return;
        }

        EventBus.Publish(new FlowObjectInteractedEvent(
            FlowObjectId,
            interactionType,
            gameObject,
            actor));
    }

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

        InventoryManager inventory = GameServices.Inventory;
        if (inventory != null && !inventory.HasRequirements(requiredItems))
        {
            EventBus.Publish(new InteractionBlockedEvent(MissingItemMessage));
            return;
        }

        if (inventory != null && !inventory.TryConsumeRequirements(requiredItems))
        {
            EventBus.Publish(new InteractionBlockedEvent(MissingItemMessage));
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

        PublishFlowInteraction(actor, FlowInteractionType.Interact);

        GameDebugger.Log($"{source} interact: {name}", this);
    }

    private bool HasRequiredItems()
    {
        InventoryManager inventory = GameServices.Inventory;
        return inventory == null || inventory.HasRequirements(requiredItems);
    }

    private LocalizedText MissingItemMessage => localizedMissingItemMessage.IsEmpty
        ? new LocalizedText("interaction.required_item.missing", missingItemMessage)
        : localizedMissingItemMessage;
}
