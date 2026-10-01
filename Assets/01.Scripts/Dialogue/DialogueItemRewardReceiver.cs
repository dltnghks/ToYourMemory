using UnityEngine;

[DisallowMultipleComponent]
public sealed class DialogueItemRewardReceiver : MonoBehaviour
{
    private void OnEnable()
    {
        EventBus.Subscribe<DialogueEventTriggeredEvent>(HandleDialogueEventTriggered);
    }

    private void OnDisable()
    {
        EventBus.Unsubscribe<DialogueEventTriggeredEvent>(HandleDialogueEventTriggered);
    }

    private void HandleDialogueEventTriggered(DialogueEventTriggeredEvent eventData)
    {
        if (eventData.Event == null ||
            eventData.Event.EventType != DialogueEventType.AcquireItem)
        {
            return;
        }

        ItemDefinition item = eventData.Event.ItemDefinition;
        InventoryManager inventory = GameServices.Inventory;
        if (item == null || inventory == null)
        {
            Debug.LogWarning("[DialogueItemRewardReceiver] Reward item or inventory is missing: " +
                eventData.Event.EventId, this);
            return;
        }

        if (!inventory.HasItem(item) && !inventory.AddItem(item))
        {
            Debug.LogWarning("[DialogueItemRewardReceiver] Item could not be added: " +
                item.ItemId, this);
        }
    }
}
