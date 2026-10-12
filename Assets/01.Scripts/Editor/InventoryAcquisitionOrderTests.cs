using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public sealed class InventoryAcquisitionOrderTests
{
    private readonly List<ItemDefinition> createdItems = new List<ItemDefinition>();
    private GameObject host;
    private GameObject popupRoot;
    private InventoryManager inventory;

    [SetUp]
    public void SetUp()
    {
        host = new GameObject("InventoryAcquisitionOrderTests");
        inventory = host.AddComponent<InventoryManager>();
    }

    [TearDown]
    public void TearDown()
    {
        if (popupRoot != null)
        {
            PrefabUtility.UnloadPrefabContents(popupRoot);
        }

        Object.DestroyImmediate(host);
        foreach (ItemDefinition item in createdItems)
        {
            Object.DestroyImmediate(item);
        }

        createdItems.Clear();
    }

    [Test]
    public void Items_FollowAcquisitionOrderInsteadOfItemId()
    {
        ItemDefinition first = CreateItem("z.first");
        ItemDefinition second = CreateItem("a.second");
        ItemDefinition third = CreateItem("m.third");

        Assert.That(inventory.AddItem(first), Is.True);
        Assert.That(inventory.AddItem(second), Is.True);
        Assert.That(inventory.AddItem(third), Is.True);

        AssertItemOrder(first, second, third);
    }

    [Test]
    public void Items_QuantityChangesKeepExistingPosition()
    {
        ItemDefinition first = CreateItem("first");
        ItemDefinition second = CreateItem("second");
        inventory.AddItem(first, 2);
        inventory.AddItem(second);

        inventory.AddItem(first);
        inventory.RemoveItem(first);

        AssertItemOrder(first, second);
        Assert.That(inventory.Items[0].Quantity, Is.EqualTo(2));
    }

    [Test]
    public void Items_NewItemAfterRemovalGoesLast()
    {
        ItemDefinition first = CreateItem("first");
        ItemDefinition second = CreateItem("second");
        ItemDefinition third = CreateItem("third");
        ItemDefinition fourth = CreateItem("fourth");
        inventory.AddItem(first);
        inventory.AddItem(second);
        inventory.AddItem(third);

        inventory.RemoveItem(first);
        inventory.AddItem(fourth);

        AssertItemOrder(second, third, fourth);
    }

    [Test]
    public void Items_ReacquiredItemGoesLast()
    {
        ItemDefinition first = CreateItem("first");
        ItemDefinition second = CreateItem("second");
        inventory.AddItem(first);
        inventory.AddItem(second);

        inventory.RemoveItem(first);
        inventory.AddItem(first);

        AssertItemOrder(second, first);
    }

    [Test]
    public void Items_ClearStartsANewAcquisitionOrder()
    {
        ItemDefinition first = CreateItem("first");
        ItemDefinition second = CreateItem("second");
        inventory.AddItem(first);
        inventory.AddItem(second);

        inventory.Clear();
        Assert.That(inventory.Items, Is.Empty);
        inventory.AddItem(second);
        inventory.AddItem(first);

        AssertItemOrder(second, first);
    }

    [Test]
    public void Popup_RefreshKeepsAcquisitionOrderAndEmptySlots()
    {
        ItemDefinition first = CreateItem("z.first");
        ItemDefinition second = CreateItem("a.second");
        ItemDefinition third = CreateItem("m.third");
        inventory.AddItem(first);
        inventory.AddItem(second);
        popupRoot = PrefabUtility.LoadPrefabContents(
            "Assets/Resources/UI/Popup/UIInventory/InventoryPopup.prefab");
        InventoryPopup popup = popupRoot.GetComponent<InventoryPopup>();
        popup.SetInventory(inventory);
        AssertSlotOrder(first, second);

        inventory.AddItem(third);
        popup.SetInventory(inventory);
        AssertSlotOrder(first, second, third);

        inventory.RemoveItem(first);
        popup.SetInventory(inventory);
        AssertSlotOrder(second, third);
    }

    private ItemDefinition CreateItem(string itemId)
    {
        ItemDefinition item = ScriptableObject.CreateInstance<ItemDefinition>();
        createdItems.Add(item);
        item.name = itemId;
        SerializedObject serialized = new SerializedObject(item);
        serialized.FindProperty("itemId").stringValue = itemId;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        return item;
    }

    private void AssertItemOrder(params ItemDefinition[] expected)
    {
        IReadOnlyList<InventoryItemStack> items = inventory.Items;
        Assert.That(items.Count, Is.EqualTo(expected.Length));
        for (int i = 0; i < expected.Length; i++)
        {
            Assert.That(items[i].Item, Is.SameAs(expected[i]), "Item at index " + i);
        }
    }

    private void AssertSlotOrder(params ItemDefinition[] expected)
    {
        InventorySlotView[] slots = popupRoot.GetComponentsInChildren<InventorySlotView>(true);
        Assert.That(slots.Length, Is.EqualTo(28));
        for (int i = 0; i < slots.Length; i++)
        {
            Assert.That(slots[i].gameObject.activeSelf, Is.True);
            if (i < expected.Length)
            {
                Assert.That(slots[i].Item, Is.SameAs(expected[i]), "Slot at index " + i);
            }
            else
            {
                Assert.That(slots[i].Item, Is.Null, "Empty slot at index " + i);
            }
        }
    }
}
