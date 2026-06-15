using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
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

    [Header("Audio")]
    [SerializeField] private SoundId chapterBgmSoundId = SoundId.Chapter01Bgm;
    [SerializeField] private SoundId chapterAmbienceSoundId = SoundId.Chapter01Ambience;

    [Header("Scene Transition")]
    [SerializeField] private float fadeDuration = 0.35f;
    [SerializeField] private Color fadeColor = Color.black;

    private bool isStartingNewGame;
    private CanvasGroup fadeCanvasGroup;
    private Image fadeImage;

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
        GameManager.Instance.SetState(GameState.Cutscene);
        StopTitleAudio();
        yield return FadeTo(1f);

        if (uiManager != null)
        {
            uiManager.CloseAllPopups();
            uiManager.ClearSceneUI();
        }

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
        yield return FadeTo(0f);

        while (videoPlayer.isPlaying)
        {
            yield return null;
        }

        yield return FadeTo(1f);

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
        yield return FadeTo(1f);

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
        ApplySceneAudio(stateAfterLoad);
        yield return FadeTo(0f);
    }

    private IEnumerator FadeTo(float targetAlpha)
    {
        EnsureFadeOverlay();

        float startAlpha = fadeCanvasGroup.alpha;
        if (Mathf.Approximately(startAlpha, targetAlpha) || fadeDuration <= 0f)
        {
            SetFadeAlpha(targetAlpha);
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < fadeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / fadeDuration);
            SetFadeAlpha(Mathf.Lerp(startAlpha, targetAlpha, t));
            yield return null;
        }

        SetFadeAlpha(targetAlpha);
    }

    private void EnsureFadeOverlay()
    {
        if (fadeCanvasGroup != null)
        {
            fadeImage.color = fadeColor;
            return;
        }

        GameObject fadeCanvasObject = new GameObject("SceneFadeCanvas");
        fadeCanvasObject.transform.SetParent(transform, false);

        Canvas canvas = fadeCanvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = short.MaxValue;

        fadeCanvasObject.AddComponent<CanvasScaler>();
        fadeCanvasObject.AddComponent<GraphicRaycaster>();
        fadeCanvasGroup = fadeCanvasObject.AddComponent<CanvasGroup>();
        fadeCanvasGroup.blocksRaycasts = false;
        fadeCanvasGroup.interactable = false;

        GameObject fadeImageObject = new GameObject("FadeImage");
        fadeImageObject.transform.SetParent(fadeCanvasObject.transform, false);
        fadeImage = fadeImageObject.AddComponent<Image>();
        fadeImage.color = fadeColor;
        fadeImage.raycastTarget = false;

        RectTransform rectTransform = fadeImage.rectTransform;
        rectTransform.anchorMin = Vector2.zero;
        rectTransform.anchorMax = Vector2.one;
        rectTransform.offsetMin = Vector2.zero;
        rectTransform.offsetMax = Vector2.zero;

        SetFadeAlpha(0f);
    }

    private void SetFadeAlpha(float alpha)
    {
        fadeCanvasGroup.alpha = alpha;
        fadeCanvasGroup.gameObject.SetActive(alpha > 0f);
    }

    private void StopTitleAudio()
    {
        if (GameManager.Instance == null || GameManager.Instance.Audio == null)
        {
            return;
        }

        GameManager.Instance.Audio.StopBgm();
        GameManager.Instance.Audio.StopAmbience();
    }

    private void ApplySceneAudio(GameState stateAfterLoad)
    {
        if (GameManager.Instance == null || GameManager.Instance.Audio == null)
        {
            return;
        }

        if (stateAfterLoad == GameState.Playing)
        {
            if (chapterBgmSoundId != SoundId.None)
            {
                GameManager.Instance.Audio.PlayBgm(chapterBgmSoundId);
            }

            if (chapterAmbienceSoundId != SoundId.None)
            {
                GameManager.Instance.Audio.PlayAmbience(chapterAmbienceSoundId);
            }
        }
        else if (stateAfterLoad == GameState.Title)
        {
            GameManager.Instance.Audio.StopAmbience();
        }
    }
}
