using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class ChapterSoftToonSetup
{
    public const string ScenePath = "Assets/00.Scenes/Chap_01.unity";
    public const string ShaderPath = "Assets/02.Art/Common/Shaders/SoftToon.shadergraph";
    public const string MaterialFolder = "Assets/02.Art/Chapter01/Materials/SoftToon";
    public const string MappingPath = "Assets/01.Scripts/Editor/LookDev/ChapterOneSoftToonMap.asset";

    [MenuItem("ToYourMemory/Look Dev/Open Soft Toon Graph", false, 221)]
    public static void OpenGraph()
    {
        Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
        if (shader != null) { AssetDatabase.OpenAsset(shader); }
    }

    [MenuItem("ToYourMemory/Look Dev/Chapter 1/Apply Soft Toon", false, 230)]
    public static void ApplyFromMenu()
    {
        if (OpenChapter()) { Debug.Log(Apply()); }
    }

    [MenuItem("ToYourMemory/Look Dev/Chapter 1/Restore Original Materials", false, 231)]
    public static void RestoreFromMenu()
    {
        if (OpenChapter()) { Debug.Log(Restore()); }
    }

    public static string Apply()
    {
        Scene scene = RequireChapter();
        Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
        if (shader == null || ShaderUtil.ShaderHasError(shader)) { throw new InvalidOperationException("Soft Toon shader has errors."); }
        EnsureFolder(MaterialFolder);
        EnsureFolder("Assets/01.Scripts/Editor/LookDev");
        SoftToonMaterialMap mapping = AssetDatabase.LoadAssetAtPath<SoftToonMaterialMap>(MappingPath);
        if (mapping == null)
        {
            mapping = ScriptableObject.CreateInstance<SoftToonMaterialMap>();
            mapping.scenePath = ScenePath;
            AssetDatabase.CreateAsset(mapping, MappingPath);
        }
        Dictionary<Material, Material> converted = new Dictionary<Material, Material>();
        int slots = 0;
        int skipped = 0;
        foreach (Renderer renderer in WorldRenderers(scene))
        {
            string id = GlobalObjectId.GetGlobalObjectIdSlow(renderer).ToString();
            SoftToonMaterialMap.RendererEntry entry = mapping.renderers.FirstOrDefault(item => item.globalObjectId == id);
            Material[] current = renderer.sharedMaterials;
            Material[] originals = entry != null ? entry.originalMaterials : current;
            Material[] materials = (Material[])current.Clone();
            bool changed = false;
            for (int i = 0; i < originals.Length && i < materials.Length; i++)
            {
                Material source = originals[i];
                if (!SoftToonMaterialConverter.CanConvert(source, out string reason)) { skipped++; continue; }
                // Preserve a slot changed deliberately after the last application.
                if (entry != null && current[i] != originals[i] &&
                    (i >= entry.toonMaterials.Length || current[i] != entry.toonMaterials[i])) { continue; }
                if (!converted.TryGetValue(source, out Material toon))
                {
                    AssetDatabase.TryGetGUIDAndLocalFileIdentifier(source, out string guid, out long fileId);
                    string path = MaterialFolder + "/Toon_" + guid + "_" + fileId + ".mat";
                    toon = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (toon == null)
                    {
                        toon = SoftToonMaterialConverter.Create(source, shader);
                        if (string.IsNullOrWhiteSpace(source.name)) { toon.name = System.IO.Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(source)) + " Soft Toon"; }
                        AssetDatabase.CreateAsset(toon, path);
                        AssetDatabase.SaveAssetIfDirty(toon);
                    }
                    converted.Add(source, toon);
                }
                materials[i] = toon;
                slots++;
                changed |= current[i] != toon;
            }
            if (!changed) { continue; }
            if (entry == null)
            {
                entry = new SoftToonMaterialMap.RendererEntry
                {
                    globalObjectId = id,
                    hierarchyPath = AnimationUtility.CalculateTransformPath(renderer.transform, null),
                    originalMaterials = originals,
                    toonMaterials = materials
                };
                mapping.renderers.Add(entry);
            }
            Undo.RecordObject(renderer, "Apply Chapter Soft Toon");
            renderer.sharedMaterials = materials;
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
        }
        EditorUtility.SetDirty(mapping);
        AssetDatabase.SaveAssetIfDirty(mapping);
        if (!EditorSceneManager.SaveScene(scene, ScenePath)) { throw new InvalidOperationException("Could not save the chapter."); }
        return $"Soft Toon applied: renderers={mapping.renderers.Count}, slots={slots}, materials={converted.Count}, excludedSlots={skipped}. Original material mapping: {MappingPath}";
    }

    public static string Restore()
    {
        Scene scene = RequireChapter();
        SoftToonMaterialMap mapping = AssetDatabase.LoadAssetAtPath<SoftToonMaterialMap>(MappingPath);
        if (mapping == null) { return "No original material mapping exists."; }
        int restored = 0;
        foreach (SoftToonMaterialMap.RendererEntry entry in mapping.renderers)
        {
            if (!GlobalObjectId.TryParse(entry.globalObjectId, out GlobalObjectId id)) { continue; }
            Renderer renderer = GlobalObjectId.GlobalObjectIdentifierToObjectSlow(id) as Renderer;
            if (renderer == null || renderer.gameObject.scene != scene) { continue; }
            Material[] current = renderer.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < current.Length && i < entry.originalMaterials.Length; i++)
            {
                if (i < entry.toonMaterials.Length && current[i] == entry.toonMaterials[i])
                {
                    current[i] = entry.originalMaterials[i];
                    changed = true;
                    restored++;
                }
            }
            if (!changed) { continue; }
            Undo.RecordObject(renderer, "Restore Chapter Materials");
            renderer.sharedMaterials = current;
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
        }
        if (!EditorSceneManager.SaveScene(scene, ScenePath)) { throw new InvalidOperationException("Could not save the chapter."); }
        return $"Restored {restored} material slots. Other renderer changes were preserved.";
    }

    public static IEnumerable<Renderer> WorldRenderers(Scene scene)
    {
        return scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Renderer>(true))
            .Where(renderer => (renderer is MeshRenderer || renderer is SkinnedMeshRenderer) && renderer.GetComponentInParent<Canvas>() == null);
    }

    private static bool OpenChapter()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("Exit Play Mode before changing chapter materials."); return false; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) { return false; }
        if (SceneManager.GetActiveScene().path != ScenePath) { EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single); }
        return true;
    }

    private static Scene RequireChapter()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (EditorApplication.isPlaying || scene.path != ScenePath) { throw new InvalidOperationException("Open Chapter 1 in Edit Mode first."); }
        return scene;
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) { return; }
        string parent = path.Substring(0, path.LastIndexOf('/'));
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, path.Substring(path.LastIndexOf('/') + 1));
    }
}
