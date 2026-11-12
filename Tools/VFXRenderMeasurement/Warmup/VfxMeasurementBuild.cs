using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class VfxMeasurementBuild
{
    [Serializable]
    private sealed class ScriptState
    {
        public string path;
        public string guid;
        public string type;
    }

    [Serializable]
    private sealed class Inspection
    {
        public ScriptState[] before;
        public ScriptState[] after;
        public int titleMissingScripts;
        public int nullRendererFeatures;
        public bool reimportedScripts;
    }

    private const string RecompileKey = "VfxMeasurement.BuildAfterCleanCompilation";

    [InitializeOnLoadMethod]
    private static void ResumeAfterCompilation()
    {
        if (SessionState.GetBool(RecompileKey, false))
        {
            SessionState.SetBool(RecompileKey, false);
            EditorApplication.delayCall += ValidateAndRun;
        }
    }

    public static void RecompileAndRun()
    {
        SessionState.SetBool(RecompileKey, true);
        UnityEditor.Compilation.CompilationPipeline.RequestScriptCompilation(UnityEditor.Compilation.RequestScriptCompilationOptions.CleanBuildCache);
    }

    private static ScriptState[] ReadScripts()
    {
        return new[]
        {
            "Assets/01.Scripts/Manager/GameManager.cs",
            "Assets/01.Scripts/UI/UIManager.cs",
            "Assets/01.Scripts/UI/Effects/UIParticleEffect.cs"
        }.Select(path =>
        {
            MonoScript script = AssetDatabase.LoadAssetAtPath<MonoScript>(path);
            return new ScriptState
            {
                path = path,
                guid = AssetDatabase.AssetPathToGUID(path),
                type = script != null && script.GetClass() != null ? script.GetClass().FullName : "unresolved"
            };
        }).ToArray();
    }

    public static void ValidateAndRun()
    {
        Inspection inspection = new Inspection { before = ReadScripts() };
        inspection.after = ReadScripts();
        UnityEngine.SceneManagement.Scene preview = UnityEditor.SceneManagement.EditorSceneManager.OpenPreviewScene("Assets/00.Scenes/Title.unity");
        try
        {
            inspection.titleMissingScripts = preview.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<Transform>(true))
                .Sum(transform => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(transform.gameObject));
        }
        finally
        {
            UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(preview);
        }

        UnityEngine.Rendering.Universal.UniversalRendererData renderer = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.Universal.UniversalRendererData>("Assets/10.Settings/PC_Renderer.asset");
        inspection.nullRendererFeatures = renderer == null ? -1 : renderer.rendererFeatures.Count(feature => feature == null);
        File.WriteAllText(Path.Combine(Application.dataPath, "../measurement-inspection.json"), JsonUtility.ToJson(inspection, true));
        if (inspection.after.Any(script => script.type == "unresolved") || inspection.titleMissingScripts > 0 || inspection.nullRendererFeatures != 0)
        {
            Debug.LogError("VFX measurement project failed script/renderer reference validation.");
            EditorApplication.Exit(2);
            return;
        }

        Run();
    }

    [Serializable]
    private sealed class Result
    {
        public string result;
        public string unityVersion;
        public string outputPath;
        public string sourceProject;
        public string sceneSource;
        public string[] scenes;
        public string startedUtc;
        public string endedUtc;
        public double durationSeconds;
        public ulong sizeBytes;
        public int errors;
        public int warnings;
        public string[] messages;
    }

    public static void Run()
    {
        string project = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        PlayerSettings.productName = "ToYourMemory VFX Benchmark";
        string output = Path.GetFullPath(Path.Combine(project, "../2026-10-18_warmup_benchmark/ToYourMemory.exe"));
        string[] scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray();
        string started = DateTime.UtcNow.ToString("O");
        BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = output,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.Development | BuildOptions.ConnectWithProfiler | BuildOptions.DetailedBuildReport | BuildOptions.CleanBuildCache
        });
        BuildSummary summary = report.summary;
        Result result = new Result
        {
            result = summary.result.ToString(),
            unityVersion = Application.unityVersion,
            outputPath = output,
            sourceProject = project,
            sceneSource = "Saved project files; unsaved original Editor scene preserved separately",
            scenes = scenes,
            startedUtc = started,
            endedUtc = DateTime.UtcNow.ToString("O"),
            durationSeconds = summary.totalTime.TotalSeconds,
            sizeBytes = summary.totalSize,
            errors = summary.totalErrors,
            warnings = summary.totalWarnings,
            messages = report.steps.SelectMany(step => step.messages)
                .Where(message => message.type == LogType.Error || message.type == LogType.Exception || message.type == LogType.Warning)
                .Select(message => message.type + ": " + message.content).ToArray()
        };
        File.WriteAllText(Path.Combine(project, "measurement-build-result.json"), JsonUtility.ToJson(result, true));
        Debug.Log("VFX_MEASUREMENT_BUILD_RESULT: " + result.result);
        EditorApplication.Exit(summary.result == BuildResult.Succeeded ? 0 : 1);
    }
}
