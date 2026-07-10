using System.Collections.Generic;

public static class PuzzleRequirementEvaluator
{
    public static bool HasStartRequirements(PuzzleDefinition definition, InventoryManager inventory)
    {
        IReadOnlyList<InventoryRequirement> requirements = definition != null ? definition.StartRequirements : null;
        if (requirements == null || requirements.Count == 0)
        {
            return true;
        }

        return inventory != null && inventory.HasRequirements(requirements);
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
