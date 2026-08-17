using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class PuzzleItemUseController : MonoBehaviour
{
    [Header("Item Preview")]
    [SerializeField] private RectTransform previewRoot;
    [SerializeField] private Image previewImage;

    private Canvas previewCanvas;
    private RectTransform previewCanvasRect;
    private ItemDefinition selectedItem;
    private PuzzleInventoryIndexItem selectedSlot;

    private InventoryManager Inventory => GameServices.Inventory;

    public ItemDefinition SelectedItem => selectedItem;
    public bool IsUsingItem => selectedItem != null;

    private void Awake()
    {
        RebuildReferences();
        CancelUse();
    }

    private void Update()
    {
        if (!IsUsingItem)
        {
            return;
        }

        if ((Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) ||
            (Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame))
        {
            CancelUse();
            return;
        }

        UpdatePreviewPosition(GetPointerPosition());
    }

    private void OnDisable()
    {
        CancelUse();
    }

    public bool BeginUse(InventoryItemStack stack)
    {
        return stack.Item != null && BeginUse(stack.Item);
    }

    public bool ToggleUse(InventoryItemStack stack, PuzzleInventoryIndexItem slot)
    {
        if (slot != null && selectedSlot == slot && selectedItem == stack.Item)
        {
            CancelUse();
            return false;
        }

        ClearSelectedSlot();
        if (!BeginUse(stack))
        {
            return false;
        }

        selectedSlot = slot;
        selectedSlot?.SetSelected(true);
        return true;
    }

    public bool BeginUse(ItemDefinition item)
    {
        RebuildReferences();
        if (item == null || Inventory == null || !Inventory.HasItem(item))
        {
            CancelUse();
            return false;
        }

        selectedItem = item;
        ShowPreview(item);
        UpdatePreviewPosition(GetPointerPosition());
        return true;
    }

    public void CancelUse()
    {
        ClearSelectedSlot();
        selectedItem = null;
        HidePreview();
    }

    public bool TryUseOnTarget(IPuzzleItemUseTarget target)
    {
        if (!IsUsingItem || target == null || !target.CanUseItem(selectedItem))
        {
            return false;
        }

        if (!target.UseItem(selectedItem))
        {
            return false;
        }

        if (target.ConsumeItem && (Inventory == null || !Inventory.UseItem(selectedItem)))
        {
            return false;
        }

        if (target.ConsumeItem)
        {
            CancelUse();
        }

        return true;
    }

    internal void RebindSelectedSlot(PuzzleInventoryIndexItem slot)
    {
        if (selectedSlot != null && selectedSlot != slot)
        {
            selectedSlot.SetSelected(false);
        }

        selectedSlot = slot;
        selectedSlot?.SetSelected(true);
    }

    private void ClearSelectedSlot()
    {
        if (selectedSlot != null)
        {
            selectedSlot.SetSelected(false);
            selectedSlot = null;
        }
    }

    private void ShowPreview(ItemDefinition item)
    {
        if (previewImage == null)
        {
            return;
        }

        Sprite preview = item.Preview != null ? item.Preview : item.Icon;
        ItemPreviewTransform settings = item.PreviewTransform;
        previewImage.sprite = preview;
        previewImage.color = new Color(1f, 1f, 1f, settings.alpha);
        previewImage.preserveAspect = true;
        previewImage.raycastTarget = false;
        previewImage.gameObject.SetActive(true);
        previewImage.rectTransform.sizeDelta = settings.sizeDelta;
        previewImage.rectTransform.pivot = settings.pivot;
        previewImage.rectTransform.localScale = settings.localScale;
        previewImage.rectTransform.localRotation = Quaternion.Euler(0f, 0f, settings.rotationZ);
    }

    private void HidePreview()
    {
        if (previewImage != null)
        {
            previewImage.gameObject.SetActive(false);
        }
    }

    private void UpdatePreviewPosition(Vector2 screenPosition)
    {
        if (previewImage == null || !previewImage.gameObject.activeSelf || previewCanvasRect == null)
        {
            return;
        }

        Camera eventCamera = previewCanvas != null && previewCanvas.renderMode != RenderMode.ScreenSpaceOverlay
            ? previewCanvas.worldCamera
            : null;

        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
                previewCanvasRect,
                screenPosition,
                eventCamera,
                out Vector2 localPoint))
        {
            previewImage.rectTransform.anchoredPosition = localPoint + GetPointerOffset();
        }
    }

    private Vector2 GetPointerOffset()
    {
        return selectedItem != null ? selectedItem.PreviewTransform.pointerOffset : Vector2.zero;
    }

    private Vector2 GetPointerPosition()
    {
        return Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
    }

    private void RebuildReferences()
    {
        previewRoot = previewRoot != null ? previewRoot : FindChildComponent<RectTransform>("ItemUsePreviewRoot");
        previewImage = previewImage != null ? previewImage : FindChildComponent<Image>("ItemUsePreview");

        if (previewRoot == null || previewImage == null)
        {
            return;
        }

        previewCanvas = previewRoot.GetComponentInParent<Canvas>();
        previewCanvasRect = previewRoot;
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

public interface IPuzzleItemUseTarget
{
    bool ConsumeItem { get; }
    bool CanUseItem(ItemDefinition item);
    bool UseItem(ItemDefinition item);
}
