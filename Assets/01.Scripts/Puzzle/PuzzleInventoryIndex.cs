using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class PuzzleInventoryIndex : MonoBehaviour
{
    [Header("Inventory Source")]
    [SerializeField] private InventoryManager inventory;

    [Header("Index Layout")]
    [SerializeField] private RectTransform contentRoot;
    [SerializeField] private PuzzleInventoryIndexItem itemPrefab;
    [SerializeField] private Vector2 itemSize = new Vector2(220f, 72f);
    [SerializeField] private float itemSpacing = 80f;
    [SerializeField] private bool hideWhenEmpty = false;
    [SerializeField] private bool showQuantity = true;

    private void Awake()
    {
        RebuildReferences();
    }

    private void OnEnable()
    {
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
        Refresh();
    }

    public void Refresh()
    {
        RebuildReferences();
        ClearItems();

        InventoryManager source = inventory != null ? inventory : GameServices.Inventory;
        if (source == null)
        {
            SetVisible(!hideWhenEmpty);
            return;
        }

        var items = source.Items;
        bool hasItems = items != null && items.Count > 0;
        SetVisible(hasItems || !hideWhenEmpty);
        if (!hasItems)
        {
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
        background.raycastTarget = false;
        CanvasGroup canvasGroup = itemObject.GetComponent<CanvasGroup>();
        canvasGroup.blocksRaycasts = false;
        canvasGroup.interactable = false;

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
        if (contentRoot != null)
        {
            contentRoot.gameObject.SetActive(visible);
        }
    }

    private void RebuildReferences()
    {
        contentRoot = contentRoot != null ? contentRoot : FindChildComponent<RectTransform>("InventoryIndexContent");
        if (contentRoot == null)
        {
            contentRoot = CreateContentRoot();
        }

        inventory = inventory != null ? inventory : GameServices.Inventory;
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
}
