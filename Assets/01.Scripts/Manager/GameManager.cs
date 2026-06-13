using UnityEngine;

[DisallowMultipleComponent]
public sealed class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    [Header("Core")]
    [SerializeField] private GameState initialState = GameState.Boot;
    [SerializeField] private SceneFlowManager sceneFlowManager;
    [SerializeField] private DataRegistry dataRegistry;
    [SerializeField] private UIManager uiManager;

    [Header("Boot Flow")]
    [SerializeField] private bool loadTitleOnStart = true;

    public GameState CurrentState { get; private set; }
    public SceneFlowManager SceneFlow => sceneFlowManager;
    public DataRegistry Data => dataRegistry;
    public UIManager UI => uiManager;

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

    private void Start()
    {
        if (CurrentState == GameState.Boot && loadTitleOnStart)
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
        uiManager = ResolveService(uiManager);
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

        T sceneService = FindFirstObjectByType<T>();
        if (sceneService != null)
        {
            return sceneService;
        }

        return gameObject.AddComponent<T>();
    }
}
