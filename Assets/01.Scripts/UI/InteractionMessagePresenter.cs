using UnityEngine;

[DisallowMultipleComponent]
public sealed class InteractionMessagePresenter : MonoBehaviour
{
    private const string DefaultMessageViewResourcePath = "UI/System/InteractionMessage";

    [SerializeField] private RectTransform overlayRoot;
    [SerializeField] private InteractionMessageView messageViewPrefab;
    [SerializeField] private string messageViewResourcePath = DefaultMessageViewResourcePath;
    [SerializeField] private float messageDuration = 1.6f;
    [SerializeField] private float bottomOffset = 180f;
    [SerializeField] private Color backgroundColor = new Color(0f, 0f, 0f, 0.72f);
    [SerializeField] private Color textColor = Color.white;
    [SerializeField] private LocalizedText itemAcquiredMessage = new LocalizedText("inventory.item_acquired", "{0} acquired.");
    [SerializeField] private LocalizedText itemAcquiredQuantityMessage = new LocalizedText("inventory.item_acquired.quantity", "{0} x{1} acquired.");

    private InteractionMessageView messageView;
    private float messageTimer;

    public void Initialize(RectTransform root)
    {
        overlayRoot = root;
    }

    private void OnEnable()
    {
        EventBus.Subscribe<InteractionBlockedEvent>(HandleInteractionBlocked);
        EventBus.Subscribe<ItemAcquiredEvent>(HandleItemAcquired);
    }

    private void OnDisable()
    {
        EventBus.Unsubscribe<InteractionBlockedEvent>(HandleInteractionBlocked);
        EventBus.Unsubscribe<ItemAcquiredEvent>(HandleItemAcquired);
    }

    private void Update()
    {
        UpdateMessage();
    }

    private void HandleInteractionBlocked(InteractionBlockedEvent blockedEvent)
    {
        ShowMessage(LocalizationManager.ResolveText(blockedEvent.Message));
    }

    private void HandleItemAcquired(ItemAcquiredEvent acquiredEvent)
    {
        if (acquiredEvent.Item == null)
        {
            return;
        }

        LocalizedText format = acquiredEvent.Quantity > 1 ? itemAcquiredQuantityMessage : itemAcquiredMessage;
        string itemName = acquiredEvent.Item.DisplayName;
        string message = LocalizationManager.FormatText(format, itemName, acquiredEvent.Quantity);
        ShowMessage(message);
    }

    private void ShowMessage(string message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return;
        }

        EnsureView();
        if (messageView == null)
        {
            return;
        }

        messageTimer = Mathf.Max(0.1f, messageDuration);
        messageView.Show(message);
    }

    private void UpdateMessage()
    {
        if (messageView == null || messageTimer <= 0f)
        {
            return;
        }

        messageTimer -= Time.unscaledDeltaTime;
        if (messageTimer > 0f)
        {
            return;
        }

        messageView.Hide();
    }

    private void EnsureView()
    {
        if (overlayRoot == null)
        {
            Debug.LogWarning("Interaction message overlay root is missing.", this);
            return;
        }

        if (messageView != null)
        {
            return;
        }

        InteractionMessageView prefab = ResolveMessageViewPrefab();
        if (prefab == null)
        {
            Debug.LogError($"Interaction message prefab not found in Resources: {messageViewResourcePath}", this);
            return;
        }

        ResourceManager resourceManager = GameServices.Resources;
        if (resourceManager == null)
        {
            Debug.LogError("ResourceManager is missing.", this);
            return;
        }

        messageView = resourceManager.InstantiatePrefab(prefab, overlayRoot);
        if (messageView == null)
        {
            return;
        }

        RectTransform viewRect = messageView.GetComponent<RectTransform>();
        if (viewRect != null)
        {
            viewRect.anchorMin = new Vector2(0.5f, 0f);
            viewRect.anchorMax = new Vector2(0.5f, 0f);
            viewRect.pivot = new Vector2(0.5f, 0f);
            viewRect.anchoredPosition = new Vector2(0f, bottomOffset);
            viewRect.sizeDelta = new Vector2(680f, 72f);
        }

        messageView.Configure(backgroundColor, textColor);
        messageView.Hide();
    }

    private InteractionMessageView ResolveMessageViewPrefab()
    {
        if (messageViewPrefab != null)
        {
            return messageViewPrefab;
        }

        string path = string.IsNullOrWhiteSpace(messageViewResourcePath)
            ? DefaultMessageViewResourcePath
            : messageViewResourcePath;

        ResourceManager resourceManager = GameServices.Resources;
        if (resourceManager == null)
        {
            Debug.LogError("ResourceManager is missing.", this);
            return null;
        }

        messageViewPrefab = resourceManager.LoadPrefab<InteractionMessageView>(path);
        return messageViewPrefab;
    }
}
