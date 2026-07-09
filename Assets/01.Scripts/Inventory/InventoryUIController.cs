using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class InventoryUIController : MonoBehaviour
{
    [SerializeField] private InventoryManager inventory;
    [SerializeField] private bool showWhenEmpty = true;
    [SerializeField] private Vector2 anchoredPosition = new Vector2(24f, -24f);
    [SerializeField] private Vector2 size = new Vector2(360f, 220f);
    [SerializeField] private Color backgroundColor = new Color(0f, 0f, 0f, 0.55f);
    [SerializeField] private Color textColor = Color.white;

    private readonly StringBuilder builder = new StringBuilder();
    private CanvasGroup panelGroup;
    private TMP_Text inventoryText;

    private void Awake()
    {
        ResolveInventory();
        EventBus.Subscribe<InventoryChangedEvent>(HandleInventoryChanged);
    }

    private void Start()
    {
        EnsureView();
        Refresh();
    }

    private void OnDestroy()
    {
        EventBus.Unsubscribe<InventoryChangedEvent>(HandleInventoryChanged);
    }

    private void HandleInventoryChanged(InventoryChangedEvent changedEvent)
    {
        if (inventory == null)
        {
            inventory = changedEvent.Inventory;
        }

        Refresh();
    }

    private void ResolveInventory()
    {
        if (inventory != null)
        {
            return;
        }

        if (GameManager.Instance != null)
        {
            inventory = GameManager.Instance.Inventory;
        }

        if (inventory == null)
        {
            inventory = FindAnyObjectByType<InventoryManager>();
        }
    }

    private void EnsureView()
    {
        if (panelGroup != null && inventoryText != null)
        {
            return;
        }

        UIManager uiManager = GameManager.Instance != null ? GameManager.Instance.UI : UIManager.Instance;
        RectTransform parent = uiManager != null ? uiManager.OverlayRoot : null;
        if (parent == null)
        {
            return;
        }

        GameObject panel = new GameObject("InventoryPanel", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
        RectTransform panelRect = panel.GetComponent<RectTransform>();
        panelRect.SetParent(parent, false);
        panelRect.anchorMin = new Vector2(0f, 1f);
        panelRect.anchorMax = new Vector2(0f, 1f);
        panelRect.pivot = new Vector2(0f, 1f);
        panelRect.anchoredPosition = anchoredPosition;
        panelRect.sizeDelta = size;

        Image background = panel.GetComponent<Image>();
        background.color = backgroundColor;
        background.raycastTarget = false;

        panelGroup = panel.GetComponent<CanvasGroup>();
        panelGroup.blocksRaycasts = false;
        panelGroup.interactable = false;

        GameObject textObject = new GameObject("InventoryText", typeof(RectTransform), typeof(TextMeshProUGUI));
        RectTransform textRect = textObject.GetComponent<RectTransform>();
        textRect.SetParent(panelRect, false);
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = new Vector2(18f, 14f);
        textRect.offsetMax = new Vector2(-18f, -14f);

        inventoryText = textObject.GetComponent<TextMeshProUGUI>();
        inventoryText.color = textColor;
        inventoryText.fontSize = 24f;
        inventoryText.alignment = TextAlignmentOptions.TopLeft;
        inventoryText.textWrappingMode = TextWrappingModes.Normal;
        inventoryText.raycastTarget = false;
    }

    private void Refresh()
    {
        EnsureView();
        ResolveInventory();

        if (panelGroup == null || inventoryText == null)
        {
            return;
        }

        if (inventory == null || inventory.Items.Count == 0)
        {
            panelGroup.alpha = showWhenEmpty ? 1f : 0f;
            inventoryText.text = "Inventory\n- Empty";
            return;
        }

        builder.Clear();
        builder.AppendLine("Inventory");
        foreach (InventoryItemStack stack in inventory.Items)
        {
            if (stack.Item == null)
            {
                continue;
            }

            builder.Append("- ");
            builder.Append(stack.Item.DisplayName);
            if (stack.Quantity > 1)
            {
                builder.Append(" x");
                builder.Append(stack.Quantity);
            }

            builder.AppendLine();
        }

        panelGroup.alpha = 1f;
        inventoryText.text = builder.ToString();
    }
}
