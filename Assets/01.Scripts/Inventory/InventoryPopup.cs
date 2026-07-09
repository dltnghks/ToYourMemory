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

    private InventoryManager inventory;

    protected override void Awake()
    {
        base.Awake();
        RebuildReferences();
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

            slot.Set(stack);
        }
    }

    private void RebuildReferences()
    {
        contentRoot = contentRoot != null ? contentRoot : FindChildComponent<RectTransform>("Content");
        emptyText = emptyText != null ? emptyText : FindChildComponent<TMP_Text>("EmptyText");
        closeButton = closeButton != null ? closeButton : FindChildComponent<Button>("CloseButton");
        slotPrefab = slotPrefab != null ? slotPrefab : FindChildComponent<InventorySlotView>("InventorySlot");
    }

    private void BindButtons()
    {
        if (closeButton == null)
        {
            return;
        }

        closeButton.onClick.RemoveListener(Close);
        closeButton.onClick.AddListener(Close);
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
