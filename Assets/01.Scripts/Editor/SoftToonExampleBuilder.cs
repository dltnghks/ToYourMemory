using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

public static class SoftToonExampleBuilder
{
    public const string ScenePath = "Assets/00.Scenes/Examples/SoftToonComparison.unity";
    public const string MaterialFolder = "Assets/02.Art/Common/Materials/SoftToonExample";
    public const string ShaderPath = "Assets/02.Art/Common/Shaders/SoftToon.shadergraph";

    [MenuItem("ToYourMemory/Look Dev/Open Soft Toon Graph", false, 221)]
    public static void OpenGraph()
    {
        Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
        if (shader != null) { AssetDatabase.OpenAsset(shader); }
    }
    private const string MapPath = "Assets/04.Prefabs/Chapter01/CH01_Map.prefab";

    [MenuItem("ToYourMemory/Look Dev/Soft Toon Comparison", false, 221)]
    public static void Open()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) { return; }
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null) { Build(); }
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
    }

    public static string Build()
    {
        EnsureFolder("Assets/00.Scenes/Examples");
        EnsureFolder(MaterialFolder);
        Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
        if (shader == null || ShaderUtil.ShaderHasError(shader))
        {
            throw new InvalidOperationException("Soft Toon shader did not compile.");
        }
        Scene previous = SceneManager.GetActiveScene();
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        SceneManager.SetActiveScene(scene);
        Dictionary<Material, Material> converted = new Dictionary<Material, Material>();
        try
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.28f, 0.31f, 0.38f);
            RenderSettings.skybox = null;
            RenderSettings.fog = false;
            RenderSettings.reflectionIntensity = 0.25f;
            GameObject map = AssetDatabase.LoadAssetAtPath<GameObject>(MapPath);
            string[] paths = { "Props/Room_01_0528/Desk", "Props/RockingHorse/Visual", "Props/DinosaurToy/Visual" };
            for (int side = 0; side < 2; side++)
            {
                bool toon = side == 1;
                GameObject group = new GameObject(toon ? "SoftToon" : "Original");
                group.transform.position = new Vector3(toon ? 2.15f : -2.15f, 0f, 0f);
                Vector3[] positions = { new Vector3(0.1f, 0f, 0.65f), new Vector3(-0.65f, 0f, -0.4f), new Vector3(0.7f, 0f, -0.65f) };
                float[] heights = { 0.95f, 0.8f, 0.65f };
                for (int i = 0; i < paths.Length; i++)
                {
                    Transform source = map.transform.Find(paths[i]);
                    if (source == null) { throw new InvalidOperationException("Missing sample source: " + paths[i]); }
                    GameObject sample = CopyVisuals(source, group.transform, toon, shader, converted, i);
                    sample.name = new[] { "Desk", "RockingHorse", "DinosaurToy" }[i];
                    FitToFloor(sample, heights[i], positions[i]);
                }
                Material sphereOriginal = GetOrCreateLitMaterial("ReferenceSphere", new Color(0.66f, 0.73f, 0.82f));
                GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                sphere.name = "LightingBandsReference";
                sphere.transform.SetParent(group.transform, false);
                sphere.transform.localPosition = new Vector3(-1.25f, 1.3f, 0.7f);
                sphere.transform.localScale = Vector3.one * 0.65f;
                UnityEngine.Object.DestroyImmediate(sphere.GetComponent<Collider>());
                sphere.GetComponent<Renderer>().sharedMaterial = toon ? ConvertMaterial(sphereOriginal, shader, converted, "ReferenceSphere") : sphereOriginal;
                AddLabel(group.transform, toon ? "SOFT TOON" : "ORIGINAL", new Vector3(0f, 2.05f, 0.45f));

                Light point = new GameObject("WarmLocalLight").AddComponent<Light>();
                point.transform.SetParent(group.transform, false);
                point.transform.localPosition = new Vector3(0f, 1.5f, -1.2f);
                point.type = LightType.Point;
                point.color = new Color(1f, 0.73f, 0.45f);
                point.intensity = 2.8f;
                point.range = 2.8f;
                point.shadows = LightShadows.Soft;
                point.gameObject.AddComponent<UniversalAdditionalLightData>();
            }

            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "NeutralFloor";
            floor.transform.localScale = new Vector3(1.3f, 1f, 0.65f);
            UnityEngine.Object.DestroyImmediate(floor.GetComponent<Collider>());
            floor.GetComponent<Renderer>().sharedMaterial = GetOrCreateLitMaterial("Floor", new Color(0.34f, 0.37f, 0.43f));

            Light key = new GameObject("DirectionalKey").AddComponent<Light>();
            key.type = LightType.Directional;
            key.transform.rotation = Quaternion.Euler(48f, -28f, 0f);
            key.color = new Color(0.9f, 0.94f, 1f);
            key.intensity = 1.05f;
            key.shadows = LightShadows.Soft;
            key.shadowBias = 0.025f;
            key.shadowNormalBias = 0.2f;
            key.gameObject.AddComponent<UniversalAdditionalLightData>();
            RenderSettings.sun = key;

            Camera camera = new GameObject("ComparisonCamera").AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.transform.position = new Vector3(0f, 3.15f, -8.5f);
            camera.transform.LookAt(new Vector3(0f, 0.7f, 0f));
            camera.orthographic = true;
            camera.orthographicSize = 2.35f;
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 35f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.075f, 0.09f, 0.13f);
            camera.gameObject.AddComponent<AudioListener>();
            UniversalAdditionalCameraData cameraData = camera.gameObject.AddComponent<UniversalAdditionalCameraData>();
            cameraData.renderPostProcessing = true;
            cameraData.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            cameraData.requiresDepthOption = CameraOverrideOption.On;
            Volume volume = new GameObject("NeutralTonemapping").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = GetOrCreateProfile();

            GameManager game = new GameObject("ExampleGameState").AddComponent<GameManager>();
            SerializedObject gameData = new SerializedObject(game);
            gameData.FindProperty("initialState").enumValueIndex = (int)GameState.Playing;
            gameData.FindProperty("loadTitleOnStart").boolValue = false;
            gameData.ApplyModifiedPropertiesWithoutUndo();
            if (!EditorSceneManager.SaveScene(scene, ScenePath)) { throw new InvalidOperationException("Could not save the comparison scene."); }
        }
        finally
        {
            SceneManager.SetActiveScene(previous);
            EditorSceneManager.CloseScene(scene, true);
        }
        return $"Created {ScenePath}; convertedMaterials={converted.Count}; sourceScenePreserved={previous.path}";
    }

    private static GameObject CopyVisuals(Transform source, Transform parent, bool toon, Shader shader,
        Dictionary<Material, Material> converted, int index)
    {
        GameObject result = new GameObject(source.name);
        result.transform.SetParent(parent, false);
        result.transform.localPosition = source.localPosition;
        result.transform.localRotation = source.localRotation;
        result.transform.localScale = source.localScale;
        MeshFilter sourceMesh = source.GetComponent<MeshFilter>();
        MeshRenderer sourceRenderer = source.GetComponent<MeshRenderer>();
        if (sourceMesh != null && sourceRenderer != null && sourceRenderer.enabled)
        {
            result.AddComponent<MeshFilter>().sharedMesh = sourceMesh.sharedMesh;
            MeshRenderer renderer = result.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = sourceRenderer.sharedMaterials.Select((material, slot) =>
                toon && material != null ? ConvertMaterial(material, shader, converted, $"Prop{index}_{slot}") : material).ToArray();
        }
        foreach (Transform child in source) { CopyVisuals(child, result.transform, toon, shader, converted, index); }
        return result;
    }

    private static void FitToFloor(GameObject sample, float height, Vector3 position)
    {
        sample.transform.localPosition = Vector3.zero;
        Bounds bounds = GetBounds(sample);
        sample.transform.localScale *= height / Mathf.Max(0.001f, bounds.size.y);
        bounds = GetBounds(sample);
        sample.transform.position += sample.transform.parent.TransformPoint(position) -
            new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
    }

    private static Bounds GetBounds(GameObject target)
    {
        Renderer[] renderers = target.GetComponentsInChildren<Renderer>();
        Bounds bounds = renderers[0].bounds;
        foreach (Renderer renderer in renderers) { bounds.Encapsulate(renderer.bounds); }
        return bounds;
    }

    private static Material ConvertMaterial(Material source, Shader shader, Dictionary<Material, Material> converted, string label)
    {
        if (converted.TryGetValue(source, out Material cached)) { return cached; }
        string name = string.IsNullOrWhiteSpace(source.name) ? label : source.name;
        string path = MaterialFolder + "/" + label + "_" + name.Replace('/', '_') + "_Toon.mat";
        Material result = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (result == null)
        {
            result = SoftToonMaterialConverter.Create(source, shader);
            result.name = name + " Soft Toon";
            AssetDatabase.CreateAsset(result, path);
            AssetDatabase.SaveAssetIfDirty(result);
        }
        converted.Add(source, result);
        return result;
    }

    private static Material GetOrCreateLitMaterial(string name, Color color)
    {
        string path = MaterialFolder + "/" + name + "_Original.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", 0.15f);
            AssetDatabase.CreateAsset(material, path);
            AssetDatabase.SaveAssetIfDirty(material);
        }
        return material;
    }

    private static VolumeProfile GetOrCreateProfile()
    {
        string path = MaterialFolder + "/ComparisonVolume.asset";
        VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
        if (profile == null)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
            Tonemapping tonemapping = profile.Add<Tonemapping>();
            tonemapping.mode.Override(TonemappingMode.Neutral);
            AssetDatabase.AddObjectToAsset(tonemapping, profile);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssetIfDirty(profile);
        }
        return profile;
    }

    private static void AddLabel(Transform parent, string label, Vector3 position)
    {
        TextMesh text = new GameObject(label).AddComponent<TextMesh>();
        text.transform.SetParent(parent, false);
        text.transform.localPosition = position;
        text.transform.rotation = Quaternion.Euler(16f, 0f, 0f);
        text.text = label;
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.GetComponent<Renderer>().sharedMaterial = text.font.material;
        text.anchor = TextAnchor.MiddleCenter;
        text.alignment = TextAlignment.Center;
        text.fontSize = 64;
        text.characterSize = 0.045f;
        text.color = new Color(0.9f, 0.92f, 0.98f);
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) { return; }
        string parent = path.Substring(0, path.LastIndexOf('/'));
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, path.Substring(path.LastIndexOf('/') + 1));
    }
}
