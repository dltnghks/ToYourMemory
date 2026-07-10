using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class InventoryPopup : UIPopupBase
{
    [Header("Prefab References")]
    [SerializeField] private RectTransform contentRoot;
    [SerializeField] private TMP_Text emptyText;
    [SerializeField] private Button closeButton;
    [SerializeField] private InventorySlotView slotPrefab;
    [SerializeField] private float slotSpacing = 108f;
    [SerializeField] private LocalizedText localizedCombinationFailedMessage = new LocalizedText("inventory.combination.failed", "These items cannot be combined.");
    [SerializeField] private string combinationFailedMessage = "조합할 수 없는 아이템이야.";
    [Header("Combination")]
    [SerializeField] private InventoryCombinationSlotView combinationSlotA;
    [SerializeField] private InventoryCombinationSlotView combinationSlotB;
    [SerializeField] private Image resultIconImage;
    [SerializeField] private TMP_Text resultNameText;
    [SerializeField] private TMP_Text resultQuantityText;
    [SerializeField] private Button combineButton;
    [SerializeField] private Button clearCombinationButton;
    [SerializeField] private string emptyResultText = "Result";

    private InventoryManager inventory;
    private InventoryItemStack combinationInputA;
    private InventoryItemStack combinationInputB;
    private ItemCombinationRecipe selectedRecipe;

    protected override void Awake()
    {
        base.Awake();
        RebuildReferences();
        BindButtons();
        InitializeCombinationSlots();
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
        ClearCombination();
        Refresh();

        if (EventSystem.current != null && closeButton != null)
        {
            EventSystem.current.SetSelectedGameObject(closeButton.gameObject);
        }
    }

    private void HandleInventoryChanged(InventoryChangedEvent changedEvent)
    {
        if (inventory == null)
        {
            inventory = changedEvent.Inventory;
        }

        ClearCombination();
        Refresh();
    }

    private void Refresh()
    {
        RebuildReferences();
        if (contentRoot == null || slotPrefab == null)
        {
            return;
        }

        for (int i = contentRoot.childCount - 1; i >= 0; i--)
        {
            Destroy(contentRoot.GetChild(i).gameObject);
        }

        bool hasItems = inventory != null && inventory.Items.Count > 0;
        emptyText.gameObject.SetActive(!hasItems);
        if (!hasItems)
        {
            return;
        }

        foreach (InventoryItemStack stack in inventory.Items)
        {
            if (stack.Item == null)
            {
                continue;
            }

            InventorySlotView slot = Instantiate(slotPrefab, contentRoot);
            slot.gameObject.SetActive(true);
            RectTransform slotRect = slot.GetComponent<RectTransform>();
            if (slotRect != null)
            {
                int slotIndex = contentRoot.childCount - 1;
                slotRect.anchorMin = new Vector2(0f, 1f);
                slotRect.anchorMax = new Vector2(1f, 1f);
                slotRect.pivot = new Vector2(0.5f, 1f);
                slotRect.anchoredPosition = new Vector2(0f, -slotIndex * slotSpacing);
                slotRect.sizeDelta = new Vector2(0f, slotRect.sizeDelta.y);
            }

            slot.Set(stack, HandleInventorySlotClicked);
        }

        RefreshCombination();
    }

    private void HandleInventorySlotClicked(InventorySlotView slot, InventoryItemStack stack)
    {
        if (stack.Item == null)
        {
            return;
        }

        if (combinationInputA.Item == null)
        {
            SetCombinationInput(combinationSlotA, stack);
            return;
        }

        if (combinationInputB.Item == null)
        {
            SetCombinationInput(combinationSlotB, stack);
            return;
        }

        SetCombinationInput(combinationSlotA, stack);
        SetCombinationInput(combinationSlotB, default);
    }

    private void HandleCombinationSlotClicked(InventoryCombinationSlotView slot)
    {
        SetCombinationInput(slot, default);
    }

    private void HandleCombinationSlotDropped(InventoryCombinationSlotView slot, InventoryItemStack stack)
    {
        if (stack.Item == null)
        {
            return;
        }

        SetCombinationInput(slot, stack);
    }

    private void SetCombinationInput(InventoryCombinationSlotView slot, InventoryItemStack stack)
    {
        if (slot == null)
        {
            return;
        }

        if (slot == combinationSlotA)
        {
            combinationInputA = stack;
        }
        else if (slot == combinationSlotB)
        {
            combinationInputB = stack;
        }

        slot.Set(stack);
        RefreshCombination();
    }

    private void TryApplyCombination()
    {
        if (inventory == null ||
            combinationInputA.Item == null ||
            combinationInputB.Item == null ||
            selectedRecipe == null)
        {
            EventBus.Publish(new InteractionBlockedEvent(CombinationFailedMessage));
            return;
        }

        if (!inventory.TryApplyRecipe(selectedRecipe))
        {
            EventBus.Publish(new InteractionBlockedEvent(CombinationFailedMessage));
            return;
        }

        ClearCombination();
    }

    private void ClearCombination()
    {
        combinationInputA = default;
        combinationInputB = default;
        selectedRecipe = null;

        if (combinationSlotA != null)
        {
            combinationSlotA.Clear();
        }

        if (combinationSlotB != null)
        {
            combinationSlotB.Clear();
        }

        RefreshCombination();
    }

    private void RefreshCombination()
    {
        selectedRecipe = null;
        bool hasRecipe = inventory != null &&
                         combinationInputA.Item != null &&
                         combinationInputB.Item != null &&
                         inventory.TryFindCombination(combinationInputA.Item, combinationInputB.Item, out selectedRecipe);

        ItemDefinition resultItem = hasRecipe ? selectedRecipe.OutputItem : null;
        if (resultIconImage != null)
        {
            resultIconImage.sprite = resultItem != null ? resultItem.Icon : null;
            resultIconImage.color = resultItem != null && resultItem.Icon != null ? Color.white : new Color(0.28f, 0.32f, 0.38f, 1f);
            resultIconImage.preserveAspect = true;
        }

        if (resultNameText != null)
        {
            resultNameText.text = resultItem != null ? resultItem.DisplayName : emptyResultText;
        }

        if (resultQuantityText != null)
        {
            resultQuantityText.text = hasRecipe && selectedRecipe.OutputQuantity > 1 ? $"x{selectedRecipe.OutputQuantity}" : string.Empty;
        }

        if (combineButton != null)
        {
            combineButton.interactable = hasRecipe;
        }
    }

    private void RebuildReferences()
    {
        contentRoot = contentRoot != null ? contentRoot : FindChildComponent<RectTransform>("Content");
        emptyText = emptyText != null ? emptyText : FindChildComponent<TMP_Text>("EmptyText");
        closeButton = closeButton != null ? closeButton : FindChildComponent<Button>("CloseButton");
        slotPrefab = slotPrefab != null ? slotPrefab : FindChildComponent<InventorySlotView>("InventorySlot");
        combinationSlotA = combinationSlotA != null ? combinationSlotA : FindChildComponent<InventoryCombinationSlotView>("CombinationSlotA");
        combinationSlotB = combinationSlotB != null ? combinationSlotB : FindChildComponent<InventoryCombinationSlotView>("CombinationSlotB");
        resultIconImage = resultIconImage != null ? resultIconImage : FindChildComponent<Image>("ResultIcon");
        resultNameText = resultNameText != null ? resultNameText : FindChildComponent<TMP_Text>("ResultNameText");
        resultQuantityText = resultQuantityText != null ? resultQuantityText : FindChildComponent<TMP_Text>("ResultQuantityText");
        combineButton = combineButton != null ? combineButton : FindChildComponent<Button>("CombineButton");
        clearCombinationButton = clearCombinationButton != null ? clearCombinationButton : FindChildComponent<Button>("ClearCombinationButton");
    }

    private void BindButtons()
    {
        if (closeButton != null)
        {
            closeButton.onClick.RemoveListener(Close);
            closeButton.onClick.AddListener(Close);
        }

        if (combineButton != null)
        {
            combineButton.onClick.RemoveListener(TryApplyCombination);
            combineButton.onClick.AddListener(TryApplyCombination);
        }

        if (clearCombinationButton != null)
        {
            clearCombinationButton.onClick.RemoveListener(ClearCombination);
            clearCombinationButton.onClick.AddListener(ClearCombination);
        }
    }

    private void InitializeCombinationSlots()
    {
        if (combinationSlotA != null)
        {
            combinationSlotA.Initialize(HandleCombinationSlotClicked, HandleCombinationSlotDropped);
        }

        if (combinationSlotB != null)
        {
            combinationSlotB.Initialize(HandleCombinationSlotClicked, HandleCombinationSlotDropped);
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

    private LocalizedText CombinationFailedMessage => localizedCombinationFailedMessage.IsEmpty
        ? new LocalizedText("inventory.combination.failed", string.IsNullOrWhiteSpace(combinationFailedMessage) ? "These items cannot be combined." : combinationFailedMessage)
        : localizedCombinationFailedMessage;
}
