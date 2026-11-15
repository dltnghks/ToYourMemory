using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Serialization;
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

    [Header("Video Playback")]
    [FormerlySerializedAs("introVideoPrepareTimeout")]
    [SerializeField, Min(0.1f)] private float videoPrepareTimeout = 15f;

    [Header("Audio")]
    [SerializeField] private AudioMixerConfig mixerConfig;

    [Header("Scene Transition")]
    [SerializeField] private float fadeDuration = 0.35f;
    [SerializeField] private Color fadeColor = Color.black;
    [SerializeField, Min(0f)] private float minimumLoadingTime = 2f;

    private bool isStartingNewGame;
    private bool isAdvancingChapter;
    private bool isTravelling;
    private ChapterOpeningPresentation activeOpeningPresentation;
    private ChapterId advancingChapterId;
    private CanvasGroup fadeCanvasGroup;
    private Image fadeImage;
    private Tween fadeTween;
    private VideoPlayer cutsceneVideoPlayer;
    private UICutsceneVideo cutsceneVideoUI;
    private RenderTexture cutsceneVideoTexture;
    private bool hasVideoError;
    private bool hasVideoEnded;
    private bool hasVideoFrame;
    private readonly HashSet<ChapterId> completedChapters = new HashSet<ChapterId>();
    private readonly HashSet<ChapterId> advancedChapters = new HashSet<ChapterId>();
    private readonly HashSet<ChapterId> visitedChapters = new HashSet<ChapterId>();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    private ChapterId developmentChapterLimit;
#endif

    public ChapterId CurrentChapterId { get; private set; }
    public ChapterEntryMode EntryMode { get; private set; }
    public bool IsLoading { get; private set; }
    public bool IsTransitioning => IsLoading || isStartingNewGame || isAdvancingChapter || isTravelling;

    private void OnDisable()
    {
        activeOpeningPresentation?.Cancel();
        activeOpeningPresentation = null;
        StopAllCoroutines();
        fadeTween?.Kill();
        fadeTween = null;
        CleanupVideo();
        GameServices.UI?.HideLoadingOverlay();
        if (fadeCanvasGroup != null)
        {
            SetFadeAlpha(0f);
        }

        IsLoading = false;
        isStartingNewGame = false;
        isAdvancingChapter = false;
        isTravelling = false;
        advancingChapterId = ChapterId.None;
    }

    public void InitializeSceneAudio(SceneId sceneId)
    {
        ChapterDefinition chapter = GameServices.Data != null ? GameServices.Data.GetChapterByScene(sceneId) : null;
        if (chapter == null)
        {
            return;
        }

        CurrentChapterId = chapter.ChapterId;
        visitedChapters.Add(chapter.ChapterId);
        ApplySceneAudio(GameState.Playing);
    }

    public void LoadTitle()
    {
        if (IsTransitioning)
        {
            return;
        }

        CurrentChapterId = ChapterId.None;
        LoadScene(titleScene, GameState.Title);
    }

    public void LoadChapterSelect()
    {
        if (IsTransitioning)
        {
            return;
        }

        CurrentChapterId = ChapterId.None;
        LoadScene(chapterSelectScene, GameState.ChapterSelect);
    }

    public void StartNewGame()
    {
        if (IsTransitioning)
        {
            return;
        }

        StartCoroutine(StartNewGameRoutine());
    }

    public void LoadChapter(ChapterId chapterId, ChapterEntryMode entryMode = ChapterEntryMode.Travel)
    {
        if (IsTransitioning)
        {
            return;
        }

        ChapterDefinition chapter = GameServices.Data.GetChapter(chapterId);
        if (chapter == null)
        {
            Debug.LogError($"Chapter not found: {chapterId}");
            return;
        }

        CurrentChapterId = chapter.ChapterId;
        string sceneName = GameServices.Data.GetSceneLoadName(chapter.SceneId);
        EventBus.Publish(new ChapterLoadRequestedEvent(chapter.ChapterId, chapter.SceneId, sceneName, entryMode));
        LoadScene(sceneName, GameState.Playing, entryMode);
    }

    public void LoadEnding(string endingId)
    {
        if (IsTransitioning)
        {
            return;
        }

        EventBus.Publish(new EndingRequestedEvent(endingId));
        LoadScene(endingScene, GameState.Ending);
    }

    public bool IsChapterCompleted(ChapterId chapterId)
    {
        return completedChapters.Contains(chapterId);
    }

    public bool IsChapterUnlocked(ChapterId chapterId)
    {
        if (chapterId == ChapterId.None)
        {
            return false;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (developmentChapterLimit != ChapterId.None && chapterId > developmentChapterLimit)
        {
            return false;
        }
#endif

        if (chapterId == firstChapter || visitedChapters.Contains(chapterId) || completedChapters.Contains(chapterId))
        {
            return true;
        }

        DataRegistry data = GameServices.Data;
        if (data != null)
        {
            foreach (ChapterDefinition chapter in data.Chapters)
            {
                if (chapter != null && chapter.NextChapterId == chapterId && IsChapterCompleted(chapter.ChapterId))
                {
                    return true;
                }
            }
        }

        return false;
    }

    public bool CanTravelToChapter(ChapterId chapterId)
    {
        if (IsTransitioning || chapterId == CurrentChapterId || !IsChapterUnlocked(chapterId))
        {
            return false;
        }

        DataRegistry data = GameServices.Data;
        ChapterDefinition chapter = data != null ? data.GetChapter(chapterId) : null;
        string sceneName = chapter != null ? data.GetSceneLoadName(chapter.SceneId) : null;
        if (string.IsNullOrWhiteSpace(sceneName))
        {
            return false;
        }

        int sceneIndex = SceneUtility.GetBuildIndexByScenePath(sceneName);
        return sceneIndex >= 0
            ? Application.CanStreamedLevelBeLoaded(sceneIndex)
            : Application.CanStreamedLevelBeLoaded(sceneName);
    }

    public bool TryTravelToChapter(ChapterId chapterId)
    {
        if (!Application.isPlaying || !isActiveAndEnabled || GameServices.Manager == null || !CanTravelToChapter(chapterId))
        {
            return false;
        }

        ChapterDefinition chapter = GameServices.Data.GetChapter(chapterId);
        string sceneName = GameServices.Data.GetSceneLoadName(chapter.SceneId);
        isTravelling = true;
        StartCoroutine(TravelToChapterRoutine(chapter, sceneName));
        return true;
    }

    private IEnumerator TravelToChapterRoutine(ChapterDefinition chapter, string sceneName)
    {
        try
        {
            GameServices.Manager.SetState(GameState.Cutscene);
            UIManager uiManager = GameServices.UI;
            uiManager?.CloseAllPopups();
            while (uiManager != null && uiManager.HasOpenPopup)
            {
                yield return null;
            }

            EventBus.Publish(new ChapterLoadRequestedEvent(chapter.ChapterId, chapter.SceneId, sceneName));
            yield return LoadSceneRoutine(sceneName, GameState.Playing);
        }
        finally
        {
            isTravelling = false;
        }
    }

    public void ResetChapterProgress()
    {
        completedChapters.Clear();
        advancedChapters.Clear();
        visitedChapters.Clear();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        developmentChapterLimit = ChapterId.None;
#endif
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    internal void ConfigureCompletedChaptersForDevelopment(ChapterId lastChapter)
    {
        ResetChapterProgress();
        developmentChapterLimit = lastChapter;
        foreach (ChapterId chapter in System.Enum.GetValues(typeof(ChapterId)))
        {
            if (chapter != ChapterId.None && chapter <= lastChapter)
            {
                completedChapters.Add(chapter);
                visitedChapters.Add(chapter);
            }
        }
    }
#endif

    public void CaptureChapterProgress(GameSaveData data)
    {
        data.visitedChapters = new List<ChapterId>(visitedChapters);
        data.completedChapters = new List<ChapterId>(completedChapters);
        data.advancedChapters = new List<ChapterId>(advancedChapters);
    }

    public void RestoreChapterProgress(GameSaveData data)
    {
        CurrentChapterId = data.currentChapterId;
        completedChapters.Clear();
        completedChapters.UnionWith(data.completedChapters);
        advancedChapters.Clear();
        advancedChapters.UnionWith(data.advancedChapters);
        visitedChapters.Clear();
        visitedChapters.UnionWith(data.visitedChapters);
    }

    public IEnumerator LoadSavedChapter(ChapterId chapterId, System.Action<bool> onLoaded)
    {
        ChapterDefinition chapter = GameServices.Data.GetChapter(chapterId);
        if (chapter == null || IsTransitioning) { onLoaded?.Invoke(false); yield break; }
        GameServices.UI.CloseAllPopups();
        while (GameServices.UI.HasOpenPopup) { yield return null; }
        yield return LoadSceneRoutine(GameServices.Data.GetSceneLoadName(chapter.SceneId), GameState.Playing, onLoaded, ChapterEntryMode.LoadGame);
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
            EventBus.Publish(new SessionProgressChangedEvent());
        }

        return true;
    }

    public bool AdvanceChapter(ChapterId chapterId)
    {
        if (!Application.isPlaying || !isActiveAndEnabled || !IsChapterCompleted(chapterId))
        {
            return false;
        }

        if (advancedChapters.Contains(chapterId) || (isAdvancingChapter && advancingChapterId == chapterId))
        {
            return true;
        }

        if (IsTransitioning)
        {
            return false;
        }

        DataRegistry data = GameServices.Data;
        ChapterDefinition chapter = data != null ? data.GetChapter(chapterId) : null;
        ChapterDefinition nextChapter = chapter != null ? data.GetChapter(chapter.NextChapterId) : null;
        string sceneName = nextChapter != null ? data.GetSceneLoadName(nextChapter.SceneId) : null;
        if (chapter == null || nextChapter == null || chapterId == nextChapter.ChapterId ||
            string.IsNullOrWhiteSpace(sceneName) || !Application.CanStreamedLevelBeLoaded(sceneName))
        {
            GameDebugger.LogError($"Cannot advance chapter {chapterId}. Check its Next Chapter Id, Scene Definition, and Build Settings.", this);
            return false;
        }

        isAdvancingChapter = true;
        advancingChapterId = chapterId;
        StartCoroutine(AdvanceChapterRoutine(chapter, nextChapter, sceneName));
        return true;
    }

    private IEnumerator AdvanceChapterRoutine(ChapterDefinition chapter, ChapterDefinition nextChapter, string sceneName)
    {
        PuzzleController completedPuzzle = PuzzleController.ActivePuzzle;
        // Completion listeners run before automatic closure is scheduled.
        yield return null;

        try
        {
            while (completedPuzzle != null && completedPuzzle.IsPuzzleOpen)
            {
                yield return null;
            }

            GameServices.Manager.SetState(GameState.Cutscene);
            StopSceneAudio();
            UIManager uiManager = GameServices.UI;
            uiManager?.CloseAllPopups();
            yield return FadeTo(1f);
            while (uiManager != null && uiManager.HasOpenPopup)
            {
                yield return null;
            }

            uiManager?.ClearSceneUI();
            if (chapter.ClearVideoClip != null)
            {
                yield return PlayVideoRoutine(chapter.ClearVideoClip, true);
            }

            CurrentChapterId = nextChapter.ChapterId;
            EventBus.Publish(new ChapterLoadRequestedEvent(nextChapter.ChapterId, nextChapter.SceneId, sceneName));
            bool loaded = false;
            yield return LoadSceneRoutine(sceneName, GameState.Playing, succeeded => loaded = succeeded);
            if (loaded)
            {
                advancedChapters.Add(chapter.ChapterId);
            }
            else
            {
                CurrentChapterId = chapter.ChapterId;
                GameServices.Manager.SetState(GameState.Playing);
                ApplySceneAudio(GameState.Playing);
            }
        }
        finally
        {
            isAdvancingChapter = false;
            advancingChapterId = ChapterId.None;
        }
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

        if (IsTransitioning)
        {
            return false;
        }

        LoadScene(sceneName, stateAfterLoad);
        return true;
    }

    private void LoadScene(string sceneName, GameState stateAfterLoad, ChapterEntryMode entryMode = ChapterEntryMode.Travel)
    {
        if (string.IsNullOrWhiteSpace(sceneName))
        {
            Debug.LogError("Scene name is empty.");
            return;
        }

        if (IsTransitioning)
        {
            return;
        }

        StartCoroutine(LoadSceneRoutine(sceneName, stateAfterLoad, null, entryMode));
    }

    private IEnumerator StartNewGameRoutine()
    {
        isStartingNewGame = true;
        GameServices.Save?.ResetSession();
        GameServices.PuzzleProgress?.ClearAll();
        GameServices.FlowProgress?.ClearAll();
        GameServices.Inventory?.Clear();
        GameServices.Album?.Clear();
        ResetChapterProgress();
        UIManager uiManager = GameServices.UI;
        GameServices.Manager.SetState(GameState.Cutscene);
        StopSceneAudio();
        yield return FadeTo(1f);

        if (uiManager != null)
        {
            uiManager.CloseAllPopups();
            uiManager.ClearSceneUI();
        }

        if (introVideoClip != null)
        {
            yield return PlayVideoRoutine(introVideoClip);
        }

        isStartingNewGame = false;

        if (loadChapterSelectAfterIntro)
        {
            LoadChapterSelect();
            yield break;
        }

        LoadChapter(firstChapter, ChapterEntryMode.NewGame);
    }

    private IEnumerator PlayVideoRoutine(VideoClip clip, bool showPreparationLoading = false)
    {
        PlaytestLog.Record(PlaytestEventNames.VideoPrepare, clip);
        CleanupVideo();
        hasVideoError = false;
        hasVideoEnded = false;
        hasVideoFrame = false;
        UIManager uiManager = GameServices.UI;
        bool isShowingLoadingOverlay = false;
        GameObject videoObject = new GameObject("CutsceneVideoPlayer");
        videoObject.transform.SetParent(transform, false);
        VideoPlayer videoPlayer = videoObject.AddComponent<VideoPlayer>();
        cutsceneVideoPlayer = videoPlayer;
        videoPlayer.errorReceived += OnVideoError;
        videoPlayer.loopPointReached += OnVideoEnded;
        videoPlayer.frameReady += OnVideoFrameReady;

        try
        {
            UICutsceneVideo videoUI = CreateVideoOutput(clip);
            if (videoUI == null)
            {
                yield break;
            }

            videoPlayer.playOnAwake = false;
            videoPlayer.isLooping = false;
            videoPlayer.waitForFirstFrame = true;
            videoPlayer.sendFrameReadyEvents = true;
            videoPlayer.source = VideoSource.VideoClip;
            videoPlayer.clip = clip;
            videoPlayer.renderMode = VideoRenderMode.RenderTexture;
            videoPlayer.targetTexture = cutsceneVideoTexture;
            videoPlayer.aspectRatio = VideoAspectRatio.FitInside;
            ConfigureVideoAudio(videoPlayer);

            double loadingDeadline = 0d;
            if (showPreparationLoading && uiManager != null)
            {
                isShowingLoadingOverlay = uiManager.ShowLoadingOverlay();
                if (isShowingLoadingOverlay)
                {
                    yield return FadeTo(0f);
                    loadingDeadline = Time.realtimeSinceStartupAsDouble + minimumLoadingTime;
                }
            }

            double prepareDeadline = Time.realtimeSinceStartupAsDouble + Mathf.Max(0.1f, videoPrepareTimeout);
            videoPlayer.Prepare();
            while (videoPlayer != null && !hasVideoError &&
                (!videoPlayer.isPrepared || Time.realtimeSinceStartupAsDouble < loadingDeadline))
            {
                if (!videoPlayer.isPrepared && Time.realtimeSinceStartupAsDouble >= prepareDeadline)
                {
                    GameDebugger.LogError($"Video preparation timed out: {clip.name}. Continuing the scene flow.", this);
                    hasVideoError = true;
                    break;
                }

                yield return null;
            }

            if (isShowingLoadingOverlay)
            {
                yield return FadeTo(1f);
                uiManager.HideLoadingOverlay();
                isShowingLoadingOverlay = false;
            }

            if (videoPlayer == null || hasVideoError)
            {
                yield break;
            }

            hasVideoFrame = false;
            videoPlayer.Play();
            double playbackDeadline = Time.realtimeSinceStartupAsDouble + Mathf.Max(0.1f, videoPrepareTimeout);
            while (videoPlayer != null && !hasVideoFrame && !hasVideoError && !hasVideoEnded)
            {
                if (Time.realtimeSinceStartupAsDouble >= playbackDeadline)
                {
                    GameDebugger.LogError($"Video did not produce its first frame in time: {clip.name}. Continuing the scene flow.", this);
                    hasVideoError = true;
                    break;
                }

                yield return null;
            }

            if (videoPlayer == null || hasVideoError || hasVideoEnded)
            {
                yield break;
            }

            videoPlayer.sendFrameReadyEvents = false;
            videoUI.Show();
            PlaytestLog.Record(PlaytestEventNames.VideoStarted, clip);
            yield return FadeTo(0f);
            videoUI.SetSkipAvailable(!hasVideoError && !hasVideoEnded);

            long previousFrame = videoPlayer.frame;
            double previousVideoTime = videoPlayer.time;
            double lastProgressTime = Time.realtimeSinceStartupAsDouble;
            while (videoPlayer != null && !hasVideoError && !hasVideoEnded)
            {
                double now = Time.realtimeSinceStartupAsDouble;
                if (videoPlayer.isPaused || videoPlayer.frame != previousFrame ||
                    videoPlayer.time > previousVideoTime)
                {
                    previousFrame = videoPlayer.frame;
                    previousVideoTime = videoPlayer.time;
                    lastProgressTime = now;
                }
                else if (now - lastProgressTime >= Mathf.Max(0.1f, videoPrepareTimeout))
                {
                    GameDebugger.LogError($"Video playback stalled: {clip.name}, frame={videoPlayer.frame}, time={videoPlayer.time:F3}, playing={videoPlayer.isPlaying}. Continuing the scene flow.", this);
                    break;
                }

                yield return null;
            }

            videoUI.SetSkipAvailable(false);
            if (videoPlayer != null)
            {
                yield return FadeTo(1f);
            }
        }
        finally
        {
            PlaytestLog.Record(PlaytestEventNames.VideoClosed, clip, result: hasVideoError ? PlaytestResults.Failed : hasVideoEnded ? PlaytestResults.Ended : PlaytestResults.Interrupted,
                durationSeconds: videoPlayer != null ? videoPlayer.time : -1d);
            if (isShowingLoadingOverlay && uiManager != null)
            {
                uiManager.HideLoadingOverlay();
            }

            CleanupVideo();
        }
    }

    private UICutsceneVideo CreateVideoOutput(VideoClip clip)
    {
        int width = Mathf.Max(1, (int)clip.width);
        int height = Mathf.Max(1, (int)clip.height);
        RenderTextureDescriptor descriptor = new RenderTextureDescriptor(width, height)
        {
            graphicsFormat = UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8A8_UNorm,
            depthStencilFormat = UnityEngine.Experimental.Rendering.GraphicsFormat.None,
            msaaSamples = 1,
            useMipMap = false,
            autoGenerateMips = false
        };
        cutsceneVideoTexture = new RenderTexture(descriptor)
        {
            name = "CutsceneVideoTexture",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Point,
            anisoLevel = 0
        };
        if (!cutsceneVideoTexture.Create())
        {
            GameDebugger.LogError($"Could not create the video render texture for {clip.name}.", this);
            return null;
        }

        UIManager uiManager = GameServices.UI;
        cutsceneVideoUI = uiManager != null ? uiManager.CreateOverlay<UICutsceneVideo>() : null;
        if (cutsceneVideoUI == null)
        {
            GameDebugger.LogError("Cutscene video UI is missing. Check the UI prefab catalog.", this);
            return null;
        }

        cutsceneVideoUI.Initialize(uiManager);
        float pixelAspect = clip.pixelAspectRatioDenominator > 0
            ? (float)clip.pixelAspectRatioNumerator / clip.pixelAspectRatioDenominator
            : 1f;
        cutsceneVideoUI.Configure(cutsceneVideoTexture, width * pixelAspect / height);
        cutsceneVideoUI.SkipRequested += OnVideoSkipRequested;
        return cutsceneVideoUI;
    }

    private void ConfigureVideoAudio(VideoPlayer videoPlayer)
    {
        if (mixerConfig == null)
        {
            mixerConfig = Resources.Load<AudioMixerConfig>(AudioMixerConfig.DefaultResourcePath);
        }

        if (mixerConfig == null || mixerConfig.Mixer == null || mixerConfig.CinematicGroup == null ||
            mixerConfig.CinematicGroup.audioMixer != mixerConfig.Mixer)
        {
            videoPlayer.audioOutputMode = VideoAudioOutputMode.None;
            GameDebugger.LogError("Video audio mixer config is missing or has an invalid Cinematic group. Video audio is muted.", this);
            return;
        }

        videoPlayer.audioOutputMode = VideoAudioOutputMode.AudioSource;
        ushort trackCount = (ushort)Mathf.Min(videoPlayer.clip.audioTrackCount, VideoPlayer.controlledAudioTrackMaxCount);
        videoPlayer.controlledAudioTrackCount = trackCount;
        for (ushort trackIndex = 0; trackIndex < trackCount; trackIndex++)
        {
            GameObject sourceObject = new GameObject($"Video Audio Track {trackIndex}");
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

    private void OnVideoError(VideoPlayer source, string message)
    {
        PlaytestLog.Record(PlaytestEventNames.VideoFailed, source != null ? source.clip : null, result: PlaytestResults.Failed, reason: message);
        hasVideoError = true;
        GameDebugger.LogError($"Video playback failed: {message}", this);
    }

    private void OnVideoEnded(VideoPlayer source)
    {
        PlaytestLog.Record(PlaytestEventNames.VideoCompleted, source != null ? source.clip : null, durationSeconds: source != null ? source.time : -1d);
        hasVideoEnded = true;
    }

    private void OnVideoSkipRequested()
    {
        if (cutsceneVideoPlayer == null || hasVideoError || hasVideoEnded)
        {
            return;
        }

        PlaytestLog.Record(PlaytestEventNames.VideoSkipped, cutsceneVideoPlayer.clip, durationSeconds: cutsceneVideoPlayer.time);
        hasVideoEnded = true;
        cutsceneVideoPlayer.Pause();
    }

    private void OnVideoFrameReady(VideoPlayer source, long frameIndex)
    {
        hasVideoFrame = true;
    }

    private void CleanupVideo()
    {
        hasVideoError = true;
        if (cutsceneVideoPlayer != null)
        {
            cutsceneVideoPlayer.errorReceived -= OnVideoError;
            cutsceneVideoPlayer.loopPointReached -= OnVideoEnded;
            cutsceneVideoPlayer.frameReady -= OnVideoFrameReady;
            cutsceneVideoPlayer.Stop();
            cutsceneVideoPlayer.targetTexture = null;
            Destroy(cutsceneVideoPlayer.gameObject);
            cutsceneVideoPlayer = null;
        }

        if (cutsceneVideoUI != null)
        {
            cutsceneVideoUI.SkipRequested -= OnVideoSkipRequested;
            cutsceneVideoUI.Hide();
            Destroy(cutsceneVideoUI.gameObject);
            cutsceneVideoUI = null;
        }

        if (cutsceneVideoTexture != null)
        {
            cutsceneVideoTexture.Release();
            Destroy(cutsceneVideoTexture);
            cutsceneVideoTexture = null;
        }
    }

    private IEnumerator LoadSceneRoutine(string sceneName, GameState stateAfterLoad, System.Action<bool> onLoaded = null, ChapterEntryMode entryMode = ChapterEntryMode.Travel)
    {
        if (entryMode != ChapterEntryMode.NewGame) { GameServices.Save?.CaptureActiveWorld(); }
        EntryMode = entryMode;
        IsLoading = true;
        UIManager uiManager = GameServices.UI;
        try
        {
            GameServices.Manager.SetState(GameState.Cutscene);
            StopSceneAudio();
            yield return FadeTo(1f);

            AsyncOperation operation = TryBeginSceneLoad(sceneName);
            if (operation == null)
            {
                yield return FadeTo(0f);
                GameServices.Manager.SetState(stateAfterLoad);
                onLoaded?.Invoke(false);
                yield break;
            }

            // Keep the current screen visible until the opaque fade covers its removal.
            uiManager?.ClearSceneUI();
            operation.allowSceneActivation = false;
            bool isShowingLoadingOverlay = uiManager != null && uiManager.ShowLoadingOverlay();
            double loadingDeadline = 0d;
            if (isShowingLoadingOverlay)
            {
                yield return FadeTo(0f);
                loadingDeadline = Time.realtimeSinceStartupAsDouble + minimumLoadingTime;
            }

            while (operation.progress < 0.9f ||
                (isShowingLoadingOverlay && Time.realtimeSinceStartupAsDouble < loadingDeadline))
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

            DataRegistry data = GameServices.Data;
            SceneId sceneId = data != null ? data.GetSceneIdByPath(SceneManager.GetActiveScene().path) : SceneId.None;
            ChapterDefinition loadedChapter = data != null ? data.GetChapterByScene(sceneId) : null;
            CurrentChapterId = loadedChapter != null ? loadedChapter.ChapterId : ChapterId.None;
            if (loadedChapter != null)
            {
                visitedChapters.Add(loadedChapter.ChapterId);
                ChapterSceneBindings bindings = ChapterSceneBindings.FindIn(SceneManager.GetActiveScene());
                if (bindings == null && entryMode == ChapterEntryMode.LoadGame)
                {
                    onLoaded?.Invoke(false);
                    yield break;
                }
                float readyDeadline = Time.realtimeSinceStartup + 15f;
                while (bindings != null && !bindings.IsReady && string.IsNullOrEmpty(bindings.RestoreError) && Time.realtimeSinceStartup < readyDeadline)
                {
                    yield return null;
                }
                if (bindings != null && !bindings.IsReady)
                {
                    onLoaded?.Invoke(false);
                    yield break;
                }
                if (entryMode == ChapterEntryMode.NewGame && loadedChapter.ChapterId == ChapterId.Attic && bindings != null && bindings.Player != null)
                {
                    // Let the authored spawn settle on the floor before revealing the seated pose.
                    StarterAssets.ThirdPersonController movement = bindings.Player.GetComponent<StarterAssets.ThirdPersonController>();
                    float groundedDeadline = Time.realtimeSinceStartup + 0.75f;
                    while (movement != null && !(bindings.PlayerMotor != null && bindings.PlayerMotor.Controlled
                        ? bindings.PlayerMotor.Grounded : bindings.Player.isGrounded) && Time.realtimeSinceStartup < groundedDeadline)
                    {
                        yield return null;
                    }
                }
                if (uiManager != null)
                {
                    yield return uiManager.WarmUpItemAcquiredPopup();
                }

                ChapterOpeningPresentation opening = bindings != null && bindings.Player != null
                    ? bindings.Player.GetComponent<ChapterOpeningPresentation>() : null;
                if (opening != null && opening.Prepare(entryMode, loadedChapter.ChapterId))
                {
                    activeOpeningPresentation = opening;
                }
                else
                {
                    CompleteChapterEntryFlows(entryMode);
                }
            }

            ApplySceneAudio(stateAfterLoad);
            uiManager?.HideLoadingOverlay();
            yield return FadeTo(0f);
            if (activeOpeningPresentation != null)
            {
                yield return activeOpeningPresentation.Play();
                activeOpeningPresentation = null;
                CompleteChapterEntryFlows(entryMode);
            }
            GameServices.Manager.SetState(stateAfterLoad);
            if (loadedChapter != null) { GameServices.Save?.NotifyChapterReady(); }
            onLoaded?.Invoke(true);
        }
        finally
        {
            activeOpeningPresentation?.Cancel();
            activeOpeningPresentation = null;
            uiManager?.HideLoadingOverlay();
            IsLoading = false;
        }
    }

    private static void CompleteChapterEntryFlows(ChapterEntryMode entryMode)
    {
        foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
        {
            foreach (FlowSystem flow in root.GetComponentsInChildren<FlowSystem>(true))
            {
                flow.CompleteChapterEntry(entryMode);
            }
        }
    }

    private AsyncOperation TryBeginSceneLoad(string sceneName)
    {
        try
        {
            return SceneManager.LoadSceneAsync(sceneName);
        }
        catch (System.Exception exception)
        {
            GameDebugger.LogError($"Failed to load scene {sceneName}: {exception.Message}", this);
            return null;
        }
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
        fadeCanvasGroup.blocksRaycasts = true;
        fadeCanvasGroup.interactable = false;

        GameObject fadeImageObject = new GameObject("FadeImage");
        fadeImageObject.transform.SetParent(fadeCanvasObject.transform, false);
        fadeImage = fadeImageObject.AddComponent<Image>();
        fadeImage.color = fadeColor;
        fadeImage.raycastTarget = true;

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

    private void StopSceneAudio()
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
            DataRegistry data = GameServices.Data;
            SceneId sceneId = data != null ? data.GetSceneIdByPath(SceneManager.GetActiveScene().path) : SceneId.None;
            ChapterDefinition chapter = data != null ? data.GetChapterByScene(sceneId) : null;
            SoundId bgmSoundId = chapter != null ? chapter.BgmSoundId : SoundId.None;
            SoundId ambienceSoundId = chapter != null ? chapter.AmbienceSoundId : SoundId.None;
            if (bgmSoundId != SoundId.None)
            {
                audioManager.PlayBgm(bgmSoundId);
            }
            else
            {
                audioManager.StopBgm(0f);
            }

            if (ambienceSoundId != SoundId.None)
            {
                audioManager.PlayAmbience(ambienceSoundId);
            }
            else
            {
                audioManager.StopAmbience(0f);
            }
        }
        else if (stateAfterLoad == GameState.Title)
        {
            audioManager.StopAmbience();
        }
    }
}
