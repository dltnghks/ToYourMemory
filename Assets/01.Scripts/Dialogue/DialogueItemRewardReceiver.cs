using System.Collections.Generic;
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

        string itemId = eventData.Event.Parameter;
        ItemDefinition item = FindItem(itemId);
        InventoryManager inventory = GameServices.Inventory;
        if (item == null || inventory == null)
        {
            Debug.LogWarning("[DialogueItemRewardReceiver] Item could not be resolved: " + itemId, this);
            return;
        }

        if (!inventory.HasItem(item) && !inventory.AddItem(item))
        {
            Debug.LogWarning("[DialogueItemRewardReceiver] Item could not be added: " + itemId, this);
        }
    }

    private static ItemDefinition FindItem(string itemId)
    {
        if (string.IsNullOrWhiteSpace(itemId))
        {
            return null;
        }

        DataRegistry registry = GameServices.Data;
        if (registry != null)
        {
            IReadOnlyList<ChapterDefinition> chapters = registry.Chapters;
            for (int i = 0; i < chapters.Count; i++)
            {
                ChapterDefinition chapter = chapters[i];
                if (chapter == null)
                {
                    continue;
                }

                IReadOnlyList<ItemDefinition> items = chapter.Items;
                for (int j = 0; j < items.Count; j++)
                {
                    ItemDefinition item = items[j];
                    if (item != null && item.ItemId == itemId)
                    {
                        return item;
                    }
                }
            }
        }

        ItemDefinition[] loadedItems = Resources.FindObjectsOfTypeAll<ItemDefinition>();
        for (int i = 0; i < loadedItems.Length; i++)
        {
            ItemDefinition item = loadedItems[i];
            if (item != null && item.ItemId == itemId)
            {
                return item;
            }
        }

        return null;
    }
}
