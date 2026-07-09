using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class UIManager : MonoBehaviour
{
    public static UIManager Instance { get; private set; }

    [Header("Root")]
    [SerializeField] private Canvas rootCanvas;
    [SerializeField] private RectTransform sceneRoot;
    [SerializeField] private RectTransform popupRoot;
    [SerializeField] private RectTransform overlayRoot;
    [SerializeField] private bool dontDestroyOnLoad = true;

    [Header("Loading")]
    [SerializeField] private string popupResourcesRootPath = "UI/Popup";
    [Header("Interaction Feedback")]
    [SerializeField] private float interactionMessageDuration = 1.6f;
    [SerializeField] private float interactionMessageBottomOffset = 180f;
    [SerializeField] private Color interactionMessageBackgroundColor = new Color(0f, 0f, 0f, 0.72f);
    [SerializeField] private Color interactionMessageTextColor = Color.white;

    private readonly List<UIPopupBase> cachedPopups = new List<UIPopupBase>();
    private readonly List<UIPopupBase> popupStack = new List<UIPopupBase>();

    private GameState stateBeforePopupPause;
    private bool pausedByPopup;
    private CanvasGroup interactionMessageGroup;
    private TMP_Text interactionMessageText;
    private float interactionMessageTimer;

    public Canvas RootCanvas => rootCanvas;
    public RectTransform SceneRoot => sceneRoot;
    public RectTransform PopupRoot => popupRoot;
    public RectTransform OverlayRoot => overlayRoot;
    public bool HasOpenPopup => popupStack.Count > 0;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        if (dontDestroyOnLoad)
        {
            DontDestroyOnLoad(gameObject);
        }

        EnsureCanvas();
        EnsureEventSystem();
        EventBus.Subscribe<InteractionBlockedEvent>(HandleInteractionBlocked);
        EventBus.Subscribe<ItemAcquiredEvent>(HandleItemAcquired);
    }

    private void OnDestroy()
    {
        EventBus.Unsubscribe<InteractionBlockedEvent>(HandleInteractionBlocked);
        EventBus.Unsubscribe<ItemAcquiredEvent>(HandleItemAcquired);

        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void Update()
    {
        UpdateInteractionMessage();
    }

    public T OpenPopup<T>(T prefab) where T : UIPopupBase
    {
        if (prefab == null)
        {
            Debug.LogError("Popup prefab is null.");
            return null;
        }

        T popup = GetOrCreate(prefab, popupRoot);
        OpenPopup((UIPopupBase)popup);
        return popup;
    }

    public T OpenPopup<T>(string resourcesPath) where T : UIPopupBase
    {
        T prefab = LoadPopupPrefab<T>(resourcesPath);
        return OpenPopup(prefab);
    }

    public void AttachSceneUI(UISceneBase sceneUI)
    {
        if (sceneUI == null)
        {
            return;
        }

        EnsureCanvas();
        ClearSceneUI(sceneUI.transform);
        sceneUI.transform.SetParent(sceneRoot, false);
        sceneUI.transform.SetAsLastSibling();
    }

    public void ClearSceneUI()
    {
        ClearSceneUI(null);
    }

    private void ClearSceneUI(Transform except)
    {
        if (sceneRoot == null)
        {
            return;
        }

        for (int i = sceneRoot.childCount - 1; i >= 0; i--)
        {
            Transform child = sceneRoot.GetChild(i);
            if (child == except)
            {
                continue;
            }

            Destroy(child.gameObject);
        }
    }

    public void OpenPopup(UIPopupBase popup)
    {
        if (popup == null)
        {
            Debug.LogError("Popup is null.");
            return;
        }

        RegisterPopup(popup);
        popup.transform.SetParent(popupRoot, false);
        popup.transform.SetAsLastSibling();

        if (!popupStack.Contains(popup))
        {
            popupStack.Add(popup);
        }

        popup.Show();
        ApplyPauseState();
    }

    public void ClosePopup(UIPopupBase popup)
    {
        if (popup == null)
        {
            return;
        }

        popup.Hide();
        popupStack.Remove(popup);
        ApplyPauseState();
    }

    public bool CloseTopPopup()
    {
        if (popupStack.Count == 0)
        {
            return false;
        }

        UIPopupBase popup = popupStack[popupStack.Count - 1];
        ClosePopup(popup);
        return true;
    }

    public void CloseAllPopups()
    {
        for (int i = popupStack.Count - 1; i >= 0; i--)
        {
            popupStack[i].Hide();
        }

        popupStack.Clear();
        ApplyPauseState();
    }

    public void Close(UIBase ui)
    {
        if (ui == null)
        {
            return;
        }

        if (ui is UIPopupBase popup)
        {
            ClosePopup(popup);
            return;
        }

        ui.Hide();
    }

    public bool HandleBack()
    {
        if (popupStack.Count == 0)
        {
            return false;
        }

        UIPopupBase popup = popupStack[popupStack.Count - 1];
        return popup.HandleBack();
    }

    public bool TryGetPopup<T>(out T popup) where T : UIPopupBase
    {
        for (int i = 0; i < cachedPopups.Count; i++)
        {
            if (cachedPopups[i] is T typedPopup)
            {
                popup = typedPopup;
                return true;
            }
        }

        popup = null;
        return false;
    }

    private void RegisterPopup(UIPopupBase popup)
    {
        if (popup == null)
        {
            return;
        }

        if (!cachedPopups.Contains(popup))
        {
            cachedPopups.Add(popup);
        }

        if (popup.Manager != this)
        {
            popup.Initialize(this);
        }
    }

    private T GetOrCreate<T>(T prefab, RectTransform parent) where T : UIPopupBase
    {
        if (parent == null)
        {
            Debug.LogError("Popup root is null.");
            return null;
        }

        for (int i = 0; i < cachedPopups.Count; i++)
        {
            if (cachedPopups[i] is T cached)
            {
                return cached;
            }
        }

        T instance = Instantiate(prefab, parent);
        instance.name = prefab.name;
        instance.transform.SetParent(parent, false);
        RegisterPopup(instance);
        return instance;
    }

    private T LoadPopupPrefab<T>(string resourcesPath) where T : UIPopupBase
    {
        string path = string.IsNullOrWhiteSpace(resourcesPath)
            ? typeof(T).Name
            : resourcesPath;

        if (!path.StartsWith(popupResourcesRootPath, StringComparison.Ordinal) && !path.Contains("/"))
        {
            path = $"{popupResourcesRootPath}/{path}";
        }

        T prefab = Resources.Load<T>(path);
        if (prefab == null)
        {
            Debug.LogError($"Popup prefab not found in Resources: {path}");
        }

        return prefab;
    }

    private void EnsureCanvas()
    {
        if (rootCanvas == null)
        {
            GameObject canvasObject = new GameObject("UIRoot", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));

            rootCanvas = canvasObject.GetComponent<Canvas>();
            rootCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            rootCanvas.sortingOrder = 100;

            if (dontDestroyOnLoad)
            {
                DontDestroyOnLoad(canvasObject);
            }

            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
        }

        sceneRoot = EnsureLayer(sceneRoot, "SceneRoot");
        popupRoot = EnsureLayer(popupRoot, "PopupRoot");
        overlayRoot = EnsureLayer(overlayRoot, "OverlayRoot");
        sceneRoot.SetSiblingIndex(0);
        popupRoot.SetSiblingIndex(1);
        overlayRoot.SetSiblingIndex(2);
    }

    private RectTransform EnsureLayer(RectTransform layer, string layerName)
    {
        if (layer != null)
        {
            return layer;
        }

        GameObject layerObject = new GameObject(layerName, typeof(RectTransform));
        RectTransform rectTransform = layerObject.GetComponent<RectTransform>();
        rectTransform.SetParent(rootCanvas.transform, false);
        rectTransform.anchorMin = Vector2.zero;
        rectTransform.anchorMax = Vector2.one;
        rectTransform.offsetMin = Vector2.zero;
        rectTransform.offsetMax = Vector2.zero;
        return rectTransform;
    }

    private void EnsureEventSystem()
    {
        if (FindFirstObjectByType<EventSystem>() != null)
        {
            return;
        }

        GameObject eventSystemObject = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        eventSystemObject.transform.SetParent(transform, false);
    }

    private void ApplyPauseState()
    {
        if (GameManager.Instance == null)
        {
            return;
        }

        bool shouldPause = false;
        for (int i = 0; i < popupStack.Count; i++)
        {
            if (popupStack[i].PauseWhileOpen)
            {
                shouldPause = true;
                break;
            }
        }

        if (shouldPause)
        {
            if (pausedByPopup)
            {
                return;
            }

            GameState currentState = GameManager.Instance.CurrentState;
            if (currentState != GameState.Playing && currentState != GameState.Puzzle)
            {
                return;
            }

            stateBeforePopupPause = currentState;
            pausedByPopup = true;
            GameManager.Instance.Pause();
            return;
        }

        if (!pausedByPopup)
        {
            return;
        }

        pausedByPopup = false;
        GameManager.Instance.SetState(stateBeforePopupPause);
    }

    private void HandleInteractionBlocked(InteractionBlockedEvent blockedEvent)
    {
        ShowInteractionMessage(blockedEvent.Message);
    }

    private void HandleItemAcquired(ItemAcquiredEvent acquiredEvent)
    {
        if (acquiredEvent.Item == null)
        {
            return;
        }

        string message = acquiredEvent.Quantity > 1
            ? $"{acquiredEvent.Item.DisplayName} x{acquiredEvent.Quantity} 획득"
            : $"{acquiredEvent.Item.DisplayName} 획득";
        ShowInteractionMessage(message);
    }

    private void ShowInteractionMessage(string message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return;
        }

        EnsureInteractionMessageView();
        if (interactionMessageText == null || interactionMessageGroup == null)
        {
            return;
        }

        interactionMessageText.text = message;
        interactionMessageTimer = Mathf.Max(0.1f, interactionMessageDuration);
        interactionMessageGroup.alpha = 1f;
        interactionMessageGroup.blocksRaycasts = false;
        interactionMessageGroup.interactable = false;
        interactionMessageGroup.gameObject.SetActive(true);
        interactionMessageGroup.transform.SetAsLastSibling();
    }

    private void UpdateInteractionMessage()
    {
        if (interactionMessageGroup == null || interactionMessageTimer <= 0f)
        {
            return;
        }

        interactionMessageTimer -= Time.unscaledDeltaTime;
        if (interactionMessageTimer > 0f)
        {
            return;
        }

        interactionMessageGroup.alpha = 0f;
        interactionMessageGroup.gameObject.SetActive(false);
    }

    private void EnsureInteractionMessageView()
    {
        EnsureCanvas();
        if (interactionMessageGroup != null && interactionMessageText != null)
        {
            return;
        }

        GameObject root = new GameObject("InteractionMessage", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
        RectTransform rootRect = root.GetComponent<RectTransform>();
        rootRect.SetParent(overlayRoot, false);
        rootRect.anchorMin = new Vector2(0.5f, 0f);
        rootRect.anchorMax = new Vector2(0.5f, 0f);
        rootRect.pivot = new Vector2(0.5f, 0f);
        rootRect.anchoredPosition = new Vector2(0f, interactionMessageBottomOffset);
        rootRect.sizeDelta = new Vector2(680f, 72f);

        Image background = root.GetComponent<Image>();
        background.color = interactionMessageBackgroundColor;
        background.raycastTarget = false;

        interactionMessageGroup = root.GetComponent<CanvasGroup>();
        interactionMessageGroup.alpha = 0f;
        interactionMessageGroup.blocksRaycasts = false;
        interactionMessageGroup.interactable = false;

        GameObject textObject = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        RectTransform textRect = textObject.GetComponent<RectTransform>();
        textRect.SetParent(rootRect, false);
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = new Vector2(24f, 8f);
        textRect.offsetMax = new Vector2(-24f, -8f);

        interactionMessageText = textObject.GetComponent<TextMeshProUGUI>();
        interactionMessageText.alignment = TextAlignmentOptions.Center;
        interactionMessageText.color = interactionMessageTextColor;
        interactionMessageText.fontSize = 28f;
        interactionMessageText.textWrappingMode = TextWrappingModes.Normal;
        interactionMessageText.raycastTarget = false;
        root.SetActive(false);
    }
}
