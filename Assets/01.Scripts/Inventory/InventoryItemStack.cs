using System;

[Serializable]
public readonly struct InventoryItemStack
{
    public InventoryItemStack(ItemDefinition item, int quantity)
    {
        Item = item;
        Quantity = quantity;
    }

    public ItemDefinition Item { get; }
    public int Quantity { get; }
}
