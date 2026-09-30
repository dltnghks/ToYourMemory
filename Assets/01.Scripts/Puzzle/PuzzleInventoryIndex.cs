using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class PuzzleInventoryIndex : MonoBehaviour, IScrollHandler
{
    [Header("Inventory Source")]
    [SerializeField] private InventoryManager inventory;

    [Header("Index Layout")]
    [SerializeField] private RectTransform contentRoot;
    [SerializeField] private Transform slotRoot;
    [SerializeField] private PuzzleInventoryIndexItem itemPrefab;
    [SerializeField] private Vector2 itemSize = new Vector2(220f, 72f);
    [SerializeField] private float itemSpacing = 80f;
    [SerializeField] private bool hideWhenEmpty = false;
    [SerializeField] private bool showQuantity = true;
    [SerializeField] private int maxItemCount = 6;

    private int firstVisibleItemIndex;
    private int maxScrollOffset;

    private void Awake()
    {
        RebuildReferences();
    }

    private void OnEnable()
    {
        firstVisibleItemIndex = 0;
        EventBus.Subscribe<InventoryChangedEvent>(HandleInventoryChanged);
        Refresh();
    }

    private void OnDisable()
    {
        EventBus.Unsubscribe<InventoryChangedEvent>(HandleInventoryChanged);
    }

    public void SetInventory(InventoryManager targetInventory)
    {
        inventory = targetInventory;
        firstVisibleItemIndex = 0;
        Refresh();
    }

    public void OnScroll(PointerEventData eventData)
    {
        if (!UseFixedSlots() || Mathf.Approximately(eventData.scrollDelta.y, 0f))
        {
            return;
        }

        if (ScrollBy(eventData.scrollDelta.y < 0f ? 1 : -1))
        {
            eventData.Use();
        }
    }

    public void ScrollDown()
    {
        ScrollBy(1);
    }

    public void ScrollUp()
    {
        ScrollBy(-1);
    }

    private bool ScrollBy(int direction)
    {
        int nextIndex = Mathf.Clamp(firstVisibleItemIndex + direction, 0, maxScrollOffset);
        if (nextIndex == firstVisibleItemIndex)
        {
            return false;
        }

        firstVisibleItemIndex = nextIndex;
        Refresh();
        return true;
    }

    public void Refresh()
    {
        RebuildReferences();
        ClearItems();

        InventoryManager source = inventory != null ? inventory : GameServices.Inventory;
        if (source == null)
        {
            firstVisibleItemIndex = 0;
            maxScrollOffset = 0;
            SetFixedSlotsEmpty();
            SetVisible(!hideWhenEmpty);
            RefreshSelection();
            return;
        }

        IReadOnlyList<InventoryItemStack> items = source.Items;
        bool hasItems = items != null && items.Count > 0;
        SetVisible(hasItems || !hideWhenEmpty);
        if (UseFixedSlots())
        {
            RefreshFixedSlots(items, hasItems);
            RefreshSelection();
            return;
        }

        if (!hasItems)
        {
            RefreshSelection();
            return;
        }

        int itemIndex = 0;
        for (int i = 0; i < items.Count; i++)
        {
            InventoryItemStack stack = items[i];
            if (stack.Item == null)
            {
                continue;
            }

            PuzzleInventoryIndexItem itemView = CreateItemView(itemIndex);
            itemView.Set(stack, showQuantity);
            itemIndex++;
        }

        RefreshSelection();
    }

    private void RefreshSelection()
    {
        PuzzleItemUseController controller = GetComponentInParent<PuzzleItemUseController>();
        if (controller == null)
        {
            return;
        }

        ItemDefinition selectedItem = controller.SelectedItem;
        PuzzleInventoryIndexItem selectedSlot = null;
        PuzzleInventoryIndexItem[] slots = GetComponentsInChildren<PuzzleInventoryIndexItem>(true);
        for (int i = 0; i < slots.Length; i++)
        {
            PuzzleInventoryIndexItem slot = slots[i];
            if (slot == null)
            {
                continue;
            }

            bool shouldSelect = selectedSlot == null && selectedItem != null && slot.CurrentStack.Item == selectedItem;
            slot.SetSelected(shouldSelect);
            if (shouldSelect)
            {
                selectedSlot = slot;
            }
        }

        controller.RebindSelectedSlot(selectedSlot);
    }

    private void HandleInventoryChanged(InventoryChangedEvent changedEvent)
    {
        if (inventory == null || changedEvent.Inventory == inventory)
        {
            inventory = changedEvent.Inventory;
            Refresh();
        }
    }

    private PuzzleInventoryIndexItem CreateItemView(int itemIndex)
    {
        PuzzleInventoryIndexItem itemView = itemPrefab != null
            ? Instantiate(itemPrefab, contentRoot)
            : CreateFallbackItemView();

        itemView.gameObject.SetActive(true);
        RectTransform itemRect = itemView.GetComponent<RectTransform>();
        if (itemRect != null)
        {
            itemRect.anchorMin = new Vector2(0f, 1f);
            itemRect.anchorMax = new Vector2(0f, 1f);
            itemRect.pivot = new Vector2(0f, 1f);
            itemRect.anchoredPosition = new Vector2(0f, -itemIndex * itemSpacing);
            itemRect.sizeDelta = itemSize;
        }

        return itemView;
    }

    private PuzzleInventoryIndexItem CreateFallbackItemView()
    {
        GameObject itemObject = new GameObject("InventoryIndexItem", typeof(RectTransform), typeof(CanvasGroup), typeof(Image), typeof(PuzzleInventoryIndexItem));
        itemObject.transform.SetParent(contentRoot, false);

        Image background = itemObject.GetComponent<Image>();
        background.color = new Color(0.08f, 0.1f, 0.14f, 0.9f);
        background.raycastTarget = true;
        CanvasGroup canvasGroup = itemObject.GetComponent<CanvasGroup>();
        canvasGroup.blocksRaycasts = true;
        canvasGroup.interactable = true;

        GameObject iconObject = CreateChild(itemObject.transform, "Icon", new Vector2(56f, 56f), new Vector2(12f, -8f));
        Image icon = iconObject.AddComponent<Image>();
        icon.raycastTarget = false;

        GameObject nameObject = CreateChild(itemObject.transform, "NameText", new Vector2(130f, 32f), new Vector2(78f, -12f));
        TMP_Text nameText = nameObject.AddComponent<TextMeshProUGUI>();
        nameText.fontSize = 18f;
        nameText.color = Color.white;
        nameText.alignment = TextAlignmentOptions.MidlineLeft;
        nameText.raycastTarget = false;

        GameObject quantityObject = CreateChild(itemObject.transform, "QuantityText", new Vector2(48f, 24f), new Vector2(164f, -46f));
        TMP_Text quantityText = quantityObject.AddComponent<TextMeshProUGUI>();
        quantityText.fontSize = 14f;
        quantityText.color = new Color(0.78f, 0.84f, 0.92f, 1f);
        quantityText.alignment = TextAlignmentOptions.MidlineRight;
        quantityText.raycastTarget = false;

        return itemObject.GetComponent<PuzzleInventoryIndexItem>();
    }

    private GameObject CreateChild(Transform parent, string childName, Vector2 size, Vector2 position)
    {
        GameObject child = new GameObject(childName, typeof(RectTransform));
        RectTransform rect = child.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
        return child;
    }

    private void ClearItems()
    {
        if (contentRoot == null)
        {
            return;
        }

        for (int i = contentRoot.childCount - 1; i >= 0; i--)
        {
            Destroy(contentRoot.GetChild(i).gameObject);
        }
    }

    private void SetVisible(bool visible)
    {
        if (UseFixedSlots() && slotRoot != null)
        {
            slotRoot.gameObject.SetActive(visible);
        }
        else if (contentRoot != null)
        {
            contentRoot.gameObject.SetActive(visible);
        }
    }

    private void RebuildReferences()
    {
        contentRoot = contentRoot != null ? contentRoot : FindChildComponent<RectTransform>("InventoryIndexContent");
        slotRoot = slotRoot != null ? slotRoot : FindChildTransform("SlotGroup");
        if (contentRoot == null && slotRoot == null)
        {
            contentRoot = CreateContentRoot();
        }

        inventory = inventory != null ? inventory : GameServices.Inventory;
    }

    private bool UseFixedSlots()
    {
        return slotRoot != null;
    }

    private void RefreshFixedSlots(IReadOnlyList<InventoryItemStack> items, bool hasItems)
    {
        PuzzleInventoryIndexItem[] slots = slotRoot.GetComponentsInChildren<PuzzleInventoryIndexItem>(true);
        int slotLimit = Mathf.Min(Mathf.Max(0, maxItemCount), slots.Length);
        int itemCount = 0;
        if (items != null)
        {
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i].Item != null)
                {
                    itemCount++;
                }
            }
        }

        maxScrollOffset = Mathf.Max(0, itemCount - slotLimit);
        firstVisibleItemIndex = Mathf.Clamp(firstVisibleItemIndex, 0, maxScrollOffset);

        for (int i = 0; i < slots.Length; i++)
        {
            PuzzleInventoryIndexItem slot = slots[i];
            if (slot == null)
            {
                continue;
            }

            slot.gameObject.SetActive(i < slotLimit);
            slot.Clear();
        }

        if (!hasItems || slotLimit == 0)
        {
            return;
        }

        int itemIndex = 0;
        int visibleIndex = 0;
        for (int i = 0; i < items.Count && visibleIndex < slotLimit; i++)
        {
            InventoryItemStack stack = items[i];
            if (stack.Item == null)
            {
                continue;
            }

            if (itemIndex++ < firstVisibleItemIndex)
            {
                continue;
            }

            slots[visibleIndex].Set(stack, showQuantity);
            visibleIndex++;
        }
    }

    private void SetFixedSlotsEmpty()
    {
        if (slotRoot == null)
        {
            return;
        }

        PuzzleInventoryIndexItem[] slots = slotRoot.GetComponentsInChildren<PuzzleInventoryIndexItem>(true);
        for (int i = 0; i < slots.Length; i++)
        {
            slots[i]?.Clear();
        }
    }

    private RectTransform CreateContentRoot()
    {
        RectTransform parent = transform as RectTransform;
        if (parent == null)
        {
            return null;
        }

        GameObject contentObject = new GameObject("InventoryIndexContent", typeof(RectTransform));
        RectTransform content = contentObject.GetComponent<RectTransform>();
        content.SetParent(parent, false);
        content.anchorMin = new Vector2(0f, 0.5f);
        content.anchorMax = new Vector2(0f, 0.5f);
        content.pivot = new Vector2(0f, 0.5f);
        content.anchoredPosition = new Vector2(32f, 0f);
        content.sizeDelta = new Vector2(itemSize.x, 720f);
        return content;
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

    private Transform FindChildTransform(string childName)
    {
        Transform[] children = GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < children.Length; i++)
        {
            if (children[i].name == childName)
            {
                return children[i];
            }
        }

        return null;
    }
}
