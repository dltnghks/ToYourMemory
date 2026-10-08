using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class ItemAcquiredPopup : UIPopupBase
{
    [SerializeField] private Image itemIcon;
    [SerializeField] private TMP_Text itemNameText;
    [SerializeField] private TMP_Text quantityText;
    [SerializeField] private Button confirmButton;

    private ItemDefinition item;
    private int quantity;

    protected override void Awake()
    {
        base.Awake();
        RebuildReferences();
        BindConfirmButton();
        EventBus.Subscribe<InventoryChangedEvent>(HandleInventoryChanged);
    }

    private void OnDestroy()
    {
        EventBus.Unsubscribe<InventoryChangedEvent>(HandleInventoryChanged);
    }

    private void HandleInventoryChanged(InventoryChangedEvent changedEvent)
    {
        if (IsOpen && changedEvent.Inventory == GameServices.Inventory)
        {
            RefreshView();
        }
    }

    public void SetItem(ItemDefinition nextItem, int nextQuantity)
    {
        item = nextItem;
        quantity = Mathf.Max(1, nextQuantity);
        RefreshView();
    }

    protected override void OnShow()
    {
        base.OnShow();
        RebuildReferences();
        BindConfirmButton();
        RefreshView();
    }

    private void RefreshView()
    {
        if (itemIcon != null)
        {
            InventoryManager inventory = GameServices.Inventory;
            InventoryItemStack stack = inventory != null && inventory.HasItem(item)
                ? inventory.GetItemStack(item)
                : new InventoryItemStack(item, quantity);
            itemIcon.sprite = stack.Icon;
            itemIcon.enabled = stack.Icon != null;
        }

        if (itemNameText != null)
        {
            itemNameText.text = BuildAcquiredText();
        }

        if (quantityText != null)
        {
            bool showQuantity = quantity > 1;
            quantityText.gameObject.SetActive(showQuantity);
            quantityText.text = showQuantity ? "x" + quantity : string.Empty;
        }
    }

    private string BuildAcquiredText()
    {
        if (item == null)
        {
            return string.Empty;
        }

        string itemName = $"<noparse>{item.DisplayName}</noparse>";
        if (item.UseCustomAcquiredTextColor)
        {
            string color = ColorUtility.ToHtmlStringRGBA(item.AcquiredTextColor);
            itemName = $"<color=#{color}>{itemName}</color>";
        }

        return $"`{itemName}` 획득";
    }

    private void BindConfirmButton()
    {
        if (confirmButton == null)
        {
            return;
        }

        confirmButton.onClick.RemoveListener(Close);
        confirmButton.onClick.AddListener(Close);
    }

    private void RebuildReferences()
    {
        itemIcon = itemIcon != null ? itemIcon : FindChildComponent<Image>("ItemIcon");
        itemNameText = itemNameText != null ? itemNameText : FindChildComponent<TMP_Text>("ItemName");
        quantityText = quantityText != null ? quantityText : FindChildComponent<TMP_Text>("Quantity");
        confirmButton = confirmButton != null ? confirmButton : FindChildComponent<Button>("ConfirmButton");
    }

    private T FindChildComponent<T>(string childName) where T : Component
    {
        Transform[] children = GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < children.Length; i++)
        {
            Transform child = children[i];
            if (child.name == childName && child.TryGetComponent(out T component))
            {
                return component;
            }
        }

        return null;
    }
}
