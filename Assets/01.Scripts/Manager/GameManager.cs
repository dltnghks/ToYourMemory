using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

[DisallowMultipleComponent]
public sealed class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    [Header("Core")]
    [SerializeField] private GameState initialState = GameState.Boot;
    [SerializeField] private SceneFlowManager sceneFlowManager;
    [SerializeField] private DataRegistry dataRegistry;
    [SerializeField] private ResourceManager resourceManager;
    [SerializeField] private LocalizationManager localizationManager;
    [SerializeField] private UIManager uiManager;
    [SerializeField] private CursorManager cursorManager;
    [SerializeField] private AudioManager audioManager;
    [SerializeField] private InventoryManager inventoryManager;

    [Header("Boot Flow")]
    [SerializeField] private bool loadTitleOnStart = true;

    public GameState CurrentState { get; private set; }
    public SceneFlowManager SceneFlow => sceneFlowManager;
    public DataRegistry Data => dataRegistry;
    public LocalizationManager Localization => localizationManager;
    public UIManager UI => uiManager;
    public CursorManager Cursor => cursorManager;
    public AudioManager Audio => audioManager;
    public InventoryManager Inventory => inventoryManager;
    public ResourceManager Resources => resourceManager;

    public bool IsPaused => CurrentState == GameState.Paused;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
        BindServices();
        SetState(initialState);
    }

    private IEnumerator Start()
    {
        yield return null;

        if (CurrentState != GameState.Boot)
        {
            yield break;
        }

        Scene activeScene = SceneManager.GetActiveScene();
        SceneId activeSceneId = dataRegistry.GetSceneIdByPath(activeScene.path);

        if (activeSceneId == SceneId.DevelopBoot)
        {
            yield break;
        }

        if (activeSceneId == SceneId.Boot)
        {
            if (loadTitleOnStart)
            {
                sceneFlowManager.LoadTitle();
            }

            yield break;
        }

        if (activeSceneId != SceneId.None)
        {
            SetState(GetStateForScene(activeSceneId));
            yield break;
        }

        if (loadTitleOnStart)
        {
            sceneFlowManager.LoadTitle();
        }
    }

    public void SetState(GameState nextState)
    {
        if (CurrentState == nextState)
        {
            return;
        }

        GameState previousState = CurrentState;
        CurrentState = nextState;
        Time.timeScale = nextState == GameState.Paused ? 0f : 1f;
        EventBus.Publish(new GameStateChangedEvent(previousState, nextState));
    }

    public void Pause()
    {
        if (CurrentState == GameState.Playing || CurrentState == GameState.Puzzle)
        {
            SetState(GameState.Paused);
        }
    }

    public void Resume()
    {
        if (CurrentState == GameState.Paused)
        {
            SetState(GameState.Playing);
        }
    }

    private void BindServices()
    {
        sceneFlowManager = ResolveService(sceneFlowManager);
        dataRegistry = ResolveService(dataRegistry);
        resourceManager = ResolveService(resourceManager);
        localizationManager = ResolveService(localizationManager);
        uiManager = ResolveService(uiManager);
        cursorManager = ResolveService(cursorManager);
        audioManager = ResolveService(audioManager);
        inventoryManager = ResolveService(inventoryManager);
        dataRegistry.Initialize();
    }

    private T ResolveService<T>(T service) where T : Component
    {
        if (service != null)
        {
            return service;
        }

        if (TryGetComponent(out T localService))
        {
            return localService;
        }

        T sceneService = FindAnyObjectByType<T>();
        if (sceneService != null)
        {
            return sceneService;
        }

        return gameObject.AddComponent<T>();
    }

    private GameState GetStateForScene(SceneId sceneId)
    {
        switch (sceneId)
        {
            case SceneId.Title:
                return GameState.Title;
            case SceneId.ChapterSelect:
                return GameState.ChapterSelect;
            case SceneId.Ending:
                return GameState.Ending;
            case SceneId.TestScene:
                return GameState.Playing;
            default:
                return dataRegistry.GetChapterByScene(sceneId) != null ? GameState.Playing : GameState.Boot;
        }
    }
}
