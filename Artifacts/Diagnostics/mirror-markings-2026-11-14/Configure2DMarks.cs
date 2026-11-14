using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEditor;
using UnityEngine;

public static class Configure2DMarks
{
    private const string ArtFolder = "Assets/06.UI/Puzzle/Chapter1/EP3.001/";
    private const string PopupFolder = "Assets/04.Prefabs/UI/Popup/Puzzle/";

    public static object Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            throw new InvalidOperationException("Preserve user Play sessions.");
        }
        Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(ArtFolder + "MirrorMarkingBackground.shader");
        if (shader == null || ShaderUtil.ShaderHasError(shader))
        {
            throw new InvalidOperationException("Marking background shader must compile.");
        }
        MirrorMarkingLayout2D layout = AssetDatabase.LoadAssetAtPath<MirrorMarkingLayout2D>(ArtFolder + "MirrorMarkingLayout2D.asset");
        if (layout == null)
        {
            layout = ScriptableObject.CreateInstance<MirrorMarkingLayout2D>();
            AssetDatabase.CreateAsset(layout, ArtFolder + "MirrorMarkingLayout2D.asset");
        }
        Material material = AssetDatabase.LoadAssetAtPath<Material>(ArtFolder + "MirrorMarkingBackground.mat");
        if (material == null)
        {
            material = new Material(shader) { name = "MirrorMarkingBackground" };
            layout.ApplyTo(material);
            AssetDatabase.CreateAsset(material, ArtFolder + "MirrorMarkingBackground.mat");
        }

        string[] paths = { PopupFolder + "MirrorCleaningPuzzlePopup.prefab", PopupFolder + "MirrorPuzzlePopup.prefab" };
        foreach (string path in paths)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                UnityEngine.UI.Image background;
                if (root.GetComponent<MirrorCleaningPuzzlePopup>() != null)
                {
                    background = root.GetComponentsInChildren<UnityEngine.UI.Image>(true).Single(image => image.name == "Background" && image.sprite != null && image.sprite.texture.name == "CH01_BG_Mirror_01");
                    MirrorCompletionHighlight highlight = root.GetComponentInChildren<MirrorCompletionHighlight>(true);
                    SerializedObject effect = new SerializedObject(highlight);
                    effect.FindProperty("markingLayout").objectReferenceValue = layout;
                    effect.ApplyModifiedPropertiesWithoutUndo();
                }
                else
                {
                    SerializedObject popup = new SerializedObject(root.GetComponent<MirrorPuzzlePopup>());
                    background = (UnityEngine.UI.Image)popup.FindProperty("cleaningTransitionOverlay").objectReferenceValue;
                }
                background.material = material;
                MirrorMarkingBackground component = background.GetComponent<MirrorMarkingBackground>();
                if (component == null)
                {
                    component = background.gameObject.AddComponent<MirrorMarkingBackground>();
                }
                SerializedObject data = new SerializedObject(component);
                data.FindProperty("targetImage").objectReferenceValue = background;
                data.FindProperty("layout").objectReferenceValue = layout;
                data.FindProperty("backgroundMaterial").objectReferenceValue = material;
                data.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
        AssetDatabase.SaveAssets();
        object report = new
        {
            layout = AssetDatabase.GetAssetPath(layout),
            material = AssetDatabase.GetAssetPath(material),
            backgroundShaderError = ShaderUtil.ShaderHasError(shader),
            completionShaderError = ShaderUtil.ShaderHasError(AssetDatabase.LoadAssetAtPath<Shader>(ArtFolder + "MirrorCompletionShimmer.shader")),
            popups = paths.Select(path => new
            {
                path,
                imageMaterial = AssetDatabase.GetAssetPath(AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponentInChildren<MirrorMarkingBackground>(true).GetComponent<UnityEngine.UI.Image>().material),
                layoutLinked = AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponentInChildren<MirrorMarkingBackground>(true).Layout == layout
            }).ToArray()
        };
        File.WriteAllText("Artifacts/Diagnostics/mirror-markings-2026-11-14/2d-applied.json", JsonConvert.SerializeObject(report, Formatting.Indented));
        return report;
    }
}
