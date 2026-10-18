using System.Collections.Generic;

public static class PuzzleRequirementEvaluator
{
    public static bool HasStartRequirements(PuzzleDefinition definition, InventoryManager inventory,
        ItemDefinition installedItem = null)
    {
        IReadOnlyList<InventoryRequirement> requirements = definition != null ? definition.StartRequirements : null;
        if (requirements == null || requirements.Count == 0)
        {
            return true;
        }

        if (inventory == null || installedItem == null)
        {
            return inventory != null && inventory.HasRequirements(requirements);
        }

        Dictionary<ItemDefinition, int> requiredQuantities = new Dictionary<ItemDefinition, int>();
        foreach (InventoryRequirement requirement in requirements)
        {
            if (requirement == null || requirement.Item == null)
            {
                continue;
            }

            requiredQuantities.TryGetValue(requirement.Item, out int quantity);
            requiredQuantities[requirement.Item] = quantity + requirement.Quantity;
        }

        foreach (KeyValuePair<ItemDefinition, int> requirement in requiredQuantities)
        {
            // Installation consumes one item, but it still satisfies that puzzle's entry requirement.
            int quantity = requirement.Value - (requirement.Key == installedItem ? 1 : 0);
            if (quantity > 0 && !inventory.HasItem(requirement.Key, quantity))
            {
                return false;
            }
        }

        return true;
    }

    public static bool ConsumeStartRequirements(PuzzleDefinition definition, InventoryManager inventory)
    {
        if (definition == null || !definition.ConsumeRequirementsOnStart)
        {
            return true;
        }

        return inventory != null && inventory.TryConsumeRequirements(definition.StartRequirements);
    }
}
