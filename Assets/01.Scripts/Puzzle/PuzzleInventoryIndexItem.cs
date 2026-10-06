using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class PuzzleInventoryIndexItem : MonoBehaviour, IPointerClickHandler
{
    [SerializeField] private Image iconImage;
    [SerializeField] private Image backgroundImage;
    [SerializeField] private Sprite selectedBackground;
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private TMP_Text quantityText;
    [SerializeField] private Color emptyIconColor = new Color(0.72f, 0.78f, 0.86f, 1f);

    private void Awake()
    {
        RebuildReferences();
    }

    private InventoryItemStack currentStack;
    private Sprite normalBackground;
    private Outline selectionOutline;
    private bool isSelected;

    public InventoryItemStack CurrentStack => currentStack;
    public bool IsSelected => isSelected;

    public void OnPointerClick(PointerEventData eventData)
    {
        if (currentStack.Item == null)
        {
            return;
        }

        PuzzleItemUseController controller = GetComponentInParent<PuzzleItemUseController>();
        if (controller != null)
        {
            GameServices.Audio?.Play(SoundId.UiObjectClick);
            controller.ToggleUse(currentStack, this);
        }
    }

    public void Set(InventoryItemStack stack, bool showQuantity)
    {
        RebuildReferences();
        ItemDefinition item = stack.Item;
        if (item == null)
        {
            return;
        }

        currentStack = stack;
        SetSelected(false);

        if (iconImage != null)
        {
            iconImage.gameObject.SetActive(true);
            iconImage.sprite = stack.Icon;
            iconImage.color = stack.Icon != null ? Color.white : emptyIconColor;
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

    public void Clear()
    {
        RebuildReferences();
        currentStack = default;
        SetSelected(false);

        if (iconImage != null)
        {
            iconImage.sprite = null;
            iconImage.gameObject.SetActive(false);
        }

        if (nameText != null)
        {
            nameText.text = string.Empty;
            nameText.gameObject.SetActive(false);
        }

        if (quantityText != null)
        {
            quantityText.text = string.Empty;
            quantityText.gameObject.SetActive(false);
        }
    }

    private void RebuildReferences()
    {
        backgroundImage = backgroundImage != null ? backgroundImage : GetComponent<Image>();
        if (backgroundImage != null)
        {
            backgroundImage.raycastTarget = true;
            if (normalBackground == null)
            {
                normalBackground = backgroundImage.sprite;
            }
        }

        CanvasGroup canvasGroup = GetComponent<CanvasGroup>();
        if (canvasGroup != null)
        {
            canvasGroup.interactable = true;
            canvasGroup.blocksRaycasts = true;
        }

        selectionOutline = selectionOutline != null ? selectionOutline : GetComponent<Outline>();
        if (selectionOutline == null)
        {
            selectionOutline = gameObject.AddComponent<Outline>();
        }

        selectionOutline.effectColor = new Color(1f, 0.78f, 0.12f, 1f);
        selectionOutline.effectDistance = new Vector2(3f, 3f);
        selectionOutline.enabled = isSelected;

        iconImage = iconImage != null ? iconImage : FindChildComponent<Image>("Icon");
        iconImage = iconImage != null ? iconImage : CreateIconImage();
        nameText = nameText != null ? nameText : FindChildComponent<TMP_Text>("NameText");
        quantityText = quantityText != null ? quantityText : FindChildComponent<TMP_Text>("QuantityText");
    }

    private Image CreateIconImage()
    {
        GameObject iconObject = new GameObject("Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        RectTransform iconRect = iconObject.GetComponent<RectTransform>();
        iconRect.SetParent(transform, false);
        iconRect.anchorMin = new Vector2(0.5f, 0.5f);
        iconRect.anchorMax = new Vector2(0.5f, 0.5f);
        iconRect.pivot = new Vector2(0.5f, 0.5f);
        iconRect.anchoredPosition = Vector2.zero;
        iconRect.sizeDelta = new Vector2(64f, 64f);

        Image icon = iconObject.GetComponent<Image>();
        icon.raycastTarget = false;
        icon.preserveAspect = true;
        return icon;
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

    public void SetSelected(bool selected)
    {
        RebuildReferences();
        isSelected = selected;
        if (backgroundImage != null)
        {
            backgroundImage.sprite = selected && selectedBackground != null
                ? selectedBackground
                : normalBackground;
        }

        if (selectionOutline != null)
        {
            selectionOutline.enabled = selected;
        }
    }
}
