using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// This runner exists only in the isolated measurement project.
public sealed class VfxMeasurementRunner : MonoBehaviour
{
    [Serializable]
    private sealed class CaptureState
    {
        public string phase;
    }

    [Serializable]
    private sealed class CameraFrame
    {
        public int frame;
        public int renders;
    }

    [Serializable]
    private sealed class RunReport
    {
        public string phase;
        public string mode;
        public string error;
        public string product;
        public string storage;
        public string scene;
        public string item;
        public string graphicsApi;
        public string gpu;
        public int width;
        public int height;
        public int quality;
        public int vSyncCount;
        public int targetFrameRate;
        public int visibleFrame = -1;
        public int effectsPlaying;
        public double visibleTimeMs;
        public string screenshot;
        public CameraFrame[] cameraFrames;
        public Preparation preparation;
        public ResourcesState beforePopup;
        public ResourcesState whilePlaying;
        public ResourcesState afterClose;
        public ResourcesState afterReopen;
        public ResourcesState afterSceneExit;
        public bool sameResourcesOnReopen;
        public bool texturesDestroyedOnSceneExit;
        public bool popupHiddenAfterPreparation;
        public int effectsPlayingOnReopen;
    }

    [Serializable]
    private sealed class Preparation
    {
        public double durationMs;
        public int frames;
        public float fadeAlpha;
        public int visibilityEvents;
        public int warmedEffects;
    }

    [Serializable]
    private sealed class TextureState
    {
        public int id;
        public int width;
        public int height;
        public string format;
        public long memoryBytes;
    }

    [Serializable]
    private sealed class ResourcesState
    {
        public int[] ids;
        public TextureState[] textures;
        public long textureBytes;
        public int liveParticles;
        public int activeSources;
        public int visibleOutputs;
    }

    public static string Mode { get; private set; }
    private static string visibleMarkerName;
    private static Preparation preparation;
    private static double preparationStarted;
    private static int preparationFrame;

    public static void BeginPreparation(ItemAcquiredPopup popup)
    {
        preparation = new Preparation();
        preparationStarted = Time.realtimeSinceStartupAsDouble;
        preparationFrame = Time.frameCount;
        CanvasGroup fade = typeof(SceneFlowManager).GetField("fadeCanvasGroup", BindingFlags.Instance | BindingFlags.NonPublic)
            .GetValue(GameServices.SceneFlow) as CanvasGroup;
        preparation.fadeAlpha = fade != null ? fade.alpha : -1f;
        popup.VisibilityChanged += CountPreparationVisibility;
    }

    public static void EndPreparation(ItemAcquiredPopup popup)
    {
        popup.VisibilityChanged -= CountPreparationVisibility;
        preparation.durationMs = (Time.realtimeSinceStartupAsDouble - preparationStarted) * 1000.0;
        preparation.frames = Time.frameCount - preparationFrame;
        preparation.warmedEffects = popup.GetComponentsInChildren<UIParticleEffect>(true)
            .Count(effect => (bool)Field(effect, "isWarmedUp"));
    }

    private static void CountPreparationVisibility(UIBase popup, bool visible)
    {
        preparation.visibilityEvents++;
    }

    private readonly Dictionary<int, int> cameraRenders = new Dictionary<int, int>();
    private RunReport report;
    private string reportPath;
    private string captureStatusPath;
    private double deadline;
    private bool finished;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Configure()
    {
        if (Application.productName != "ToYourMemory VFX Benchmark")
        {
            return;
        }

        Mode = GetArgument("-vfx-mode");
        visibleMarkerName = "VFXBenchmark.PopupVisible:" + GetArgument("-connection-id");
        SettingsData settings = SettingsData.CreateDefault();
        settings.Graphics.ScreenMode = (GameScreenMode)0;
        settings.Graphics.ResolutionWidth = 1920;
        settings.Graphics.ResolutionHeight = 1080;
        settings.Graphics.FrameRateLimit = FrameRateLimit.Unlimited;
        settings.Graphics.QualityLevel = 1;
        settings.Graphics.ShadowQuality = (GraphicsQualityLevel)2;
        settings.Graphics.ParticleQuality = (GraphicsQualityLevel)2;
        settings.Graphics.VSync = true;
        PlayerPrefs.SetString("ToYourMemory.Settings.v1", JsonUtility.ToJson(settings));
        Application.runInBackground = true;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Initialize()
    {
        if (Application.productName != "ToYourMemory VFX Benchmark")
        {
            return;
        }

        GameObject host = new GameObject("VFX Measurement Runner");
        DontDestroyOnLoad(host);
        host.AddComponent<VfxMeasurementRunner>();
    }

    private IEnumerator Start()
    {
        reportPath = GetArgument("-vfx-report");
        captureStatusPath = GetArgument("-vfx-capture-status");
        if (string.IsNullOrEmpty(reportPath) || string.IsNullOrEmpty(captureStatusPath))
        {
            Application.Quit(2);
            yield break;
        }

        report = new RunReport
        {
            phase = "loading_chapter",
            mode = Mode,
            product = Application.productName,
            storage = Application.persistentDataPath,
            graphicsApi = SystemInfo.graphicsDeviceType.ToString(),
            gpu = SystemInfo.graphicsDeviceName
        };
        deadline = Time.realtimeSinceStartupAsDouble + 180.0;
        WriteReport();
        CoreBootstrapper.EnsureInitialized();
        while (GameServices.SceneFlow == null || GameServices.UI == null || GameServices.Data == null ||
               GameServices.Data.GetChapter(ChapterId.Attic) == null || GameServices.SceneFlow.IsTransitioning)
        {
            yield return null;
        }

        yield return new WaitForSecondsRealtime(1f);
        GameServices.UI.CloseAllPopups();
        GameServices.UI.ClearSceneUI();
        GameServices.SceneFlow.LoadChapter(ChapterId.Attic, ChapterEntryMode.NewGame);
        while (SceneManager.GetActiveScene().name != "Chap_01" || GameServices.SceneFlow.IsTransitioning)
        {
            yield return null;
        }

        yield return new WaitForSecondsRealtime(5f);
        while (GameServices.Save != null && GameServices.Save.IsBusy)
        {
            yield return null;
        }

        report.scene = SceneManager.GetActiveScene().path;
        report.width = Screen.width;
        report.height = Screen.height;
        report.quality = QualitySettings.GetQualityLevel();
        report.vSyncCount = QualitySettings.vSyncCount;
        report.targetFrameRate = Application.targetFrameRate;
        report.preparation = preparation;
        ItemAcquiredPopup preparedPopup = GameServices.UI.TryGetPopup(out ItemAcquiredPopup cached) ? cached : null;
        report.beforePopup = Snapshot(preparedPopup);
        report.popupHiddenAfterPreparation = preparedPopup == null ||
            (!preparedPopup.IsOpen && !preparedPopup.gameObject.activeSelf &&
             preparedPopup.PresentationState == UIPresentationState.Hidden && !GameServices.UI.HasOpenPopup &&
             preparedPopup.GetComponent<CanvasGroup>().alpha == 0f &&
             !preparedPopup.GetComponent<CanvasGroup>().interactable && !preparedPopup.GetComponent<CanvasGroup>().blocksRaycasts);
        report.phase = "ready_for_capture";
        WriteReport();
        while (ReadCapturePhase() != "recording_waiting_for_vfx")
        {
            yield return new WaitForSecondsRealtime(0.2f);
        }

        yield return new WaitForSecondsRealtime(1f);
        SaveAssetCatalog catalog = SaveAssetCatalog.GetDefault();
        ItemDefinition item = catalog != null ? catalog.GetItem("attic_duster") : null;
        if (item == null || item.Icon == null)
        {
            Fail("The real attic_duster item or its icon is missing.");
            yield break;
        }

        ItemAcquiredPopup popup = GameServices.UI.GetPopup<ItemAcquiredPopup>();
        if (popup == null || popup.GetComponent<ItemAcquiredPopupVfx>() == null)
        {
            Fail("The authored acquisition popup or its VFX is missing.");
            yield break;
        }

        report.item = item.ItemId;
        popup.SetItem(item, 1);
        RenderPipelineManager.beginCameraRendering += CountCamera;
        popup.VisibilityChanged += OnVisibilityChanged;
        GameServices.UI.OpenPopup(popup);
        while (report.visibleFrame < 0)
        {
            yield return null;
        }

        while (ReadCapturePhase() != "saved")
        {
            if (ReadCapturePhase() == "failed")
            {
                Fail("The Editor capture watcher failed.");
                yield break;
            }

            yield return new WaitForSecondsRealtime(0.1f);
        }

        RenderPipelineManager.beginCameraRendering -= CountCamera;
        popup.VisibilityChanged -= OnVisibilityChanged;
        report.cameraFrames = cameraRenders.OrderBy(entry => entry.Key)
            .Select(entry => new CameraFrame { frame = entry.Key, renders = entry.Value }).ToArray();
        report.effectsPlaying = popup.GetComponentsInChildren<UIParticleEffect>(true).Count(effect => effect.IsPlaying);
        report.whilePlaying = Snapshot(popup);
        report.phase = "captured";
        WriteReport();
        UnityEngine.Object[] ownedTextures = GetTextures(popup).Cast<UnityEngine.Object>().ToArray();
        report.screenshot = Path.ChangeExtension(reportPath, ".png");
        ScreenCapture.CaptureScreenshot(report.screenshot);
        yield return new WaitForSecondsRealtime(0.5f);
        GameServices.UI.Close(popup);
        while (popup.IsOpen || popup.IsTransitioning)
        {
            yield return null;
        }
        yield return null;
        report.afterClose = Snapshot(popup);
        report.phase = "closed";
        WriteReport();
        popup.SetItem(item, 1);
        GameServices.UI.OpenPopup(popup);
        while (popup.PresentationState != UIPresentationState.Visible)
        {
            yield return null;
        }
        report.afterReopen = Snapshot(popup);
        report.sameResourcesOnReopen = report.whilePlaying.ids.SequenceEqual(report.afterReopen.ids);
        report.effectsPlayingOnReopen = popup.GetComponentsInChildren<UIParticleEffect>(true).Count(effect => effect.IsPlaying);
        report.phase = "reopened";
        WriteReport();
        GameServices.UI.Close(popup);
        while (popup.IsOpen || popup.IsTransitioning)
        {
            yield return null;
        }
        GameServices.SceneFlow.LoadTitle();
        report.phase = "returning_to_title";
        WriteReport();
        while (SceneManager.GetActiveScene().name != "Title" || GameServices.SceneFlow.IsTransitioning)
        {
            yield return null;
        }
        yield return null;
        report.afterSceneExit = Snapshot(popup);
        report.texturesDestroyedOnSceneExit = ownedTextures.All(texture => texture == null);
        report.phase = "completed";
        WriteReport();
        finished = true;
        Application.Quit(0);
    }

    private void Update()
    {
        if (!finished && report != null && Time.realtimeSinceStartupAsDouble > deadline)
        {
            Fail("Benchmark did not complete within three minutes; last phase: " + report.phase);
        }
    }

    private void CountCamera(ScriptableRenderContext context, Camera camera)
    {
        if (camera.name != "VFX Render Camera")
        {
            return;
        }

        int frame = Time.frameCount;
        cameraRenders.TryGetValue(frame, out int count);
        cameraRenders[frame] = count + 1;
    }

    private static object Field(UIParticleEffect effect, string name)
    {
        return typeof(UIParticleEffect).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(effect);
    }

    private static RenderTexture[] GetTextures(ItemAcquiredPopup popup)
    {
        return popup == null ? Array.Empty<RenderTexture>() : popup.GetComponentsInChildren<UIParticleEffect>(true)
            .SelectMany(effect => new[] { Field(effect, "blackTexture") as RenderTexture, Field(effect, "whiteTexture") as RenderTexture })
            .Where(texture => texture != null).ToArray();
    }

    private static ResourcesState Snapshot(ItemAcquiredPopup popup)
    {
        UIParticleEffect[] effects = popup != null ? popup.GetComponentsInChildren<UIParticleEffect>(true) : Array.Empty<UIParticleEffect>();
        string[] fields = { "runtimeRoot", "sourceInstance", "renderCamera", "blackTexture", "whiteTexture", "outputImage", "outputMaterial" };
        ResourcesState state = new ResourcesState();
        state.ids = effects.SelectMany(effect => fields.Select(name => Field(effect, name) as UnityEngine.Object))
            .Select(resource => resource != null ? resource.GetInstanceID() : 0).ToArray();
        state.textures = GetTextures(popup).Select(texture => new TextureState
        {
            id = texture.GetInstanceID(), width = texture.width, height = texture.height, format = texture.format.ToString(),
            memoryBytes = UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(texture)
        }).ToArray();
        state.textureBytes = state.textures.Sum(texture => texture.memoryBytes);
        foreach (UIParticleEffect effect in effects)
        {
            ParticleSystem[] systems = Field(effect, "particleSystems") as ParticleSystem[];
            state.liveParticles += systems != null ? systems.Where(system => system != null).Sum(system => system.particleCount) : 0;
            GameObject source = Field(effect, "runtimeRoot") as GameObject;
            state.activeSources += source != null && source.activeSelf ? 1 : 0;
            UnityEngine.UI.RawImage output = Field(effect, "outputImage") as UnityEngine.UI.RawImage;
            state.visibleOutputs += output != null && output.gameObject.activeSelf ? 1 : 0;
        }
        return state;
    }

    private void OnVisibilityChanged(UIBase popup, bool visible)
    {
        if (visible && report.visibleFrame < 0)
        {
            UnityEngine.Profiling.Profiler.BeginSample(visibleMarkerName);
            report.visibleFrame = Time.frameCount;
            report.visibleTimeMs = Time.realtimeSinceStartupAsDouble * 1000.0;
            UnityEngine.Profiling.Profiler.EndSample();
        }
    }

    private string ReadCapturePhase()
    {
        if (!File.Exists(captureStatusPath))
        {
            return string.Empty;
        }

        return JsonUtility.FromJson<CaptureState>(File.ReadAllText(captureStatusPath)).phase;
    }

    private void WriteReport()
    {
        File.WriteAllText(reportPath, JsonUtility.ToJson(report, true));
    }

    private void Fail(string message)
    {
        finished = true;
        RenderPipelineManager.beginCameraRendering -= CountCamera;
        report.phase = "failed";
        report.error = message;
        WriteReport();
        Application.Quit(2);
    }

    private static string GetArgument(string name)
    {
        string[] arguments = Environment.GetCommandLineArgs();
        for (int i = 0; i < arguments.Length - 1; i++)
        {
            if (arguments[i] == name)
            {
                return arguments[i + 1];
            }
        }

        return string.Empty;
    }
}
