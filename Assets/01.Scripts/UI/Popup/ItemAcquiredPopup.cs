using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class ItemAcquiredPopup : UIPopupBase
{
    [SerializeField] private Image itemIcon;
    [SerializeField] private TMP_Text itemNameText;
    [SerializeField] private TMP_Text quantityText;
    [SerializeField] private Button closeButton;

    private ItemDefinition item;
    private int quantity;

    protected override void Awake()
    {
        base.Awake();
        RebuildReferences();
        BindCloseButton();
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
        BindCloseButton();
        RefreshView();
    }

    private void RefreshView()
    {
        if (itemIcon != null)
        {
            itemIcon.sprite = item != null ? item.Icon : null;
            itemIcon.enabled = item != null && item.Icon != null;
        }

        if (itemNameText != null)
        {
            itemNameText.text = item != null ? item.DisplayName : string.Empty;
        }

        if (quantityText != null)
        {
            quantityText.text = quantity.ToString();
        }
    }

    private void BindCloseButton()
    {
        if (closeButton == null)
        {
            return;
        }

        closeButton.onClick.RemoveListener(Close);
        closeButton.onClick.AddListener(Close);
    }

    private void RebuildReferences()
    {
        itemIcon = itemIcon != null ? itemIcon : FindChildComponent<Image>("ItemIcon");
        itemNameText = itemNameText != null ? itemNameText : FindChildComponent<TMP_Text>("ItemName");
        quantityText = quantityText != null ? quantityText : FindChildComponent<TMP_Text>("Quantity");
        closeButton = closeButton != null ? closeButton : FindChildComponent<Button>("CloseButton");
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
