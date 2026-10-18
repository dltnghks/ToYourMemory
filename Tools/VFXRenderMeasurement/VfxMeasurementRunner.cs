using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
    }

    public static bool UseLegacyRender { get; private set; }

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

        UseLegacyRender = GetArgument("-vfx-mode") == "before";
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
            mode = UseLegacyRender ? "before" : "after",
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
        report.screenshot = Path.ChangeExtension(reportPath, ".png");
        ScreenCapture.CaptureScreenshot(report.screenshot);
        yield return new WaitForSecondsRealtime(0.5f);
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

    private void OnVisibilityChanged(UIBase popup, bool visible)
    {
        if (visible && report.visibleFrame < 0)
        {
            report.visibleFrame = Time.frameCount;
            report.visibleTimeMs = Time.realtimeSinceStartupAsDouble * 1000.0;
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
