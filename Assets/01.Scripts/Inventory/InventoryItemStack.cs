using System;
using UnityEngine;

[Serializable]
public readonly struct InventoryItemStack
{
    public InventoryItemStack(ItemDefinition item, int quantity, IInventoryItemData data = null)
    {
        Item = item;
        Quantity = quantity;
        Data = data;
    }

    public ItemDefinition Item { get; }
    public int Quantity { get; }
    public IInventoryItemData Data { get; }

    public Sprite Icon => Item != null ? Item.GetIcon(Data) : null;

    public Sprite Preview => Item != null ? Item.GetPreview(Data) : null;
}
