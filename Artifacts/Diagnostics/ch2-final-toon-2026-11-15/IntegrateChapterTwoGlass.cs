using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public static class IntegrateChapterTwoGlass
{
    private const string Output = "Artifacts/Diagnostics/ch2-final-toon-2026-11-15/";
    private const string MapPath = "Assets/04.Prefabs/Chapter02/CH02_Map.prefab";
    private const string SourcePath = "Assets/02.Art/Chapter02/Materials/M_Glass_Translucent.mat";
    private const string ToonPath = "Assets/02.Art/Chapter02/Materials/SoftToon/Toon_19410240bc69b4f48a11f864ff7e5440_2100000.mat";
    private static readonly long[] TargetIds = { 1899457541885886251L, 2350258701473123805L, 7716772715416263330L };

    public static object Apply()
    {
        RequireCleanEditor();
        Directory.CreateDirectory(Output);
        string backup = "Temp/ChapterTwoFinalToon/";
        Directory.CreateDirectory(backup);
        if (!File.Exists(backup + "CH02_Map.before.prefab")) { File.Copy(MapPath, backup + "CH02_Map.before.prefab"); }
        if (!File.Exists(backup + "Chap_02.before.unity")) { File.Copy(ChapterSoftToonSetup.ChapterTwoScenePath, backup + "Chap_02.before.unity"); }
        Material source = AssetDatabase.LoadAssetAtPath<Material>(SourcePath);
        Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(ChapterSoftToonSetup.ShaderPath);
        if (source == null || shader == null || ShaderUtil.ShaderHasError(shader)) { throw new InvalidOperationException("Valid source and shader required."); }
        Material toon = AssetDatabase.LoadAssetAtPath<Material>(ToonPath);
        if (toon == null)
        {
            toon = SoftToonMaterialConverter.Create(source, shader);
            AssetDatabase.CreateAsset(toon, ToonPath);
        }
        else if (toon.shader != shader || toon.GetTexture("_BaseMap") != source.GetTexture("_BaseMap") || toon.GetFloat("_Surface") != 1f)
        {
            throw new InvalidOperationException("Preserve an unrelated material at the expected path.");
        }
        // This specific imported glass is explicitly requested. The general converter still excludes transparency.
        toon.name = source.name + " Soft Toon";
        toon.SetFloat("_Surface", 1f);
        toon.SetFloat("_Blend", 0f);
        toon.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        toon.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        toon.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        toon.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        toon.SetFloat("_ZWrite", 0f);
        toon.SetFloat("_AlphaClip", 0f);
        toon.SetFloat("_AlphaToMask", 0f);
        toon.SetFloat("_CastShadows", 0f);
        toon.SetOverrideTag("RenderType", "Transparent");
        toon.renderQueue = source.renderQueue;
        toon.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        toon.DisableKeyword("_ALPHATEST_ON");
        toon.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        toon.DisableKeyword("_ALPHAMODULATE_ON");
        foreach (string pass in new[] { "DepthOnly", "DepthNormals", "DepthNormalsOnly", "ShadowCaster" }) { toon.SetShaderPassEnabled(pass, false); }
        EditorUtility.SetDirty(toon);
        AssetDatabase.SaveAssetIfDirty(toon);

        GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(MapPath);
        HashSet<string> targetPaths = new HashSet<string>(asset.GetComponentsInChildren<Renderer>(true).Where(renderer => TargetIds.Contains(LocalId(renderer))).Select(renderer => AnimationUtility.CalculateTransformPath(renderer.transform, asset.transform)));
        if (targetPaths.Count != 3) { throw new InvalidOperationException("Expected exactly three source renderer IDs."); }
        GameObject root = PrefabUtility.LoadPrefabContents(MapPath);
        try
        {
            Renderer[] targets = root.GetComponentsInChildren<Renderer>(true).Where(renderer => targetPaths.Contains(AnimationUtility.CalculateTransformPath(renderer.transform, root.transform))).ToArray();
            if (targets.Length != 3) { throw new InvalidOperationException("Expected exactly three imported glass renderers."); }
            object[] changes = targets.Select(renderer => new { id = LocalId(renderer), path = AnimationUtility.CalculateTransformPath(renderer.transform, root.transform), before = AssetDatabase.GetAssetPath(renderer.sharedMaterial), after = ToonPath }).ToArray();
            foreach (Renderer renderer in targets)
            {
                if (renderer.sharedMaterials.Length != 1) { throw new InvalidOperationException("Preserve unexpected material slots."); }
                renderer.sharedMaterial = toon;
            }
            PrefabUtility.SaveAsPrefabAsset(root, MapPath, out bool success);
            if (!success) { throw new InvalidOperationException("Prefab save failed."); }
            File.WriteAllText(Output + "applied.json", JsonConvert.SerializeObject(changes, Formatting.Indented));
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        return VerifyPrefab();
    }

    public static object VerifyPrefab()
    {
        GameObject map = AssetDatabase.LoadAssetAtPath<GameObject>(MapPath);
        Material source = AssetDatabase.LoadAssetAtPath<Material>(SourcePath);
        Material toon = AssetDatabase.LoadAssetAtPath<Material>(ToonPath);
        Renderer[] renderers = map.GetComponentsInChildren<Renderer>(true);
        Renderer[] targets = renderers.Where(renderer => TargetIds.Contains(LocalId(renderer))).ToArray();
        bool references = targets.Length == 3 && targets.All(renderer => renderer.sharedMaterial == toon);
        bool texture = toon.GetTexture("_BaseMap") == source.GetTexture("_BaseMap") && toon.GetTextureScale("_BaseMap") == source.GetTextureScale("_BaseMap") && toon.GetTextureOffset("_BaseMap") == source.GetTextureOffset("_BaseMap");
        bool tint = Vector4.Distance(toon.GetColor("_BaseColor"), source.GetColor("_BaseColor")) < 0.00001f;
        bool transparent = toon.GetFloat("_Surface") == 1f && toon.GetFloat("_ZWrite") == 0f && toon.renderQueue == 3000 && toon.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT") && !toon.GetShaderPassEnabled("ShadowCaster");
        bool valid = renderers.All(renderer => renderer.sharedMaterials.All(material => material != null && material.shader != null));
        bool shaderErrors = ShaderUtil.ShaderHasError(toon.shader);
        object report = new
        {
            references, texture, tint, transparent, valid, shaderErrors,
            alpha = toon.GetColor("_BaseColor").a,
            shaders = renderers.SelectMany(renderer => renderer.sharedMaterials).GroupBy(material => material.shader.name).Select(group => new { shader = group.Key, slots = group.Count() }).ToArray(),
            passed = references && texture && tint && transparent && valid && !shaderErrors
        };
        File.WriteAllText(Output + "prefab-validation.json", JsonConvert.SerializeObject(report, Formatting.Indented));
        return report;
    }

    public static object CaptureAndVerifyScene()
    {
        RequireCleanEditor();
        SceneSetup[] original = EditorSceneManager.GetSceneManagerSetup();
        bool asynchronous = ShaderUtil.allowAsyncCompilation;
        Camera camera = null;
        Renderer[] targets = null;
        Material[] originals = null;
        try
        {
            ShaderUtil.allowAsyncCompilation = false;
            Scene scene = EditorSceneManager.OpenScene(ChapterSoftToonSetup.ChapterTwoScenePath, OpenSceneMode.Single);
            GameObject map = scene.GetRootGameObjects().Single(root => root.name == "CH02_Map");
            targets = map.GetComponentsInChildren<Renderer>(true).Where(renderer => TargetIds.Contains(SourceLocalId(renderer))).ToArray();
            Material toon = AssetDatabase.LoadAssetAtPath<Material>(ToonPath);
            bool inherited = targets.Length == 3 && targets.All(renderer => renderer.sharedMaterial == toon);
            originals = targets.Select(renderer => renderer.sharedMaterial).ToArray();
            Bounds bounds = targets[0].bounds;
            foreach (Renderer renderer in targets) { bounds.Encapsulate(renderer.bounds); }
            camera = new GameObject("ChapterTwoGlassVerificationCamera").AddComponent<Camera>();
            camera.transform.position = bounds.center + new Vector3(-2.5f, 0.15f, 0.03f);
            camera.transform.LookAt(bounds.center);
            camera.fieldOfView = 55f;
            camera.nearClipPlane = 0.01f;
            camera.farClipPlane = 100f;
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.enabled = false;
            for (int i = 0; i < targets.Length; i++) { targets[i].sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(SourcePath); }
            Capture(camera, "glass-source-lit.png");
            for (int i = 0; i < targets.Length; i++) { targets[i].sharedMaterial = originals[i]; }
            Capture(camera, "glass-soft-toon.png");
            object result = new
            {
                scene = scene.path,
                inherited,
                targets = targets.Select(renderer => new { id = SourceLocalId(renderer), path = AnimationUtility.CalculateTransformPath(renderer.transform, map.transform), material = AssetDatabase.GetAssetPath(renderer.sharedMaterial) }).ToArray(),
                cameraPosition = camera.transform.position.ToString(),
                shaderErrors = ShaderUtil.ShaderHasError(toon.shader),
                passed = inherited && !ShaderUtil.ShaderHasError(toon.shader)
            };
            File.WriteAllText(Output + "scene-validation.json", JsonConvert.SerializeObject(result, Formatting.Indented));
            return result;
        }
        finally
        {
            if (targets != null && originals != null)
            {
                for (int i = 0; i < targets.Length; i++) { if (targets[i] != null) { targets[i].sharedMaterial = originals[i]; } }
            }
            if (camera != null) { UnityEngine.Object.DestroyImmediate(camera.gameObject); }
            ShaderUtil.allowAsyncCompilation = asynchronous;
            EditorSceneManager.RestoreSceneManagerSetup(original);
        }
    }

    private static void Capture(Camera camera, string name)
    {
        RenderTexture target = RenderTexture.GetTemporary(1280, 960, 24, RenderTextureFormat.ARGB32);
        RenderTexture previous = RenderTexture.active;
        Texture2D image = new Texture2D(1280, 960, TextureFormat.RGB24, false);
        try
        {
            camera.targetTexture = target;
            camera.Render();
            camera.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, 1280, 960), 0, 0);
            image.Apply();
            File.WriteAllBytes(Output + name, image.EncodeToPNG());
        }
        finally
        {
            camera.targetTexture = null;
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            UnityEngine.Object.DestroyImmediate(image);
        }
    }

    private static long LocalId(UnityEngine.Object target)
    {
        AssetDatabase.TryGetGUIDAndLocalFileIdentifier(target, out string guid, out long id);
        return id;
    }

    private static long SourceLocalId(UnityEngine.Object target)
    {
        UnityEngine.Object source = PrefabUtility.GetCorrespondingObjectFromSource(target);
        return source != null ? LocalId(source) : LocalId(target);
    }

    private static void RequireCleanEditor()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || PrefabStageUtility.GetCurrentPrefabStage() != null || Enumerable.Range(0, SceneManager.sceneCount).Any(index => SceneManager.GetSceneAt(index).isDirty))
        {
            throw new InvalidOperationException("Preserve user Play, prefab stage and unsaved scenes.");
        }
    }
}
