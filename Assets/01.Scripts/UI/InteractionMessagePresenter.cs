using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class InteractionMessagePresenter : MonoBehaviour
{
    [SerializeField] private RectTransform overlayRoot;
    [SerializeField] private float messageDuration = 1.6f;
    [SerializeField] private float bottomOffset = 180f;
    [SerializeField] private Color backgroundColor = new Color(0f, 0f, 0f, 0.72f);
    [SerializeField] private Color textColor = Color.white;

    private CanvasGroup messageGroup;
    private TMP_Text messageText;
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
        ShowMessage(blockedEvent.Message);
    }

    private void HandleItemAcquired(ItemAcquiredEvent acquiredEvent)
    {
        if (acquiredEvent.Item == null)
        {
            return;
        }

        string message = acquiredEvent.Quantity > 1
            ? $"{acquiredEvent.Item.DisplayName} x{acquiredEvent.Quantity} ?띾뱷"
            : $"{acquiredEvent.Item.DisplayName} ?띾뱷";
        ShowMessage(message);
    }

    private void ShowMessage(string message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return;
        }

        EnsureView();
        if (messageText == null || messageGroup == null)
        {
            return;
        }

        messageText.text = message;
        messageTimer = Mathf.Max(0.1f, messageDuration);
        messageGroup.alpha = 1f;
        messageGroup.blocksRaycasts = false;
        messageGroup.interactable = false;
        messageGroup.gameObject.SetActive(true);
        messageGroup.transform.SetAsLastSibling();
    }

    private void UpdateMessage()
    {
        if (messageGroup == null || messageTimer <= 0f)
        {
            return;
        }

        messageTimer -= Time.unscaledDeltaTime;
        if (messageTimer > 0f)
        {
            return;
        }

        messageGroup.alpha = 0f;
        messageGroup.gameObject.SetActive(false);
    }

    private void EnsureView()
    {
        if (overlayRoot == null)
        {
            Debug.LogWarning("Interaction message overlay root is missing.", this);
            return;
        }

        if (messageGroup != null && messageText != null)
        {
            return;
        }

        GameObject root = new GameObject("InteractionMessage", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
        RectTransform rootRect = root.GetComponent<RectTransform>();
        rootRect.SetParent(overlayRoot, false);
        rootRect.anchorMin = new Vector2(0.5f, 0f);
        rootRect.anchorMax = new Vector2(0.5f, 0f);
        rootRect.pivot = new Vector2(0.5f, 0f);
        rootRect.anchoredPosition = new Vector2(0f, bottomOffset);
        rootRect.sizeDelta = new Vector2(680f, 72f);

        Image background = root.GetComponent<Image>();
        background.color = backgroundColor;
        background.raycastTarget = false;

        messageGroup = root.GetComponent<CanvasGroup>();
        messageGroup.alpha = 0f;
        messageGroup.blocksRaycasts = false;
        messageGroup.interactable = false;

        GameObject textObject = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        RectTransform textRect = textObject.GetComponent<RectTransform>();
        textRect.SetParent(rootRect, false);
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = new Vector2(24f, 8f);
        textRect.offsetMax = new Vector2(-24f, -8f);

        messageText = textObject.GetComponent<TextMeshProUGUI>();
        messageText.alignment = TextAlignmentOptions.Center;
        messageText.color = textColor;
        messageText.fontSize = 28f;
        messageText.textWrappingMode = TextWrappingModes.Normal;
        messageText.raycastTarget = false;
        root.SetActive(false);
    }
}
