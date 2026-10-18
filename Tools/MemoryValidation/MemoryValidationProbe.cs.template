#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;

public sealed class MemoryValidationProbe : MonoBehaviour
{
    [Serializable]
    private sealed class Configuration
    {
        public string outputDirectory;
        public string settingsJson;
        public string expectedProductName;
        public int rounds = 2;
        public float timeoutSeconds = 300f;
    }

    [Serializable]
    private sealed class CounterValue
    {
        public string name;
        public long bytes;
    }

    [Serializable]
    private sealed class TextureValue
    {
        public string name;
        public string type;
        public int width;
        public int height;
        public string format;
        public bool readable;
        public long runtimeBytes;
    }

    [Serializable]
    private sealed class Checkpoint
    {
        public string utc;
        public double elapsedSeconds;
        public string phase;
        public string scene;
        public string gameState;
        public int width;
        public int height;
        public int quality;
        public int targetFps;
        public int vSyncCount;
        public long unityAllocated;
        public long unityReserved;
        public long managedUsed;
        public List<CounterValue> counters = new List<CounterValue>();
        public List<TextureValue> topTextures = new List<TextureValue>();
    }

    [Serializable]
    private sealed class Metadata
    {
        public string unityVersion;
        public string productName;
        public string persistentDataPath;
        public string graphicsDevice;
        public string graphicsApi;
        public string processor;
        public int systemMemoryMB;
        public int graphicsMemoryMB;
        public bool developmentBuild;
        public bool batchMode;
        public string scenario;
        public List<string> availableCounters;
    }

    private static Configuration configuration;
    private readonly Dictionary<string, ProfilerRecorder> recorders = new Dictionary<string, ProfilerRecorder>();
    private readonly string[] counterNames =
    {
        "System Used Memory", "Total Used Memory", "Total Reserved Memory",
        "GC Used Memory", "GC Reserved Memory", "Gfx Used Memory",
        "Texture Memory", "Mesh Memory", "Audio Used Memory",
        "Profiler Used Memory", "Profiler Reserved Memory", "Texture Count", "Mesh Count"
    };
    private StreamWriter samples;
    private string phase = "startup";
    private double started;
    private double nextSample;
    private bool finished;
    private Camera sweepCamera;
    private ThirdPersonCameraController cameraController;
    private bool controllerWasEnabled;
    private Vector3 originalCameraPosition;
    private Quaternion originalCameraRotation;
    private Vector3 sweepPivot;
    private double sweepStarted;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        if (Application.isEditor || !Debug.isDebugBuild)
        {
            return;
        }
        string[] arguments = Environment.GetCommandLineArgs();
        int option = Array.IndexOf(arguments, "--memory-test-config");
        if (option < 0 || option + 1 >= arguments.Length)
        {
            return;
        }
        configuration = JsonUtility.FromJson<Configuration>(File.ReadAllText(arguments[option + 1]));
        if (Application.productName != configuration.expectedProductName)
        {
            throw new InvalidOperationException("Memory test requires its isolated product name.");
        }
        configuration.outputDirectory = Path.GetFullPath(configuration.outputDirectory);
        Directory.CreateDirectory(configuration.outputDirectory);
        // This build has a separate product name and therefore separate PlayerPrefs/Saves.
        PlayerPrefs.SetString("ToYourMemory.Settings.v1", configuration.settingsJson);
        PlayerPrefs.Save();
        Application.runInBackground = true;
        GameObject host = new GameObject("MemoryValidationProbe");
        DontDestroyOnLoad(host);
        host.AddComponent<MemoryValidationProbe>();
    }

    private IEnumerator Start()
    {
        started = Time.realtimeSinceStartupAsDouble;
        foreach (string counterName in counterNames)
        {
            ProfilerRecorder recorder = ProfilerRecorder.StartNew(ProfilerCategory.Memory, counterName, 1);
            if (recorder.Valid)
            {
                recorders.Add(counterName, recorder);
            }
            else
            {
                recorder.Dispose();
            }
        }
        samples = new StreamWriter(Path.Combine(configuration.outputDirectory, "memory-samples.csv"));
        samples.AutoFlush = true;
        samples.WriteLine("utc,elapsedSeconds,phase,scene," + string.Join(",", counterNames)
            + ",UnityAllocated,ManagedUsed");
        Metadata metadata = new Metadata
        {
            unityVersion = Application.unityVersion,
            productName = Application.productName,
            persistentDataPath = Application.persistentDataPath,
            graphicsDevice = SystemInfo.graphicsDeviceName,
            graphicsApi = SystemInfo.graphicsDeviceType.ToString(),
            processor = SystemInfo.processorType,
            systemMemoryMB = SystemInfo.systemMemorySize,
            graphicsMemoryMB = SystemInfo.graphicsMemorySize,
            developmentBuild = Debug.isDebugBuild,
            batchMode = Application.isBatchMode,
            scenario = "Title baseline; two new Chap_01 loads, scripted camera sweeps, and returns to Title. No forced GC or UnloadUnusedAssets.",
            availableCounters = recorders.Keys.ToList()
        };
        File.WriteAllText(Path.Combine(configuration.outputDirectory, "player-metadata.json"), JsonUtility.ToJson(metadata, true));
        yield return Observe("title_warmup", 15);
        yield return Observe("title_baseline", 10);
        Capture("title_baseline");
        for (int round = 1; round <= configuration.rounds; round++)
        {
            phase = "chapter_loading_" + round;
            GameServices.SceneFlow.LoadChapter(ChapterId.Attic, ChapterEntryMode.NewGame);
            yield return WaitForScene("Chap_01");
            yield return Observe("chapter_warmup_" + round, 15);
            yield return Observe("chapter_idle_" + round, 10);
            Capture("chapter_idle_" + round);

            phase = "dialogue_advance_" + round;
            for (int press = 0; press < 60 && GameServices.Dialogue != null && GameServices.Dialogue.IsPlaying; press++)
            {
                GameServices.UI?.CloseAllPopups();
                GameServices.Dialogue.Advance();
                yield return new WaitForSecondsRealtime(0.15f);
            }
            GameServices.UI?.CloseAllPopups();
            if (GameServices.Manager != null)
            {
                GameServices.Manager.SetState(GameState.Playing);
            }
            BeginCameraSweep();
            yield return Observe("camera_sweep_" + round, 20);
            EndCameraSweep();
            yield return Observe("chapter_after_sweep_" + round, 10);
            Capture("chapter_after_sweep_" + round);

            phase = "title_loading_" + round;
            GameServices.SceneFlow.LoadTitle();
            yield return WaitForScene("Title");
            yield return Observe("title_after_round_" + round, 15);
            Capture("title_after_round_" + round);
        }
        Finish("Completed", 0);
    }

    private IEnumerator WaitForScene(string sceneName)
    {
        double deadline = Time.realtimeSinceStartupAsDouble + 40;
        while (SceneManager.GetActiveScene().name != sceneName || GameServices.SceneFlow.IsTransitioning)
        {
            if (Time.realtimeSinceStartupAsDouble > deadline)
            {
                Finish("SceneTimeout:" + sceneName, 2);
                yield break;
            }
            yield return null;
        }
    }

    private IEnumerator Observe(string label, float seconds)
    {
        phase = label;
        Debug.Log("MEMORY_PHASE " + label);
        double until = Time.realtimeSinceStartupAsDouble + seconds;
        while (!finished && Time.realtimeSinceStartupAsDouble < until)
        {
            yield return null;
        }
    }

    private void Update()
    {
        if (finished || samples == null)
        {
            return;
        }
        double elapsed = Time.realtimeSinceStartupAsDouble - started;
        if (elapsed > configuration.timeoutSeconds)
        {
            Finish("TimedOut", 2);
            return;
        }
        if (elapsed < nextSample)
        {
            return;
        }
        nextSample = elapsed + 1;
        List<string> values = new List<string>
        {
            DateTime.UtcNow.ToString("O"), elapsed.ToString("F3", CultureInfo.InvariantCulture),
            phase, SceneManager.GetActiveScene().name
        };
        foreach (string counterName in counterNames)
        {
            values.Add(Value(counterName).ToString(CultureInfo.InvariantCulture));
        }
        values.Add(Profiler.GetTotalAllocatedMemoryLong().ToString(CultureInfo.InvariantCulture));
        values.Add(Profiler.GetMonoUsedSizeLong().ToString(CultureInfo.InvariantCulture));
        samples.WriteLine(string.Join(",", values));
    }

    private long Value(string name)
    {
        return recorders.TryGetValue(name, out ProfilerRecorder recorder) && recorder.Count > 0
            ? recorder.LastValue : -1;
    }

    private void BeginCameraSweep()
    {
        sweepCamera = Camera.main;
        if (sweepCamera == null)
        {
            throw new InvalidOperationException("Chap_01 main camera is missing.");
        }
        cameraController = FindAnyObjectByType<ThirdPersonCameraController>();
        if (cameraController != null)
        {
            controllerWasEnabled = cameraController.enabled;
            cameraController.enabled = false;
        }
        originalCameraPosition = sweepCamera.transform.position;
        originalCameraRotation = sweepCamera.transform.rotation;
        sweepPivot = originalCameraPosition + originalCameraRotation * Vector3.forward * 2f;
        sweepStarted = Time.realtimeSinceStartupAsDouble;
    }

    private void LateUpdate()
    {
        if (sweepCamera == null)
        {
            return;
        }
        float angle = (float)(Time.realtimeSinceStartupAsDouble - sweepStarted) * 36f;
        Vector3 offset = Quaternion.Euler(0, angle, 0) * (originalCameraPosition - sweepPivot);
        sweepCamera.transform.SetPositionAndRotation(sweepPivot + offset,
            Quaternion.LookRotation(sweepPivot - (sweepPivot + offset), Vector3.up));
    }

    private void EndCameraSweep()
    {
        if (sweepCamera != null)
        {
            sweepCamera.transform.SetPositionAndRotation(originalCameraPosition, originalCameraRotation);
        }
        if (cameraController != null)
        {
            cameraController.enabled = controllerWasEnabled;
        }
        sweepCamera = null;
        cameraController = null;
    }

    private void Capture(string label)
    {
        Checkpoint checkpoint = new Checkpoint
        {
            utc = DateTime.UtcNow.ToString("O"),
            elapsedSeconds = Time.realtimeSinceStartupAsDouble - started,
            phase = label,
            scene = SceneManager.GetActiveScene().name,
            gameState = GameServices.Manager != null ? GameServices.Manager.CurrentState.ToString() : "",
            width = Screen.width,
            height = Screen.height,
            quality = QualitySettings.GetQualityLevel(),
            targetFps = Application.targetFrameRate,
            vSyncCount = QualitySettings.vSyncCount,
            unityAllocated = Profiler.GetTotalAllocatedMemoryLong(),
            unityReserved = Profiler.GetTotalReservedMemoryLong(),
            managedUsed = Profiler.GetMonoUsedSizeLong()
        };
        foreach (string name in counterNames)
        {
            checkpoint.counters.Add(new CounterValue { name = name, bytes = Value(name) });
        }
        foreach (Texture texture in Resources.FindObjectsOfTypeAll<Texture>())
        {
            Texture2D texture2D = texture as Texture2D;
            checkpoint.topTextures.Add(new TextureValue
            {
                name = texture.name,
                type = texture.GetType().Name,
                width = texture.width,
                height = texture.height,
                format = texture2D != null ? texture2D.format.ToString() : texture is RenderTexture renderTexture ? renderTexture.format.ToString() : "",
                readable = texture2D != null && texture2D.isReadable,
                runtimeBytes = Profiler.GetRuntimeMemorySizeLong(texture)
            });
        }
        checkpoint.topTextures = checkpoint.topTextures.OrderByDescending(x => x.runtimeBytes).Take(25).ToList();
        File.WriteAllText(Path.Combine(configuration.outputDirectory, label + ".json"), JsonUtility.ToJson(checkpoint, true));
        Debug.Log("MEMORY_CHECKPOINT " + label + " System=" + Value("System Used Memory"));
    }

    private void Finish(string status, int exitCode)
    {
        if (finished)
        {
            return;
        }
        finished = true;
        EndCameraSweep();
        samples?.Dispose();
        samples = null;
        foreach (ProfilerRecorder recorder in recorders.Values)
        {
            recorder.Dispose();
        }
        recorders.Clear();
        File.WriteAllText(Path.Combine(configuration.outputDirectory, "completion.json"),
            "{\"status\":\"" + status + "\",\"elapsedSeconds\":"
            + (Time.realtimeSinceStartupAsDouble - started).ToString("F3", CultureInfo.InvariantCulture) + "}");
        Application.Quit(exitCode);
    }

    private void OnDestroy()
    {
        if (!finished && samples != null)
        {
            Finish("DestroyedBeforeCompletion", 2);
        }
    }
}
#endif
