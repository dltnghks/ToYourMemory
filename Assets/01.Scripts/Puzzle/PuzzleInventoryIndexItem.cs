using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class PuzzleInventoryIndexItem : MonoBehaviour
{
    [SerializeField] private Image iconImage;
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private TMP_Text quantityText;
    [SerializeField] private Color emptyIconColor = new Color(0.72f, 0.78f, 0.86f, 1f);

    private void Awake()
    {
        RebuildReferences();
    }

    public void Set(InventoryItemStack stack, bool showQuantity)
    {
        RebuildReferences();
        ItemDefinition item = stack.Item;
        if (item == null)
        {
            return;
        }

        if (iconImage != null)
        {
            iconImage.sprite = item.Icon;
            iconImage.color = item.Icon != null ? Color.white : emptyIconColor;
            iconImage.preserveAspect = true;
        }

        if (nameText != null)
        {
            nameText.text = item.DisplayName;
        }

        if (quantityText != null)
        {
            quantityText.gameObject.SetActive(showQuantity && stack.Quantity > 1);
            quantityText.text = stack.Quantity > 1 ? $"x{stack.Quantity}" : string.Empty;
        }
    }

    private void RebuildReferences()
    {
        iconImage = iconImage != null ? iconImage : FindChildComponent<Image>("Icon");
        nameText = nameText != null ? nameText : FindChildComponent<TMP_Text>("NameText");
        quantityText = quantityText != null ? quantityText : FindChildComponent<TMP_Text>("QuantityText");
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
