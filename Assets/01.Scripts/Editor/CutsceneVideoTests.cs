using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.Video;
using Object = UnityEngine.Object;

public sealed class CutsceneVideoTests
{
    private GameObject root;
    private SceneFlowManager flow;
    private bool playbackCompleted;
    private float previousTimeScale;
    private bool previousRunInBackground;
    private GameState previousState;

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        if (!Application.isPlaying)
        {
            yield return new EnterPlayMode();
        }

        CoreBootstrapper.EnsureInitialized();
        Assert.That(GameServices.UI, Is.Not.Null);
        Assert.That(GameServices.Resources, Is.Not.Null);
        Assert.That(GameServices.UI.GetPrefab<UICutsceneVideo>(), Is.Not.Null);
        previousTimeScale = Time.timeScale;
        previousRunInBackground = Application.runInBackground;
        previousState = GameServices.Manager.CurrentState;
        Application.runInBackground = true;

        // Let the bootstrap title transition finish before creating another fade canvas.
        yield return null;
        double transitionDeadline = Time.realtimeSinceStartupAsDouble + 15d;
        while (GameServices.SceneFlow.IsTransitioning && Time.realtimeSinceStartupAsDouble < transitionDeadline)
        {
            yield return null;
        }

        Assert.That(GameServices.SceneFlow.IsTransitioning, Is.False, "The bootstrap scene transition did not finish.");
        GameServices.Manager.SetState(GameState.Cutscene);
        root = new GameObject("CutsceneVideoTests");
        flow = root.AddComponent<SceneFlowManager>();
        SerializedObject settings = new SerializedObject(flow);
        settings.FindProperty("fadeDuration").floatValue = 0.1f;
        settings.FindProperty("minimumLoadingTime").floatValue = 0.1f;
        settings.ApplyModifiedPropertiesWithoutUndo();
        yield return null;
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        if (root != null)
        {
            Object.DestroyImmediate(root);
        }

        if (GameServices.Manager != null)
        {
            GameServices.Manager.SetState(previousState);
        }

        Time.timeScale = previousTimeScale;
        Application.runInBackground = previousRunInBackground;
        yield return null;
        if (Application.isPlaying)
        {
            yield return new ExitPlayMode();
        }
    }

    [UnityTest]
    public IEnumerator IntroAndChapterClear_SkipButtonEndsPlaybackAndReleasesResources()
    {
        string[] clipPaths =
        {
            "Assets/03.Animations/CH01_ANI_Intro_v01.mp4",
            "Assets/03.Animations/CH01_ANI_Clear.mp4"
        };

        for (int i = 0; i < clipPaths.Length; i++)
        {
            Time.timeScale = 1f;
            VideoClip clip = AssetDatabase.LoadAssetAtPath<VideoClip>(clipPaths[i]);
            Assert.That(clip, Is.Not.Null);
            BeginPlayback(clip, i > 0);
            yield return WaitForSkipButton();
            UICutsceneVideo view = Read<UICutsceneVideo>("cutsceneVideoUI");
            VideoPlayer player = Read<VideoPlayer>("cutsceneVideoPlayer");
            RenderTexture texture = Read<RenderTexture>("cutsceneVideoTexture");
            UnityEngine.UI.Button button = view.GetComponentInChildren<UnityEngine.UI.Button>();
            Assert.That(view.GetComponentInChildren<UnityEngine.UI.RawImage>().texture, Is.SameAs(texture));
            Assert.That(player.targetTexture, Is.SameAs(texture));
            Assert.That(texture.IsCreated(), Is.True);
            double playbackDeadline = Time.realtimeSinceStartupAsDouble + 3d;
            while (!player.isPlaying && Time.realtimeSinceStartupAsDouble < playbackDeadline)
            {
                yield return null;
            }

            bool ended = Read<bool>("hasVideoEnded");
            bool error = Read<bool>("hasVideoError");
            Assert.That(player.isPlaying, Is.True,
                $"{clip.name} did not start: prepared={player.isPrepared}, paused={player.isPaused}, frame={player.frame}, time={player.time:F3}, ended={ended}, error={error}, skip={button.interactable}, scale={Time.timeScale}, editorPaused={EditorApplication.isPaused}, state={GameServices.Manager.CurrentState}.");
            Canvas.ForceUpdateCanvases();
            Assert.That(view.GetComponent<Canvas>().overrideSorting, Is.True);
            Assert.That(view.GetComponent<Canvas>().sortingOrder, Is.EqualTo(short.MaxValue - 1));
            RectTransform videoRect = view.GetComponentInChildren<UnityEngine.UI.RawImage>().rectTransform;
            Vector3[] videoCorners = new Vector3[4];
            videoRect.GetWorldCorners(videoCorners);
            Assert.That(Vector3.Distance(videoCorners[0], videoCorners[3]), Is.GreaterThan(100f),
                "The displayed video must have a visible width, including its parent transforms.");
            Assert.That(Vector3.Distance(videoCorners[0], videoCorners[1]), Is.GreaterThan(100f),
                "The displayed video must have a visible height, including its parent transforms.");

            RectTransform rect = (RectTransform)button.transform;
            PointerEventData pointer = new PointerEventData(EventSystem.current)
            {
                position = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center)),
                button = PointerEventData.InputButton.Left
            };
            List<RaycastResult> hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            Assert.That(hits.Count, Is.GreaterThan(0));
            Assert.That(hits[0].gameObject, Is.SameAs(button.gameObject),
                $"Skip is covered by {hits[0].gameObject.transform.root.name}/{hits[0].gameObject.name}; bootstrap transitioning={GameServices.SceneFlow.IsTransitioning}.");

            int requests = 0;
            view.SkipRequested += () => requests++;
            // Verify skipping and fading still finish when gameplay time is paused.
            Time.timeScale = 0f;
            ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerClickHandler);
            ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerClickHandler);
            Assert.That(requests, Is.EqualTo(1));
            Assert.That(button.interactable, Is.False);
            Assert.That(player.isPaused, Is.True);
            Assert.That(playbackCompleted, Is.False);
            yield return WaitForPlaybackEnd();
            yield return WaitForResourcesReleased(view, player, texture);
            AssertReleased(view, player, texture);
        }
    }

    [UnityTest]
    public IEnumerator NaturalEnd_UsesTheSameCleanupWithoutRequestingSkip()
    {
        VideoClip clip = AssetDatabase.LoadAssetAtPath<VideoClip>("Assets/03.Animations/CH01_ANI_Clear.mp4");
        BeginPlayback(clip, false);
        yield return WaitForSkipButton();
        UICutsceneVideo view = Read<UICutsceneVideo>("cutsceneVideoUI");
        VideoPlayer player = Read<VideoPlayer>("cutsceneVideoPlayer");
        RenderTexture texture = Read<RenderTexture>("cutsceneVideoTexture");
        int requests = 0;
        view.SkipRequested += () => requests++;
        player.time = clip.length - 0.25d;
        yield return WaitForPlaybackEnd();
        yield return WaitForResourcesReleased(view, player, texture);
        Assert.That(requests, Is.Zero);
        AssertReleased(view, player, texture);
    }

    [UnityTest]
    public IEnumerator DisabledDuringPlayback_ReleasesVideoAndDoesNotLeaveAnOverlay()
    {
        VideoClip clip = AssetDatabase.LoadAssetAtPath<VideoClip>("Assets/03.Animations/CH01_ANI_Intro_v01.mp4");
        BeginPlayback(clip, false);
        yield return WaitForSkipButton();
        UICutsceneVideo view = Read<UICutsceneVideo>("cutsceneVideoUI");
        VideoPlayer player = Read<VideoPlayer>("cutsceneVideoPlayer");
        RenderTexture texture = Read<RenderTexture>("cutsceneVideoTexture");
        flow.enabled = false;
        Assert.That(view.IsOpen, Is.False);
        Assert.That(view.gameObject.activeSelf, Is.False);
        yield return WaitForResourcesReleased(view, player, texture);
        AssertReleased(view, player, texture);
    }

    private void BeginPlayback(VideoClip clip, bool showLoading)
    {
        playbackCompleted = false;
        typeof(SceneFlowManager).GetMethod("EnsureFadeOverlay", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(flow, null);
        typeof(SceneFlowManager).GetMethod("SetFadeAlpha", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(flow, new object[] { 1f });
        IEnumerator routine = (IEnumerator)typeof(SceneFlowManager)
            .GetMethod("PlayVideoRoutine", BindingFlags.NonPublic | BindingFlags.Instance)
            .Invoke(flow, new object[] { clip, showLoading });
        flow.StartCoroutine(ObservePlayback(routine));
    }

    private IEnumerator ObservePlayback(IEnumerator routine)
    {
        yield return routine;
        playbackCompleted = true;
    }

    private IEnumerator WaitForSkipButton()
    {
        double deadline = Time.realtimeSinceStartupAsDouble + 25d;
        while (Time.realtimeSinceStartupAsDouble < deadline)
        {
            UICutsceneVideo view = Read<UICutsceneVideo>("cutsceneVideoUI");
            if (view != null && view.IsOpen && view.GetComponentInChildren<UnityEngine.UI.Button>().interactable)
            {
                yield break;
            }

            Assert.That(playbackCompleted, Is.False, "Playback ended before displaying the skip button.");
            yield return null;
        }

        Assert.Fail("The skip button did not become available.");
    }

    private IEnumerator WaitForPlaybackEnd()
    {
        double deadline = Time.realtimeSinceStartupAsDouble + 5d;
        while (!playbackCompleted && Time.realtimeSinceStartupAsDouble < deadline)
        {
            yield return null;
        }

        Assert.That(playbackCompleted, Is.True, "Video playback must return to its caller after ending.");
    }

    private IEnumerator WaitForResourcesReleased(UICutsceneVideo view, VideoPlayer player, RenderTexture texture)
    {
        double deadline = Time.realtimeSinceStartupAsDouble + 2d;
        while ((view != null || player != null || texture != null) && Time.realtimeSinceStartupAsDouble < deadline)
        {
            yield return null;
        }
    }

    private void AssertReleased(UICutsceneVideo view, VideoPlayer player, RenderTexture texture)
    {
        Assert.That(view == null, Is.True);
        Assert.That(player == null, Is.True);
        Assert.That(texture == null, Is.True);
        Assert.That(Read<UICutsceneVideo>("cutsceneVideoUI"), Is.Null);
        Assert.That(Read<VideoPlayer>("cutsceneVideoPlayer"), Is.Null);
        Assert.That(Read<RenderTexture>("cutsceneVideoTexture"), Is.Null);
        Assert.That(root.GetComponentsInChildren<AudioSource>(true), Is.Empty);
    }

    private T Read<T>(string name)
    {
        return (T)typeof(SceneFlowManager).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(flow);
    }
}
