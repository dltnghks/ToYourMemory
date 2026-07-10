using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class InventoryCombinationSlotView : MonoBehaviour, IPointerClickHandler, IDropHandler
{
    [SerializeField] private Image iconImage;
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private Color emptyIconColor = new Color(0.28f, 0.32f, 0.38f, 1f);

    private System.Action<InventoryCombinationSlotView> clicked;
    private System.Action<InventoryCombinationSlotView, InventoryItemStack> dropped;
    private InventoryItemStack stack;

    public ItemDefinition Item => stack.Item;

    private void Awake()
    {
        RebuildReferences();
    }

    public void Initialize(
        System.Action<InventoryCombinationSlotView> onClicked,
        System.Action<InventoryCombinationSlotView, InventoryItemStack> onDropped)
    {
        clicked = onClicked;
        dropped = onDropped;
        Refresh();
    }

    public void Set(InventoryItemStack nextStack)
    {
        stack = nextStack;
        Refresh();
    }

    public void Clear()
    {
        stack = default;
        Refresh();
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        clicked?.Invoke(this);
    }

    public void OnDrop(PointerEventData eventData)
    {
        if (InventorySlotView.DraggedStack.Item != null)
        {
            dropped?.Invoke(this, InventorySlotView.DraggedStack);
        }
    }

    private void Refresh()
    {
        RebuildReferences();

        bool hasItem = stack.Item != null;
        if (iconImage != null)
        {
            iconImage.sprite = hasItem ? stack.Item.Icon : null;
            iconImage.color = hasItem && stack.Item.Icon != null ? Color.white : emptyIconColor;
            iconImage.preserveAspect = true;
        }

        if (nameText != null)
        {
            nameText.text = hasItem ? stack.Item.DisplayName : "Empty";
        }
    }

    private void RebuildReferences()
    {
        iconImage = iconImage != null ? iconImage : FindChildComponent<Image>("Icon");
        nameText = nameText != null ? nameText : FindChildComponent<TMP_Text>("NameText");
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
