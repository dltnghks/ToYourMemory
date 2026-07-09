using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class InventorySlotView : MonoBehaviour, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    public static InventoryItemStack DraggedStack { get; private set; }

    [SerializeField] private Image iconImage;
    [SerializeField] private Image backgroundImage;
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private TMP_Text descriptionText;
    [SerializeField] private TMP_Text quantityText;
    [SerializeField] private Color emptyIconColor = new Color(0.72f, 0.78f, 0.86f, 1f);
    [SerializeField] private Color selectedColor = new Color(0.34f, 0.42f, 0.52f, 1f);
    [SerializeField] private Vector2 dragPreviewSize = new Vector2(64f, 64f);
    [Range(0.1f, 1f)]
    [SerializeField] private float dragPreviewAlpha = 0.86f;

    private InventoryItemStack currentStack;
    private Color normalBackgroundColor;
    private bool hasNormalBackgroundColor;
    private System.Action<InventorySlotView, InventoryItemStack> clicked;
    private GameObject dragPreviewObject;
    private Image dragPreviewImage;
    private Canvas dragPreviewCanvas;
    private RectTransform dragPreviewRoot;
    private RectTransform dragPreviewRect;

    private void Awake()
    {
        RebuildReferences();
        CacheNormalBackgroundColor();
    }

    private void OnDisable()
    {
        if (DraggedStack.Item == currentStack.Item)
        {
            DraggedStack = default;
        }

        ClearDragPreview();
    }

    public void Set(InventoryItemStack stack, System.Action<InventorySlotView, InventoryItemStack> onClicked)
    {
        RebuildReferences();
        CacheNormalBackgroundColor();

        currentStack = stack;
        clicked = onClicked;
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

        if (descriptionText != null)
        {
            descriptionText.text = string.IsNullOrWhiteSpace(item.Description) ? item.ItemId : item.Description;
        }

        if (quantityText != null)
        {
            quantityText.text = stack.Quantity > 1 ? $"x{stack.Quantity}" : string.Empty;
        }
    }

    public void SetSelected(bool selected)
    {
        RebuildReferences();
        CacheNormalBackgroundColor();

        if (backgroundImage != null)
        {
            backgroundImage.color = selected ? selectedColor : normalBackgroundColor;
        }
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        clicked?.Invoke(this, currentStack);
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (currentStack.Item == null)
        {
            return;
        }

        DraggedStack = currentStack;
        SetSelected(true);
        CreateDragPreview(eventData);
    }

    public void OnDrag(PointerEventData eventData)
    {
        UpdateDragPreviewPosition(eventData);
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        DraggedStack = default;
        SetSelected(false);
        ClearDragPreview();
    }

    private void RebuildReferences()
    {
        backgroundImage = backgroundImage != null ? backgroundImage : GetComponent<Image>();
        if (backgroundImage != null)
        {
            backgroundImage.raycastTarget = true;
        }

        iconImage = iconImage != null ? iconImage : FindChildComponent<Image>("Icon");
        nameText = nameText != null ? nameText : FindChildComponent<TMP_Text>("NameText");
        descriptionText = descriptionText != null ? descriptionText : FindChildComponent<TMP_Text>("DescriptionText");
        quantityText = quantityText != null ? quantityText : FindChildComponent<TMP_Text>("QuantityText");
    }

    private void CacheNormalBackgroundColor()
    {
        if (hasNormalBackgroundColor || backgroundImage == null)
        {
            return;
        }

        normalBackgroundColor = backgroundImage.color;
        hasNormalBackgroundColor = true;
    }

    private void CreateDragPreview(PointerEventData eventData)
    {
        ClearDragPreview();

        Canvas canvas = GetComponentInParent<Canvas>();
        Canvas rootCanvas = canvas != null ? canvas.rootCanvas : null;
        if (rootCanvas == null)
        {
            return;
        }

        dragPreviewObject = new GameObject("InventoryDragPreview", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
        dragPreviewObject.transform.SetParent(rootCanvas.transform, false);
        dragPreviewObject.transform.SetAsLastSibling();
        dragPreviewCanvas = rootCanvas;
        dragPreviewRoot = rootCanvas.transform as RectTransform;

        dragPreviewRect = dragPreviewObject.GetComponent<RectTransform>();
        dragPreviewRect.sizeDelta = dragPreviewSize;
        dragPreviewRect.pivot = new Vector2(0.5f, 0.5f);

        CanvasGroup canvasGroup = dragPreviewObject.GetComponent<CanvasGroup>();
        canvasGroup.blocksRaycasts = false;
        canvasGroup.interactable = false;

        dragPreviewImage = dragPreviewObject.GetComponent<Image>();
        dragPreviewImage.raycastTarget = false;
        dragPreviewImage.preserveAspect = true;

        Sprite icon = currentStack.Item != null ? currentStack.Item.Icon : null;
        dragPreviewImage.sprite = icon;
        dragPreviewImage.color = icon != null
            ? new Color(1f, 1f, 1f, dragPreviewAlpha)
            : new Color(emptyIconColor.r, emptyIconColor.g, emptyIconColor.b, dragPreviewAlpha);

        UpdateDragPreviewPosition(eventData);
    }

    private void UpdateDragPreviewPosition(PointerEventData eventData)
    {
        if (dragPreviewObject == null || eventData == null || dragPreviewRect == null)
        {
            return;
        }

        Camera eventCamera = dragPreviewCanvas != null && dragPreviewCanvas.renderMode != RenderMode.ScreenSpaceOverlay
            ? dragPreviewCanvas.worldCamera
            : null;

        if (dragPreviewRoot != null &&
            RectTransformUtility.ScreenPointToLocalPointInRectangle(dragPreviewRoot, eventData.position, eventCamera, out Vector2 localPoint))
        {
            dragPreviewRect.anchoredPosition = localPoint;
            return;
        }

        dragPreviewObject.transform.position = eventData.position;
    }

    private void ClearDragPreview()
    {
        if (dragPreviewObject == null)
        {
            return;
        }

        Destroy(dragPreviewObject);
        dragPreviewObject = null;
        dragPreviewImage = null;
        dragPreviewCanvas = null;
        dragPreviewRoot = null;
        dragPreviewRect = null;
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
