using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class UIManager : MonoBehaviour
{
    private const string DefaultInteractionMessagePresenterResourcePath = "UI/System/InteractionMessagePresenter";

    public static UIManager Instance { get; private set; }

    [Header("Root")]
    [SerializeField] private Canvas rootCanvas;
    [SerializeField] private RectTransform sceneRoot;
    [SerializeField] private RectTransform popupRoot;
    [SerializeField] private RectTransform overlayRoot;
    [SerializeField] private bool dontDestroyOnLoad = true;

    [Header("Loading")]
    [SerializeField] private string popupResourcesRootPath = "UI/Popup";
    [Header("Feedback")]
    [SerializeField] private InteractionMessagePresenter interactionMessagePresenter;
    [SerializeField] private InteractionMessagePresenter interactionMessagePresenterPrefab;
    [SerializeField] private string interactionMessagePresenterResourcePath = DefaultInteractionMessagePresenterResourcePath;

    private readonly List<UIPopupBase> cachedPopups = new List<UIPopupBase>();
    private readonly Dictionary<UIPopupBase, UIPopupBase> popupInstancesByPrefab = new Dictionary<UIPopupBase, UIPopupBase>();
    private readonly List<UIPopupBase> popupStack = new List<UIPopupBase>();

    private GameState stateBeforePopupPause;
    private bool pausedByPopup;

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
            DontDestroyOnLoad(transform.root.gameObject);
        }

        EnsureCanvas();
        EnsureEventSystem();
    }

    private void Start()
    {
        EnsureInteractionMessagePresenter();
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

    private T LoadPopupPrefab<T>(string resourcesPath) where T : UIPopupBase
    {
        string path = string.IsNullOrWhiteSpace(resourcesPath)
            ? typeof(T).Name
            : resourcesPath;

        if (!path.StartsWith(popupResourcesRootPath, StringComparison.Ordinal) && !path.Contains("/"))
        {
            path = $"{popupResourcesRootPath}/{path}";
        }

        ResourceManager resourceManager = GameServices.Resources;
        if (resourceManager == null)
        {
            Debug.LogError("ResourceManager is missing.", this);
            return null;
        }

        T prefab = resourceManager.LoadPrefab<T>(path);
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
        if (FindAnyObjectByType<EventSystem>() != null)
        {
            return;
        }

        GameObject eventSystemObject = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        eventSystemObject.transform.SetParent(transform, false);
    }

    private void EnsureInteractionMessagePresenter()
    {
        if (interactionMessagePresenter == null)
        {
            interactionMessagePresenter = GetComponent<InteractionMessagePresenter>();
        }

        if (interactionMessagePresenter == null)
        {
            InteractionMessagePresenter prefab = ResolveInteractionMessagePresenterPrefab();
            if (prefab == null)
            {
                Debug.LogError($"Interaction message presenter prefab not found in Resources: {interactionMessagePresenterResourcePath}", this);
                return;
            }

            ResourceManager resourceManager = GameServices.Resources;
            if (resourceManager == null)
            {
                Debug.LogError("ResourceManager is missing.", this);
                return;
            }

            interactionMessagePresenter = resourceManager.InstantiatePrefab(prefab, transform);
            if (interactionMessagePresenter == null)
            {
                return;
            }
        }

        interactionMessagePresenter.Initialize(overlayRoot);
    }

    private InteractionMessagePresenter ResolveInteractionMessagePresenterPrefab()
    {
        if (interactionMessagePresenterPrefab != null)
        {
            return interactionMessagePresenterPrefab;
        }

        string path = string.IsNullOrWhiteSpace(interactionMessagePresenterResourcePath)
            ? DefaultInteractionMessagePresenterResourcePath
            : interactionMessagePresenterResourcePath;

        ResourceManager resourceManager = GameServices.Resources;
        if (resourceManager == null)
        {
            Debug.LogError("ResourceManager is missing.", this);
            return null;
        }

        interactionMessagePresenterPrefab = resourceManager.LoadPrefab<InteractionMessagePresenter>(path);
        return interactionMessagePresenterPrefab;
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
        gameManager.SetState(stateBeforePopupPause);
    }

}
