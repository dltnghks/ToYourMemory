using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(Button))]
public sealed class InventorySlotView : MonoBehaviour
{
    public static InventoryItemStack DraggedStack { get; private set; }

    [SerializeField] private Image iconImage;
    [SerializeField] private TMP_Text quantityText;
    [SerializeField] private UIButtonStateVisual stateVisual;
    [SerializeField] private InventorySelectionBorder selectionBorder;

    private Button button;
    private bool isSelected;
    private InventoryItemStack currentStack;
    private System.Action<InventorySlotView, InventoryItemStack> clicked;

    public ItemDefinition Item => currentStack.Item;

    private void Awake()
    {
        RebuildReferences();
        BindButton();
    }

    private void OnDestroy()
    {
        if (button != null)
        {
            button.onClick.RemoveListener(HandleClicked);
        }
    }

    public void Set(InventoryItemStack stack, System.Action<InventorySlotView, InventoryItemStack> onClicked)
    {
        RebuildReferences();
        currentStack = stack;
        clicked = onClicked;

        ItemDefinition item = stack.Item;
        if (iconImage != null)
        {
            iconImage.sprite = stack.Icon;
            iconImage.color = stack.Icon != null ? Color.white : Color.clear;
            iconImage.preserveAspect = true;
        }

        if (quantityText != null)
        {
            quantityText.text = item != null && stack.Quantity > 1 ? $"x{stack.Quantity}" : string.Empty;
        }

        if (button != null)
        {
            button.interactable = item != null;
        }

        SetSelected(false);
    }

    public void Clear()
    {
        Set(default, null);
    }

    public void SetSelected(bool selected)
    {
        RebuildReferences();
        isSelected = selected && currentStack.Item != null;
        if (stateVisual != null)
        {
            stateVisual.SetSelected(isSelected);
        }

        if (selectionBorder != null)
        {
            selectionBorder.enabled = isSelected;
        }

    }

    private void HandleClicked()
    {
        if (currentStack.Item != null)
        {
            clicked?.Invoke(this, currentStack);
        }
    }

    private void RebuildReferences()
    {
        button = button != null ? button : GetComponent<Button>();
        iconImage = iconImage != null ? iconImage : FindChildComponent<Image>("IconImage");
        quantityText = quantityText != null ? quantityText : FindChildComponent<TMP_Text>("QuantityText");
        stateVisual = stateVisual != null ? stateVisual : GetComponent<UIButtonStateVisual>();
        selectionBorder = selectionBorder != null
            ? selectionBorder
            : FindChildComponent<InventorySelectionBorder>("SelectionBorder");
        if (selectionBorder == null)
        {
            GameObject borderObject = new GameObject("SelectionBorder", typeof(RectTransform), typeof(InventorySelectionBorder));
            borderObject.layer = gameObject.layer;
            RectTransform borderRect = (RectTransform)borderObject.transform;
            borderRect.SetParent(transform, false);
            borderRect.anchorMin = Vector2.zero;
            borderRect.anchorMax = Vector2.one;
            borderRect.offsetMin = Vector2.zero;
            borderRect.offsetMax = Vector2.zero;
            selectionBorder = borderObject.GetComponent<InventorySelectionBorder>();
            selectionBorder.color = new Color(1f, 0.78f, 0.12f, 1f);
            selectionBorder.raycastTarget = false;
        }

        Outline legacyOutline = GetComponent<Outline>();
        if (legacyOutline != null)
        {
            legacyOutline.enabled = false;
        }

        selectionBorder.enabled = isSelected;

    }

    private void BindButton()
    {
        if (button == null)
        {
            return;
        }

        UIButtonSound.ConfigureDefault(button);
        button.onClick.RemoveListener(HandleClicked);
        button.onClick.AddListener(HandleClicked);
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
