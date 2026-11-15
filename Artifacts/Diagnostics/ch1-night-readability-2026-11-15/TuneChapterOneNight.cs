using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

public static class TuneChapterOneNight
{
    private const string Output = "Artifacts/Diagnostics/ch1-night-readability-2026-11-15/";
    private const string ScenePath = "Assets/00.Scenes/Chap_01.unity";
    private const string ProfilePath = "Assets/00.Scenes/Chap_01/Global Volume Profile.asset";
    private const string MapPath = "Assets/04.Prefabs/Chapter01/CH01_Map.prefab";
    private const string VisualsPath = "Assets/04.Prefabs/Chapter01/CH1MapVisuals.prefab";
    private static readonly Color Ambient = new Color(0.38f, 0.35f, 0.32f, 1f);
    private static readonly string[] LightPaths = { "Lighting/Main_Light_01", "Lighting/Main_Light_02", "Lighting/Desk_Light (1)" };
    private static readonly float[] Intensities = { 0.18f, 0.14f, 0.23f };
    private static readonly Vector3[] Positions = { new Vector3(-1.476f, 0.757f, -0.923f), new Vector3(1.8f, 1.1f, -0.9f), new Vector3(1.8f, 1.1f, 1f) };
    private static readonly Vector3[] Targets = { new Vector3(2.9f, 0.9f, 0.6f), new Vector3(-0.25f, 0.85f, 1.6f), new Vector3(-0.6f, 1f, -1.65f) };

    public static async Task<object> Preview()
    {
        RequireScene();
        Directory.CreateDirectory(Output);
        Directory.CreateDirectory("Temp/ChapterOneNightReadability");
        foreach (string path in new[] { ScenePath, ProfilePath, MapPath, VisualsPath }) { File.Copy(path, "Temp/ChapterOneNightReadability/" + Path.GetFileName(path), true); }
        Volume volume = SceneObjects<Volume>().Single(v => v.isGlobal && AssetDatabase.GetAssetPath(v.sharedProfile) == ProfilePath);
        VolumeProfile original = volume.sharedProfile;
        VolumeProfile candidate = ScriptableObject.CreateInstance<VolumeProfile>();
        candidate.hideFlags = HideFlags.HideAndDontSave;
        foreach (VolumeComponent component in original.components)
        {
            VolumeComponent copy = UnityEngine.Object.Instantiate(component);
            copy.hideFlags = HideFlags.HideAndDontSave;
            candidate.components.Add(copy);
        }
        Color ambient = RenderSettings.ambientLight;
        GameObject map = SceneManager.GetActiveScene().GetRootGameObjects().Single(root => root.name == "CH01_Map");
        Light[] lights = LightPaths.Select(path => map.transform.Find(path).GetComponent<Light>()).ToArray();
        float[] intensities = lights.Select(light => light.intensity).ToArray();
        Color[] colors = lights.Select(light => light.color).ToArray();
        try
        {
            CaptureViews("before");
            ConfigureProfile(candidate);
            volume.sharedProfile = candidate;
            RenderSettings.ambientLight = Ambient;
            for (int i = 0; i < lights.Length; i++) { ConfigureLight(lights[i], i); }
            await Task.Delay(300);
            CaptureViews("candidate");
            return new { scene = ScenePath, originalProfile = ProfilePath, candidateProfile = "Memory-only deep copy", saved = false };
        }
        finally
        {
            volume.sharedProfile = original;
            RenderSettings.ambientLight = ambient;
            for (int i = 0; i < lights.Length; i++) { lights[i].intensity = intensities[i]; lights[i].color = colors[i]; }
            foreach (VolumeComponent component in candidate.components) { UnityEngine.Object.DestroyImmediate(component); }
            UnityEngine.Object.DestroyImmediate(candidate);
        }
    }

    public static async Task<object> Apply()
    {
        RequireScene();
        VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
        ConfigureProfile(profile);
        foreach (VolumeComponent component in profile.components)
        {
            if (!AssetDatabase.Contains(component)) { component.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy; AssetDatabase.AddObjectToAsset(component, profile); }
            EditorUtility.SetDirty(component);
            AssetDatabase.SaveAssetIfDirty(component);
        }
        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssetIfDirty(profile);
        foreach (string path in new[] { MapPath, VisualsPath })
        {
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                for (int i = 0; i < LightPaths.Length; i++)
                {
                    Light light = root.transform.Find(LightPaths[i]).GetComponent<Light>();
                    ConfigureLight(light, i);
                }
                PrefabUtility.SaveAsPrefabAsset(root, path, out bool success);
                if (!success) { throw new InvalidOperationException("Could not save " + path); }
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
        RenderSettings.ambientLight = Ambient;
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        if (!EditorSceneManager.SaveScene(SceneManager.GetActiveScene())) { throw new InvalidOperationException("Could not save CH1 scene."); }
        await Task.Delay(300);
        CaptureViews("after");
        object report = new { ambient = RenderSettings.ambientLight.ToString("F3"), skybox = RenderSettings.skybox.name, profile = ProfilePath, vignette = 0.23f, bloomThreshold = 0.8f, bloomIntensity = 0.35f, midtonesOffset = 0.2f, lightPaths = LightPaths, intensities = Intensities, sceneDirty = SceneManager.GetActiveScene().isDirty };
        File.WriteAllText(Output + "applied.json", JsonConvert.SerializeObject(report, Formatting.Indented));
        return report;
    }

    private static void ConfigureLight(Light light, int index)
    {
        light.intensity = Intensities[index];
        if (index == 1) { light.color = new Color(0.64f, 0.76f, 1f, 1f); }
    }

    public static object RestoreSavedCameraOverrides()
    {
        RequireScene();
        Transform playerCamera = SceneObjects<Transform>().Single(t => t.name == "PlayerCamera");
        Transform followCamera = SceneObjects<Transform>().Single(t => t.name == "PlayerFollowCamera");
        playerCamera.localPosition = new Vector3(1.5455022f, 3.4000826f, -1.6763916f);
        playerCamera.localRotation = new Quaternion(0f, 1f, 0f, 0f);
        followCamera.localPosition = new Vector3(-0.029495895f, 0.45191336f, -0.009701252f);
        PrefabUtility.RecordPrefabInstancePropertyModifications(playerCamera);
        PrefabUtility.RecordPrefabInstancePropertyModifications(followCamera);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        return new { saved = EditorSceneManager.SaveScene(SceneManager.GetActiveScene()), purpose = "Preserve on-disk camera overrides that Cinemachine preview updates in Edit Mode" };
    }

    private static void ConfigureProfile(VolumeProfile profile)
    {
        if (!profile.TryGet(out ColorAdjustments color) || !profile.TryGet(out Vignette vignette) || !profile.TryGet(out Bloom bloom)) { throw new InvalidOperationException("Existing CH1 volume overrides required."); }
        color.contrast.Override(5f);
        color.colorFilter.Override(new Color(0.7850908f, 0.7502314f, 0.9245283f, 1f));
        vignette.intensity.Override(0.23f);
        bloom.threshold.Override(0.8f);
        bloom.intensity.Override(0.35f);
        if (!profile.TryGet(out ShadowsMidtonesHighlights midtones)) { midtones = profile.Add<ShadowsMidtonesHighlights>(); }
        midtones.midtones.Override(new Vector4(1f, 1f, 1f, 0.2f));
        midtones.shadowsStart.Override(0f);
        midtones.shadowsEnd.Override(0.12f);
        midtones.highlightsStart.Override(0.6f);
        midtones.highlightsEnd.Override(1f);
    }

    public static object CaptureViews(string label)
    {
        bool asyncCompilation = ShaderUtil.allowAsyncCompilation;
        Camera source = SceneObjects<Camera>().First(camera => camera.name == "PlayerCamera");
        GameObject cameraObject = new GameObject("CH1 Lighting Comparison Camera") { hideFlags = HideFlags.HideAndDontSave };
        Camera camera = cameraObject.AddComponent<Camera>();
        EditorUtility.CopySerialized(source, camera);
        UniversalAdditionalCameraData cameraData = cameraObject.AddComponent<UniversalAdditionalCameraData>();
        EditorUtility.CopySerialized(source.GetUniversalAdditionalCameraData(), cameraData);
        camera.enabled = false;
        camera.scene = SceneManager.GetActiveScene();
        camera.fieldOfView = 60f;
        RenderTexture target = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
        target.Create();
        camera.targetTexture = target;
        List<object> metrics = new List<object>();
        try
        {
            ShaderUtil.allowAsyncCompilation = false;
            for (int i = 0; i < Positions.Length; i++)
            {
                camera.transform.position = Positions[i];
                camera.transform.LookAt(Targets[i]);
                camera.Render(); camera.Render();
                RenderTexture previous = RenderTexture.active;
                Texture2D image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
                try
                {
                    RenderTexture.active = target;
                    image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); image.Apply();
                    Color32[] pixels = image.GetPixels32();
                    double mean = pixels.Average(pixel => (0.2126 * pixel.r + 0.7152 * pixel.g + 0.0722 * pixel.b) / 255d);
                    double dark = (double)pixels.Count(pixel => (0.2126 * pixel.r + 0.7152 * pixel.g + 0.0722 * pixel.b) < 12.75) / pixels.Length;
                    File.WriteAllBytes(Output + label + "-" + i + ".png", image.EncodeToPNG());
                    metrics.Add(new { view = i, meanSrgbLuminance = mean, fractionBelow005 = dark });
                }
                finally { RenderTexture.active = previous; UnityEngine.Object.DestroyImmediate(image); }
            }
            File.WriteAllText(Output + label + "-metrics.json", JsonConvert.SerializeObject(metrics, Formatting.Indented));
            return metrics;
        }
        finally
        {
            ShaderUtil.allowAsyncCompilation = asyncCompilation;
            camera.targetTexture = null;
            target.Release();
            UnityEngine.Object.DestroyImmediate(target);
            UnityEngine.Object.DestroyImmediate(cameraObject);
        }
    }

    private static IEnumerable<T> SceneObjects<T>() where T : Component
    {
        return SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true));
    }

    private static void RequireScene()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.GetActiveScene().path != ScenePath || SceneManager.GetActiveScene().isDirty || PrefabStageUtility.GetCurrentPrefabStage() != null) { throw new InvalidOperationException("Open clean CH1 in Edit Mode; preserve user Play and unsaved changes."); }
    }
}
