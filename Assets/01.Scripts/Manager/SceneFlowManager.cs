using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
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
    [SerializeField, Min(0.1f)] private float introVideoPrepareTimeout = 15f;
    [SerializeField] private ChapterId firstChapter = ChapterId.Attic;
    [SerializeField] private bool loadChapterSelectAfterIntro;

    [Header("Audio")]
    [SerializeField] private AudioMixerConfig mixerConfig;
    [SerializeField] private SoundId chapterBgmSoundId = SoundId.Chapter01Bgm;
    [SerializeField] private SoundId chapterAmbienceSoundId = SoundId.Chapter01Ambience;

    [Header("Scene Transition")]
    [SerializeField] private float fadeDuration = 0.35f;
    [SerializeField] private Color fadeColor = Color.black;
    [SerializeField, Min(0f)] private float minimumLoadingTime = 2f;

    private bool isStartingNewGame;
    private CanvasGroup fadeCanvasGroup;
    private Image fadeImage;
    private Tween fadeTween;
    private VideoPlayer introVideoPlayer;
    private GameObject introVideoCameraObject;
    private bool hasIntroVideoError;
    private bool hasIntroVideoEnded;
    private readonly HashSet<ChapterId> completedChapters = new HashSet<ChapterId>();

    public ChapterId CurrentChapterId { get; private set; }
    public bool IsLoading { get; private set; }

    private void OnDisable()
    {
        CleanupIntroVideo();
    }

    public void InitializeSceneAudio(SceneId sceneId)
    {
        ChapterDefinition chapter = GameServices.Data != null ? GameServices.Data.GetChapterByScene(sceneId) : null;
        if (chapter == null)
        {
            return;
        }

        CurrentChapterId = chapter.ChapterId;
        if (chapter.ChapterId == ChapterId.Attic)
        {
            ApplySceneAudio(GameState.Playing);
        }
    }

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
        ChapterDefinition chapter = GameServices.Data.GetChapter(chapterId);
        if (chapter == null)
        {
            Debug.LogError($"Chapter not found: {chapterId}");
            return;
        }

        CurrentChapterId = chapter.ChapterId;
        string sceneName = GameServices.Data.GetSceneLoadName(chapter.SceneId);
        EventBus.Publish(new ChapterLoadRequestedEvent(chapter.ChapterId, chapter.SceneId, sceneName));
        LoadScene(chapter.SceneId, GameState.Playing);
    }

    public void LoadEnding(string endingId)
    {
        EventBus.Publish(new EndingRequestedEvent(endingId));
        LoadScene(endingScene, GameState.Ending);
    }

    public bool IsChapterCompleted(ChapterId chapterId)
    {
        return completedChapters.Contains(chapterId);
    }

    public bool CompleteChapter(ChapterId chapterId)
    {
        if (chapterId == ChapterId.None)
        {
            return false;
        }

        if (completedChapters.Add(chapterId))
        {
            EventBus.Publish(new ChapterCompletedEvent(chapterId));
        }

        return true;
    }

    public void ReloadActiveScene()
    {
        GameManager gameManager = GameServices.Manager;
        LoadScene(SceneManager.GetActiveScene().name, gameManager != null ? gameManager.CurrentState : GameState.Playing);
    }

    public bool LoadScene(SceneId sceneId, GameState stateAfterLoad)
    {
        string sceneName = GameServices.Data.GetSceneLoadName(sceneId);
        if (string.IsNullOrWhiteSpace(sceneName))
        {
            Debug.LogError($"Scene definition not found or empty: {sceneId}");
            return false;
        }

        if (IsLoading)
        {
            return false;
        }

        LoadScene(sceneName, stateAfterLoad);
        return true;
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
        GameServices.PuzzleProgress?.ClearAll();
        GameServices.FlowProgress?.ClearAll();
        GameServices.Inventory?.Clear();
        GameServices.Album?.Clear();
        completedChapters.Clear();
        UIManager uiManager = GameServices.UI;
        GameServices.Manager.SetState(GameState.Cutscene);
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
        CleanupIntroVideo();
        hasIntroVideoError = false;
        hasIntroVideoEnded = false;
        GameObject videoObject = new GameObject("IntroVideoPlayer");
        videoObject.transform.SetParent(transform, false);
        VideoPlayer videoPlayer = videoObject.AddComponent<VideoPlayer>();
        introVideoPlayer = videoPlayer;
        videoPlayer.errorReceived += OnIntroVideoError;
        videoPlayer.loopPointReached += OnIntroVideoEnded;

        try
        {
            Camera targetCamera = Camera.main;
            if (targetCamera == null)
            {
                introVideoCameraObject = new GameObject("IntroVideoCamera", typeof(Camera));
                introVideoCameraObject.transform.SetParent(transform, false);
                targetCamera = introVideoCameraObject.GetComponent<Camera>();
                targetCamera.clearFlags = CameraClearFlags.SolidColor;
                targetCamera.backgroundColor = Color.black;
            }

            videoPlayer.playOnAwake = false;
            videoPlayer.source = VideoSource.VideoClip;
            videoPlayer.clip = introVideoClip;
            videoPlayer.renderMode = VideoRenderMode.CameraNearPlane;
            videoPlayer.targetCamera = targetCamera;
            videoPlayer.aspectRatio = VideoAspectRatio.FitInside;
            ConfigureIntroVideoAudio(videoPlayer);

            double prepareDeadline = Time.realtimeSinceStartupAsDouble + Mathf.Max(0.1f, introVideoPrepareTimeout);
            videoPlayer.Prepare();
            while (videoPlayer != null && !videoPlayer.isPrepared && !hasIntroVideoError)
            {
                if (Time.realtimeSinceStartupAsDouble >= prepareDeadline)
                {
                    GameDebugger.LogError("Intro video preparation timed out. Continuing without the intro video.", this);
                    yield break;
                }

                yield return null;
            }

            if (videoPlayer == null || hasIntroVideoError)
            {
                yield break;
            }

            videoPlayer.Play();
            double playbackDeadline = Time.realtimeSinceStartupAsDouble + Mathf.Max(0.1f, introVideoPrepareTimeout);
            while (videoPlayer != null && !videoPlayer.isPlaying && !hasIntroVideoError && !hasIntroVideoEnded)
            {
                if (Time.realtimeSinceStartupAsDouble >= playbackDeadline)
                {
                    GameDebugger.LogError("Intro video playback did not start in time. Continuing without the intro video.", this);
                    yield break;
                }

                yield return null;
            }

            if (videoPlayer == null || hasIntroVideoError)
            {
                yield break;
            }

            yield return FadeTo(0f);

            while (videoPlayer != null && (videoPlayer.isPlaying || videoPlayer.isPaused) && !hasIntroVideoError && !hasIntroVideoEnded)
            {
                yield return null;
            }

            if (videoPlayer != null)
            {
                yield return FadeTo(1f);
            }
        }
        finally
        {
            CleanupIntroVideo();
        }
    }

    private void ConfigureIntroVideoAudio(VideoPlayer videoPlayer)
    {
        if (mixerConfig == null)
        {
            mixerConfig = Resources.Load<AudioMixerConfig>(AudioMixerConfig.DefaultResourcePath);
        }

        if (mixerConfig == null || mixerConfig.Mixer == null || mixerConfig.CinematicGroup == null ||
            mixerConfig.CinematicGroup.audioMixer != mixerConfig.Mixer)
        {
            videoPlayer.audioOutputMode = VideoAudioOutputMode.None;
            GameDebugger.LogError("Intro video audio mixer config is missing or has an invalid Cinematic group. Video audio is muted.", this);
            return;
        }

        videoPlayer.audioOutputMode = VideoAudioOutputMode.AudioSource;
        ushort trackCount = (ushort)Mathf.Min(videoPlayer.clip.audioTrackCount, VideoPlayer.controlledAudioTrackMaxCount);
        videoPlayer.controlledAudioTrackCount = trackCount;
        for (ushort trackIndex = 0; trackIndex < trackCount; trackIndex++)
        {
            GameObject sourceObject = new GameObject($"Intro Audio Track {trackIndex}");
            sourceObject.transform.SetParent(videoPlayer.transform, false);
            AudioSource source = sourceObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = 0f;
            source.volume = 1f;
            source.outputAudioMixerGroup = mixerConfig.CinematicGroup;
            videoPlayer.EnableAudioTrack(trackIndex, true);
            videoPlayer.SetTargetAudioSource(trackIndex, source);
        }
    }

    private void OnIntroVideoError(VideoPlayer source, string message)
    {
        hasIntroVideoError = true;
        GameDebugger.LogError($"Intro video playback failed: {message}", this);
    }

    private void OnIntroVideoEnded(VideoPlayer source)
    {
        hasIntroVideoEnded = true;
    }

    private void CleanupIntroVideo()
    {
        hasIntroVideoError = true;
        if (introVideoPlayer != null)
        {
            introVideoPlayer.errorReceived -= OnIntroVideoError;
            introVideoPlayer.loopPointReached -= OnIntroVideoEnded;
            introVideoPlayer.Stop();
            Destroy(introVideoPlayer.gameObject);
            introVideoPlayer = null;
        }

        if (introVideoCameraObject != null)
        {
            Destroy(introVideoCameraObject);
            introVideoCameraObject = null;
        }
    }

    private IEnumerator LoadSceneRoutine(string sceneName, GameState stateAfterLoad)
    {
        IsLoading = true;
        GameServices.Manager.SetState(GameState.Cutscene);
        yield return FadeTo(1f);

        AsyncOperation operation = SceneManager.LoadSceneAsync(sceneName);
        if (operation == null)
        {
            Debug.LogError($"Failed to load scene: {sceneName}");
            IsLoading = false;
            GameServices.Manager.SetState(GameState.Playing);
            yield break;
        }

        operation.allowSceneActivation = false;

        UIManager uiManager = GameServices.UI;
        bool isShowingLoadingOverlay = uiManager != null && uiManager.ShowLoadingOverlay();

        double loadingDeadline = 0d;

        if (isShowingLoadingOverlay)
        {
            yield return FadeTo(0f);
            loadingDeadline = Time.realtimeSinceStartupAsDouble + minimumLoadingTime;
        }

        while (operation.progress < 0.9f ||
            (isShowingLoadingOverlay &&
                Time.realtimeSinceStartupAsDouble < loadingDeadline))
        {
            yield return null;
        }

        if (isShowingLoadingOverlay)
        {
            yield return FadeTo(1f);
        }

        operation.allowSceneActivation = true;
        while (!operation.isDone)
        {
            yield return null;
        }

        IsLoading = false;
        GameServices.Manager.SetState(stateAfterLoad);
        ApplySceneAudio(stateAfterLoad);

        if (isShowingLoadingOverlay)
        {
            uiManager.HideLoadingOverlay();
        }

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

        fadeCanvasGroup.gameObject.SetActive(true);
        fadeTween?.Kill();
        fadeTween = fadeCanvasGroup.DOFade(targetAlpha, fadeDuration)
            .SetEase(Ease.InOutQuad)
            .SetUpdate(true)
            .SetLink(fadeCanvasGroup.gameObject, LinkBehaviour.KillOnDestroy);
        yield return fadeTween.WaitForCompletion();

        fadeTween = null;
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
        AudioManager audioManager = GameServices.Audio;
        if (audioManager == null)
        {
            return;
        }

        audioManager.StopBgm();
        audioManager.StopAmbience();
    }

    private void ApplySceneAudio(GameState stateAfterLoad)
    {
        AudioManager audioManager = GameServices.Audio;
        if (audioManager == null)
        {
            return;
        }

        if (stateAfterLoad == GameState.Playing)
        {
            if (chapterBgmSoundId != SoundId.None)
            {
                audioManager.PlayBgm(chapterBgmSoundId);
            }

            if (chapterAmbienceSoundId != SoundId.None)
            {
                audioManager.PlayAmbience(chapterAmbienceSoundId);
            }
        }
        else if (stateAfterLoad == GameState.Title)
        {
            audioManager.StopAmbience();
        }
    }
}
