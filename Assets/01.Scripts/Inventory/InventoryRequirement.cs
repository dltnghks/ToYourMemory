using System;
using UnityEngine;

[Serializable]
public sealed class InventoryRequirement
{
    [Tooltip("Item required to satisfy this condition.")]
    [SerializeField] private ItemDefinition item;
    [Min(1)]
    [Tooltip("Quantity required in the inventory.")]
    [SerializeField] private int quantity = 1;
    [Tooltip("When enabled, successful use consumes this requirement.")]
    [SerializeField] private bool consumeOnUse;

    public ItemDefinition Item => item;
    public int Quantity => Mathf.Max(1, quantity);
    public bool ConsumeOnUse => consumeOnUse;

    public bool IsMet(InventoryManager inventory)
    {
        return item == null || (inventory != null && inventory.HasItem(item, Quantity));
    }
}
