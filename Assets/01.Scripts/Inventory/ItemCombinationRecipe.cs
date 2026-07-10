using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "ToYourMemory/Inventory/Item Combination Recipe", fileName = "ItemCombinationRecipe")]
public sealed class ItemCombinationRecipe : ScriptableObject
{
    [SerializeField] private string recipeId;
    [SerializeField] private List<InventoryRequirement> inputs = new List<InventoryRequirement>();
    [SerializeField] private ItemDefinition outputItem;
    [Min(1)]
    [SerializeField] private int outputQuantity = 1;

    public string RecipeId => recipeId;
    public IReadOnlyList<InventoryRequirement> Inputs => inputs;
    public ItemDefinition OutputItem => outputItem;
    public int OutputQuantity => Mathf.Max(1, outputQuantity);

    public bool CanApply(InventoryManager inventory)
    {
        return inventory != null &&
               outputItem != null &&
               inventory.HasRequirements(inputs) &&
               inventory.CanAddItem(outputItem, OutputQuantity);
    }

    public bool TryApply(InventoryManager inventory)
    {
        if (!CanApply(inventory))
        {
            return false;
        }

        for (int i = 0; i < inputs.Count; i++)
        {
            InventoryRequirement input = inputs[i];
            if (input != null && input.Item != null)
            {
                inventory.RemoveItem(input.Item, input.Quantity);
            }
        }

        inventory.AddItem(outputItem, OutputQuantity);
        return true;
    }
}
