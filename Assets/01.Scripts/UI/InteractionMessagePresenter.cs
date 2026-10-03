using UnityEngine;

[DisallowMultipleComponent]
public sealed class InteractionMessagePresenter : UIPresenterBase
{
    [SerializeField] private RectTransform overlayRoot;
    [SerializeField] private float messageDuration = 1.6f;
    [SerializeField] private float bottomOffset = 180f;
    [SerializeField] private Color backgroundColor = new Color(0f, 0f, 0f, 0.72f);
    [SerializeField] private Color textColor = Color.white;

    private InteractionMessageView messageView;
    private float messageTimer;

    protected override void OnInitialize()
    {
        if (Manager != null)
        {
            overlayRoot = Manager.OverlayRoot;
        }
    }

    private void OnEnable()
    {
        EventBus.Subscribe<InteractionBlockedEvent>(HandleInteractionBlocked);
    }

    private void OnDisable()
    {
        EventBus.Unsubscribe<InteractionBlockedEvent>(HandleInteractionBlocked);
    }

    private void Update()
    {
        UpdateMessage();
    }

    private void HandleInteractionBlocked(InteractionBlockedEvent blockedEvent)
    {
        ShowMessage(blockedEvent.Message);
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

        messageView = Manager.CreateOverlay<InteractionMessageView>();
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

}
