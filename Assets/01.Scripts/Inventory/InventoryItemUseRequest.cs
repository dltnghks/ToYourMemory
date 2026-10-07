public sealed class InventoryItemUseRequest
{
    public InventoryItemUseRequest(InventoryManager inventory, ItemDefinition item)
    {
        Inventory = inventory;
        Item = item;
    }

    public InventoryManager Inventory { get; }
    public ItemDefinition Item { get; }
    public bool Handled { get; private set; }

    public void MarkHandled()
    {
        Handled = true;
    }
}
