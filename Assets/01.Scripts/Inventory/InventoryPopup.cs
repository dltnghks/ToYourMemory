using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class InventoryPopup : UIPopupBase
{
    [Header("Prefab References")]
    [SerializeField] private RectTransform gridContent;
    [SerializeField] private ScrollRect gridScrollRect;
    [SerializeField] private ScrollRectRowSnap gridRowSnap;
    [SerializeField] private TMP_Text emptyText;
    [SerializeField] private Button closeButton;
    [SerializeField] private Button useButton;
    [SerializeField] private InventorySlotView slotPrefab;

    [Header("Selected Item")]
    [SerializeField] private Image previewImage;
    [SerializeField] private TMP_Text selectedNameText;
    [SerializeField] private TMP_Text selectedDescriptionText;
    [SerializeField] private TMP_Text selectedQuantityText;
    [Header("Unavailable Use Feedback")]
    [SerializeField] private RectTransform speechBubble;
    [SerializeField] private CanvasGroup speechBubbleCanvasGroup;
    [SerializeField, Min(0f)] private float speechBubbleVisibleSeconds = 2f;
    [SerializeField, Min(0.01f)] private float speechBubbleFadeSeconds = 0.35f;
    [Min(1)]
    [SerializeField] private int minimumVisibleSlotCount = 16;
    [SerializeField] private string emptyTitle = "아이템이 없습니다.";
    [TextArea]
    [SerializeField] private string emptyDescription = "새로운 아이템을 찾으면 여기에 표시됩니다.";
    [SerializeField] private string unavailableUseMessage = "아이템은 퍼즐 안에서 사용할 수 있어.";

    private readonly List<InventoryItemStack> displayItems = new List<InventoryItemStack>();
    private readonly List<InventorySlotView> spawnedSlots = new List<InventorySlotView>();

    private InventoryManager inventory;
    private ItemDefinition selectedItem;
    private int selectedQuantity;
    private Coroutine speechBubbleRoutine;

    protected override void Awake()
    {
        base.Awake();
        RebuildReferences();
        EnsureGridRowSnap();
        BindButtons();
        EventBus.Subscribe<InventoryChangedEvent>(HandleInventoryChanged);
    }

    private void OnDestroy()
    {
        EventBus.Unsubscribe<InventoryChangedEvent>(HandleInventoryChanged);
    }

    private void Update()
    {
        if (!IsOpen || Keyboard.current == null)
        {
            return;
        }

        if (Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            Close();
        }
    }

    public void SetInventory(InventoryManager targetInventory)
    {
        inventory = targetInventory;
        Refresh();
    }

    protected override void OnShow()
    {
        HideSpeechBubbleImmediately();
        Refresh();
        ResetScrollPosition();

        if (EventSystem.current != null && closeButton != null)
        {
            EventSystem.current.SetSelectedGameObject(closeButton.gameObject);
        }
    }

    protected override void OnHide()
    {
        HideSpeechBubbleImmediately();
    }

    private void HandleInventoryChanged(InventoryChangedEvent changedEvent)
    {
        if (inventory == null)
        {
            inventory = changedEvent.Inventory;
        }

        if (changedEvent.Inventory == inventory)
        {
            Refresh();
        }
    }

    private void Refresh()
    {
        RebuildReferences();
        EnsureGridRowSnap();
        if (gridContent == null || slotPrefab == null)
        {
            return;
        }

        RebuildDisplayItems();
        ValidateSelection();
        RebuildSlots();
        gridRowSnap?.RefreshLayout();
        RefreshDetail();
    }

    private void RebuildDisplayItems()
    {
        displayItems.Clear();
        if (inventory == null)
        {
            return;
        }

        IReadOnlyList<InventoryItemStack> inventoryItems = inventory.Items;
        for (int i = 0; i < inventoryItems.Count; i++)
        {
            InventoryItemStack stack = inventoryItems[i];
            if (stack.Item != null && stack.Quantity > 0)
            {
                displayItems.Add(stack);
            }
        }

        displayItems.Sort(CompareItemStacks);
    }

    private void ValidateSelection()
    {
        selectedQuantity = 0;
        for (int i = 0; i < displayItems.Count; i++)
        {
            InventoryItemStack stack = displayItems[i];
            if (stack.Item != selectedItem)
            {
                continue;
            }

            selectedQuantity = stack.Quantity;
            return;
        }

        if (displayItems.Count == 0)
        {
            selectedItem = null;
            return;
        }

        selectedItem = displayItems[0].Item;
        selectedQuantity = displayItems[0].Quantity;
    }

    private void RebuildSlots()
    {
        CacheSlots();
        EnsureSlotCapacity(Mathf.Max(minimumVisibleSlotCount, displayItems.Count));

        for (int i = 0; i < spawnedSlots.Count; i++)
        {
            InventorySlotView slot = spawnedSlots[i];
            slot.gameObject.SetActive(true);

            if (i < displayItems.Count)
            {
                InventoryItemStack stack = displayItems[i];
                slot.Set(stack, HandleSlotSelected);
                slot.SetSelected(stack.Item == selectedItem);
            }
            else
            {
                slot.Clear();
            }
        }
    }

    private void CacheSlots()
    {
        spawnedSlots.Clear();
        InventorySlotView[] slots = gridContent.GetComponentsInChildren<InventorySlotView>(true);
        for (int i = 0; i < slots.Length; i++)
        {
            InventorySlotView slot = slots[i];
            if (slot != null)
            {
                spawnedSlots.Add(slot);
            }
        }
    }

    private void EnsureSlotCapacity(int requiredSlotCount)
    {
        while (spawnedSlots.Count < requiredSlotCount)
        {
            InventorySlotView slot = Instantiate(slotPrefab, gridContent);
            slot.gameObject.SetActive(true);
            spawnedSlots.Add(slot);
        }
    }

    private void HandleSlotSelected(InventorySlotView slot, InventoryItemStack stack)
    {
        if (stack.Item == null)
        {
            return;
        }

        if (selectedItem != stack.Item)
        {
            HideSpeechBubbleImmediately();
        }

        selectedItem = stack.Item;
        selectedQuantity = stack.Quantity;
        RefreshSlotSelection();
        RefreshDetail();
    }

    private void RefreshSlotSelection()
    {
        for (int i = 0; i < spawnedSlots.Count; i++)
        {
            InventorySlotView slot = spawnedSlots[i];
            if (slot != null)
            {
                slot.SetSelected(slot.Item == selectedItem);
            }
        }
    }

    private void RefreshDetail()
    {
        bool hasSelection = selectedItem != null;

        if (emptyText != null)
        {
            emptyText.gameObject.SetActive(!hasSelection);
        }

        if (previewImage != null)
        {
            InventoryItemStack stack = inventory != null
                ? inventory.GetItemStack(selectedItem)
                : new InventoryItemStack(selectedItem, selectedQuantity);
            Sprite sprite = hasSelection ? stack.Preview : null;
            previewImage.sprite = sprite;
            previewImage.color = sprite != null ? Color.white : Color.clear;
            previewImage.preserveAspect = true;
        }

        if (selectedNameText != null)
        {
            selectedNameText.text = hasSelection ? selectedItem.DisplayName : emptyTitle;
        }

        if (selectedDescriptionText != null)
        {
            selectedDescriptionText.text = hasSelection
                ? string.IsNullOrWhiteSpace(selectedItem.Description) ? selectedItem.ItemId : selectedItem.Description
                : emptyDescription;
        }

        if (selectedQuantityText != null)
        {
            selectedQuantityText.text = hasSelection && selectedQuantity > 1 ? $"x{selectedQuantity}" : string.Empty;
        }

        if (useButton != null)
        {
            useButton.interactable = hasSelection;
        }
    }

    private void TryUseSelectedItem()
    {
        if (selectedItem == null)
        {
            return;
        }

        InventoryItemUseRequest request = new InventoryItemUseRequest(inventory, selectedItem);
        EventBus.Publish(request);
        if (request.Handled)
        {
            Close();
            return;
        }

        RebuildReferences();
        if (speechBubble == null || speechBubbleCanvasGroup == null)
        {
            EventBus.Publish(new InteractionBlockedEvent(UnavailableUseMessage));
            return;
        }

        if (speechBubbleRoutine != null)
        {
            StopCoroutine(speechBubbleRoutine);
        }

        speechBubbleCanvasGroup.alpha = 1f;
        speechBubble.gameObject.SetActive(true);
        speechBubbleRoutine = StartCoroutine(FadeSpeechBubbleAfterDelay());
    }

    private IEnumerator FadeSpeechBubbleAfterDelay()
    {
        yield return new WaitForSecondsRealtime(speechBubbleVisibleSeconds);

        float fadeSeconds = Mathf.Max(0.01f, speechBubbleFadeSeconds);
        float elapsed = 0f;
        while (elapsed < fadeSeconds)
        {
            elapsed += Time.unscaledDeltaTime;
            speechBubbleCanvasGroup.alpha = 1f - Mathf.Clamp01(elapsed / fadeSeconds);
            yield return null;
        }

        speechBubble.gameObject.SetActive(false);
        speechBubbleRoutine = null;
    }

    private void HideSpeechBubbleImmediately()
    {
        if (speechBubbleRoutine != null)
        {
            StopCoroutine(speechBubbleRoutine);
            speechBubbleRoutine = null;
        }

        if (speechBubbleCanvasGroup != null)
        {
            speechBubbleCanvasGroup.alpha = 1f;
        }

        if (speechBubble != null)
        {
            speechBubble.gameObject.SetActive(false);
        }
    }

    private void ResetScrollPosition()
    {
        if (gridScrollRect == null)
        {
            return;
        }

        Canvas.ForceUpdateCanvases();
        gridScrollRect.verticalNormalizedPosition = 1f;
        gridRowSnap?.RefreshLayout();
    }

    private void RebuildReferences()
    {
        gridContent = gridContent != null ? gridContent : FindChildComponent<RectTransform>("GridContent");
        gridScrollRect = gridScrollRect != null ? gridScrollRect : FindChildComponent<ScrollRect>("GridScrollView");
        emptyText = emptyText != null ? emptyText : FindChildComponent<TMP_Text>("EmptyText");
        closeButton = closeButton != null ? closeButton : FindChildComponent<Button>("CloseButton");
        useButton = useButton != null ? useButton : FindChildComponent<Button>("UseButton");
        if (slotPrefab == null && gridContent != null)
        {
            slotPrefab = gridContent.GetComponentInChildren<InventorySlotView>(true);
        }

        previewImage = previewImage != null ? previewImage : FindChildComponent<Image>("PreviewImage");
        selectedNameText = selectedNameText != null ? selectedNameText : FindChildComponent<TMP_Text>("SelectedNameText");
        selectedDescriptionText = selectedDescriptionText != null ? selectedDescriptionText : FindChildComponent<TMP_Text>("SelectedDescriptionText");
        selectedQuantityText = selectedQuantityText != null ? selectedQuantityText : FindChildComponent<TMP_Text>("SelectedQuantityText");
        speechBubble = speechBubble != null ? speechBubble : FindChildComponent<RectTransform>("SpeechBubble");
        speechBubbleCanvasGroup = speechBubbleCanvasGroup != null ? speechBubbleCanvasGroup : speechBubble?.GetComponent<CanvasGroup>();
    }

    private void EnsureGridRowSnap()
    {
        if (gridScrollRect == null)
        {
            return;
        }

        gridRowSnap = gridRowSnap != null ? gridRowSnap : gridScrollRect.GetComponent<ScrollRectRowSnap>();
        if (gridRowSnap == null)
        {
            gridRowSnap = gridScrollRect.gameObject.AddComponent<ScrollRectRowSnap>();
        }
    }

    private void BindButtons()
    {
        if (closeButton != null)
        {
            closeButton.onClick.RemoveListener(Close);
            closeButton.onClick.AddListener(Close);
        }

        if (useButton != null)
        {
            useButton.onClick.RemoveListener(TryUseSelectedItem);
            useButton.onClick.AddListener(TryUseSelectedItem);
        }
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

    private static int CompareItemStacks(InventoryItemStack left, InventoryItemStack right)
    {
        string leftId = left.Item != null ? left.Item.ItemId : string.Empty;
        string rightId = right.Item != null ? right.Item.ItemId : string.Empty;
        return string.Compare(leftId, rightId, StringComparison.Ordinal);
    }

    private string UnavailableUseMessage => string.IsNullOrWhiteSpace(unavailableUseMessage)
        ? "아이템은 퍼즐 안에서 사용할 수 있어."
        : unavailableUseMessage;
}
