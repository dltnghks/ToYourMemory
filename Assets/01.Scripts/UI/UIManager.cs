using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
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

    [Header("Prefabs")]
    [SerializeField] private UIPrefabCatalog prefabCatalog;

    [Header("Loading Overlay")]
    [SerializeField] private UILoadingOverlay loadingOverlay;

    [Header("Presenters")]
    [SerializeField] private UIPresenterHost presenterHost;

    private readonly List<UIPopupBase> cachedPopups = new List<UIPopupBase>();
    private readonly Dictionary<UIPopupBase, UIPopupBase> popupInstancesByPrefab = new Dictionary<UIPopupBase, UIPopupBase>();
    private readonly List<UIPopupBase> popupStack = new List<UIPopupBase>();
    private readonly Dictionary<PopupBackdrop, PopupBackdrop> popupBackdropInstances = new Dictionary<PopupBackdrop, PopupBackdrop>();

    private PopupBackdrop activePopupBackdrop;
    private GameState stateBeforePopupPause;
    private bool pausedByPopup;

    public UIPrefabCatalog PrefabCatalog => prefabCatalog;
    public Canvas RootCanvas => rootCanvas;
    public RectTransform SceneRoot => sceneRoot;
    public RectTransform PopupRoot => popupRoot;
    public RectTransform OverlayRoot => overlayRoot;
    public bool HasOpenPopup => popupStack.Count > 0;
    public UIPopupBase TopPopup => popupStack.Count > 0 ? popupStack[popupStack.Count - 1] : null;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        ResolvePrefabCatalog();

        if (dontDestroyOnLoad)
        {
            DontDestroyOnLoad(transform.root.gameObject);
        }

        EnsureCanvas();
        EnsureEventSystem();
    }

    private void Start()
    {
        EnsurePresenterHost();
    }

    private void OnEnable()
    {
        SceneManager.sceneUnloaded += HandleSceneUnloaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneUnloaded -= HandleSceneUnloaded;
        ReleaseItemAcquiredEffects();
    }

    private void HandleSceneUnloaded(Scene scene)
    {
        ReleaseItemAcquiredEffects();
    }

    private void ReleaseItemAcquiredEffects()
    {
        if (TryGetPopup(out ItemAcquiredPopup popup))
        {
            popup.GetComponent<ItemAcquiredPopupVfx>()?.ReleaseResources();
        }
    }

    public IEnumerator WarmUpItemAcquiredPopup()
    {
        ItemAcquiredPopup popup = GetPopup<ItemAcquiredPopup>();
        ItemAcquiredPopupVfx effects = popup != null ? popup.GetComponent<ItemAcquiredPopupVfx>() : null;
        if (effects == null || popup.PresentationState != UIPresentationState.Hidden)
        {
            yield break;
        }

        CanvasGroup group = popup.GetComponent<CanvasGroup>();
        try
        {
            // Called only while SceneFlow's opaque fade covers the loading scene.
            popup.gameObject.SetActive(true);
            group.alpha = 1f;
            group.interactable = false;
            group.blocksRaycasts = false;
            Canvas.ForceUpdateCanvases();
            effects.Prepare();
            yield return effects.WarmUp();
        }
        finally
        {
            effects.Stop();
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;
            popup.gameObject.SetActive(false);
        }
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    public T OpenPopup<T>(T prefab) where T : UIPopupBase
    {
        if (prefab != null && prefab.Manager == this)
        {
            OpenPopup((UIPopupBase)prefab);
            return prefab;
        }

        T popup = GetPopup(prefab);
        if (popup == null)
        {
            return null;
        }

        OpenPopup((UIPopupBase)popup);
        return popup;
    }

    public T GetPopup<T>(T prefab) where T : UIPopupBase
    {
        if (prefab == null)
        {
            Debug.LogError("Popup prefab is null.");
            return null;
        }

        return GetOrCreate(prefab, popupRoot);
    }

    public T OpenPopup<T>() where T : UIPopupBase
    {
        return OpenPopup(GetPrefab<T>());
    }

    public T GetPopup<T>() where T : UIPopupBase
    {
        return GetPopup(GetPrefab<T>());
    }

    public T GetPrefab<T>() where T : Component
    {
        ResolvePrefabCatalog();
        return prefabCatalog != null ? prefabCatalog.GetPrefab<T>() : null;
    }

    public T CreateOverlay<T>() where T : Component
    {
        EnsureCanvas();
        T prefab = GetPrefab<T>();
        if (prefab == null)
        {
            return null;
        }

        ResourceManager resourceManager = GameServices.Resources;
        if (resourceManager == null)
        {
            Debug.LogError("ResourceManager is missing.", this);
            return null;
        }

        return resourceManager.InstantiatePrefab(prefab, overlayRoot);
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

    public bool ShowLoadingOverlay()
    {
        UILoadingOverlay overlay = GetOrCreateLoadingOverlay();
        if (overlay == null)
        {
            return false;
        }

        overlay.Show();
        return true;
    }

    public void HideLoadingOverlay()
    {
        if (loadingOverlay != null)
        {
            loadingOverlay.Hide();
        }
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

            ResourceManager resourceManager = GameServices.Resources;
            if (resourceManager != null)
            {
                resourceManager.Release(child);
            }
            else
            {
                Destroy(child.gameObject);
            }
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

        popupStack.Remove(popup);
        popupStack.Add(popup);
        popup.Show();
        PlaytestLog.Record(PlaytestEventNames.PopupOpened, popup, value: popup.GetType().Name, quantity: popupStack.Count);
        RefreshPopupBackdrop();
        ApplyPauseState();
        EventBus.Publish(new PopupStackChangedEvent(this));
    }

    public void ClosePopup(UIPopupBase popup)
    {
        if (popup == null)
        {
            return;
        }

        if (!popupStack.Contains(popup))
        {
            popup.Hide();
            return;
        }

        if (popup.PresentationState == UIPresentationState.Exiting)
        {
            return;
        }

        popup.VisibilityChanged -= HandlePopupVisibilityChanged;
        popup.VisibilityChanged += HandlePopupVisibilityChanged;
        popup.Hide();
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
        List<UIPopupBase> popupsToClose = new List<UIPopupBase>(popupStack);
        for (int i = popupsToClose.Count - 1; i >= 0; i--)
        {
            ClosePopup(popupsToClose[i]);
        }
    }

    private void HandlePopupVisibilityChanged(UIBase ui, bool isVisible)
    {
        if (isVisible || !(ui is UIPopupBase popup))
        {
            return;
        }

        popup.VisibilityChanged -= HandlePopupVisibilityChanged;
        if (!popupStack.Remove(popup))
        {
            return;
        }

        PlaytestLog.Record(PlaytestEventNames.PopupClosed, popup, value: popup.GetType().Name, quantity: popupStack.Count);
        RefreshPopupBackdrop();
        ApplyPauseState();
        EventBus.Publish(new PopupStackChangedEvent(this));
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

        if (popupInstancesByPrefab.TryGetValue(prefab, out UIPopupBase cachedPopup))
        {
            if (cachedPopup != null)
            {
                return (T)cachedPopup;
            }

            popupInstancesByPrefab.Remove(prefab);
        }

        ResourceManager resourceManager = GameServices.Resources;
        if (resourceManager == null)
        {
            Debug.LogError("ResourceManager is missing.", this);
            return null;
        }

        T instance = resourceManager.InstantiatePrefab(prefab, parent);
        if (instance == null)
        {
            return null;
        }

        instance.transform.SetParent(parent, false);
        RegisterPopup(instance);
        popupInstancesByPrefab[prefab] = instance;
        return instance;
    }

    private void ResolvePrefabCatalog()
    {
        if (prefabCatalog == null)
        {
            prefabCatalog = UIPrefabCatalog.GetDefault();
        }
    }

    private UILoadingOverlay GetOrCreateLoadingOverlay()
    {
        if (loadingOverlay == null)
        {
            loadingOverlay = CreateOverlay<UILoadingOverlay>();
            if (loadingOverlay != null)
            {
                loadingOverlay.transform.SetAsLastSibling();
            }
        }

        return loadingOverlay;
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

    private PopupBackdrop GetOrCreatePopupBackdrop(PopupBackdrop prefab)
    {
        if (prefab == null || popupRoot == null)
        {
            return null;
        }

        if (popupBackdropInstances.TryGetValue(prefab, out PopupBackdrop cachedBackdrop) && cachedBackdrop != null)
        {
            return cachedBackdrop;
        }

        PopupBackdrop instance = Instantiate(prefab, popupRoot);
        instance.name = prefab.name;
        instance.SetVisible(false);
        popupBackdropInstances[prefab] = instance;
        return instance;
    }

    private void RefreshPopupBackdrop()
    {
        if (popupStack.Count == 0)
        {
            HideActivePopupBackdrop();
            return;
        }

        UIPopupBase topPopup = popupStack[popupStack.Count - 1];
        if (topPopup == null || !topPopup.IsOpen || topPopup.BackdropPrefab == null)
        {
            HideActivePopupBackdrop();
            return;
        }

        PopupBackdrop targetBackdrop = GetOrCreatePopupBackdrop(topPopup.BackdropPrefab);
        if (targetBackdrop == null)
        {
            HideActivePopupBackdrop();
            return;
        }

        if (activePopupBackdrop != targetBackdrop)
        {
            HideActivePopupBackdrop();
            activePopupBackdrop = targetBackdrop;
        }

        int backdropIndex = Mathf.Max(0, topPopup.transform.GetSiblingIndex() - 1);
        activePopupBackdrop.transform.SetSiblingIndex(backdropIndex);
        activePopupBackdrop.SetVisible(true);
    }

    private void HideActivePopupBackdrop()
    {
        if (activePopupBackdrop == null)
        {
            return;
        }

        activePopupBackdrop.SetVisible(false);
        activePopupBackdrop = null;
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
        if (FindAnyObjectByType<EventSystem>() != null)
        {
            return;
        }

        GameObject eventSystemObject = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        eventSystemObject.transform.SetParent(transform, false);
    }

    private void EnsurePresenterHost()
    {
        if (presenterHost != null)
        {
            return;
        }

        UIPresenterHost presenterHostPrefab = GetPrefab<UIPresenterHost>();

        if (presenterHostPrefab == null)
        {
            return;
        }

        ResourceManager resourceManager = GameServices.Resources;
        if (resourceManager == null)
        {
            Debug.LogError("ResourceManager is missing.", this);
            return;
        }

        presenterHost = resourceManager.InstantiatePrefab(presenterHostPrefab, transform);
        if (presenterHost == null)
        {
            return;
        }

        presenterHost.Initialize(this);
    }

    private void ApplyPauseState()
    {
        GameManager gameManager = GameServices.Manager;
        if (gameManager == null)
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

            GameState currentState = gameManager.CurrentState;
            if (currentState != GameState.Playing && currentState != GameState.Puzzle)
            {
                return;
            }

            stateBeforePopupPause = currentState;
            pausedByPopup = true;
            gameManager.Pause();
            return;
        }

        if (!pausedByPopup)
        {
            return;
        }

        pausedByPopup = false;
        if (gameManager.CurrentState == GameState.Paused)
        {
            gameManager.SetState(stateBeforePopupPause);
        }
    }

}
