using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Video;

[DisallowMultipleComponent]
public sealed class SceneFlowManager : MonoBehaviour
{
    [SerializeField] private SceneId titleScene = SceneId.Title;
    [SerializeField] private SceneId chapterSelectScene = SceneId.ChapterSelect;
    [SerializeField] private SceneId endingScene = SceneId.Ending;

    [Header("New Game")]
    [SerializeField] private VideoClip introVideoClip;
    [SerializeField] private ChapterId firstChapter = ChapterId.Attic;
    [SerializeField] private bool loadChapterSelectAfterIntro;

    private bool isStartingNewGame;

    public ChapterId CurrentChapterId { get; private set; }
    public bool IsLoading { get; private set; }

    public void LoadTitle()
    {
        CurrentChapterId = ChapterId.None;
        LoadScene(titleScene, GameState.Title);
    }

    public void LoadChapterSelect()
    {
        CurrentChapterId = ChapterId.None;
        LoadScene(chapterSelectScene, GameState.ChapterSelect);
    }

    public void StartNewGame()
    {
        if (IsLoading || isStartingNewGame)
        {
            return;
        }

        StartCoroutine(StartNewGameRoutine());
    }

    public void LoadChapter(ChapterId chapterId)
    {
        ChapterDefinition chapter = GameManager.Instance.Data.GetChapter(chapterId);
        if (chapter == null)
        {
            Debug.LogError($"Chapter not found: {chapterId}");
            return;
        }

        CurrentChapterId = chapter.ChapterId;
        string sceneName = GameManager.Instance.Data.GetSceneLoadName(chapter.SceneId);
        EventBus.Publish(new ChapterLoadRequestedEvent(chapter.ChapterId, chapter.SceneId, sceneName));
        LoadScene(chapter.SceneId, GameState.Playing);
    }

    public void LoadEnding(string endingId)
    {
        EventBus.Publish(new EndingRequestedEvent(endingId));
        LoadScene(endingScene, GameState.Ending);
    }

    public void ReloadActiveScene()
    {
        LoadScene(SceneManager.GetActiveScene().name, GameManager.Instance.CurrentState);
    }

    private void LoadScene(SceneId sceneId, GameState stateAfterLoad)
    {
        string sceneName = GameManager.Instance.Data.GetSceneLoadName(sceneId);
        if (string.IsNullOrWhiteSpace(sceneName))
        {
            Debug.LogError($"Scene definition not found or empty: {sceneId}");
            return;
        }

        LoadScene(sceneName, stateAfterLoad);
    }

    private void LoadScene(string sceneName, GameState stateAfterLoad)
    {
        if (string.IsNullOrWhiteSpace(sceneName))
        {
            Debug.LogError("Scene name is empty.");
            return;
        }

        if (IsLoading)
        {
            return;
        }

        StartCoroutine(LoadSceneRoutine(sceneName, stateAfterLoad));
    }

    private IEnumerator StartNewGameRoutine()
    {
        isStartingNewGame = true;
        UIManager uiManager = GameManager.Instance.UI;
        if (uiManager != null)
        {
            uiManager.CloseAllPopups();
            uiManager.ClearSceneUI();
        }

        GameManager.Instance.SetState(GameState.Cutscene);

        if (introVideoClip != null)
        {
            yield return PlayIntroVideoRoutine();
        }

        isStartingNewGame = false;

        if (loadChapterSelectAfterIntro)
        {
            LoadChapterSelect();
            yield break;
        }

        LoadChapter(firstChapter);
    }

    private IEnumerator PlayIntroVideoRoutine()
    {
        GameObject videoObject = new GameObject("IntroVideoPlayer");
        VideoPlayer videoPlayer = videoObject.AddComponent<VideoPlayer>();
        Camera targetCamera = Camera.main;
        GameObject temporaryCameraObject = null;

        if (targetCamera == null)
        {
            temporaryCameraObject = new GameObject("IntroVideoCamera", typeof(Camera));
            targetCamera = temporaryCameraObject.GetComponent<Camera>();
            targetCamera.clearFlags = CameraClearFlags.SolidColor;
            targetCamera.backgroundColor = Color.black;
        }

        videoPlayer.playOnAwake = false;
        videoPlayer.source = VideoSource.VideoClip;
        videoPlayer.clip = introVideoClip;
        videoPlayer.renderMode = VideoRenderMode.CameraNearPlane;
        videoPlayer.targetCamera = targetCamera;
        videoPlayer.aspectRatio = VideoAspectRatio.FitInside;
        videoPlayer.audioOutputMode = VideoAudioOutputMode.Direct;

        videoPlayer.Prepare();
        while (!videoPlayer.isPrepared)
        {
            yield return null;
        }

        videoPlayer.Play();
        while (videoPlayer.isPlaying)
        {
            yield return null;
        }

        Destroy(videoObject);

        if (temporaryCameraObject != null)
        {
            Destroy(temporaryCameraObject);
        }
    }

    private IEnumerator LoadSceneRoutine(string sceneName, GameState stateAfterLoad)
    {
        IsLoading = true;
        GameManager.Instance.SetState(GameState.Cutscene);

        AsyncOperation operation = SceneManager.LoadSceneAsync(sceneName);
        if (operation == null)
        {
            Debug.LogError($"Failed to load scene: {sceneName}");
            IsLoading = false;
            GameManager.Instance.SetState(GameState.Playing);
            yield break;
        }

        while (!operation.isDone)
        {
            yield return null;
        }

        IsLoading = false;
        GameManager.Instance.SetState(stateAfterLoad);
    }
}
