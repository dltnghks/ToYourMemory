using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

[DisallowMultipleComponent]
public sealed class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    [Header("Core")]
    [SerializeField] private GameState initialState = GameState.Boot;

    [Header("Boot Flow")]
    [SerializeField] private bool loadTitleOnStart = true;

    public GameState CurrentState { get; private set; }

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
        CoreBootstrapper.EnsureServices(gameObject);
        GameServices.ValidateCoreServices();
        GameServices.Data.Initialize();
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
        DataRegistry data = GameServices.Data;
        SceneFlowManager sceneFlow = GameServices.SceneFlow;
        SceneId activeSceneId = data.GetSceneIdByPath(activeScene.path);

        if (activeSceneId == SceneId.DevelopBoot)
        {
            yield break;
        }

        if (activeSceneId == SceneId.Boot)
        {
            if (loadTitleOnStart)
            {
                sceneFlow.LoadTitle();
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
            sceneFlow.LoadTitle();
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
            case SceneId.FeatureTestHub:
                return GameState.Playing;
            default:
                return GameServices.Data.GetChapterByScene(sceneId) != null ? GameState.Playing : GameState.Boot;
        }
    }
}
