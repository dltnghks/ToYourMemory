using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEditor;
using UnityEngine;

public static class ConfigureMirrorProjection
{
    private const string PopupPath = "Assets/04.Prefabs/UI/Popup/Puzzle/MirrorPuzzlePopup.prefab";
    private const string CleaningPath = "Assets/04.Prefabs/UI/Popup/Puzzle/MirrorCleaningPuzzlePopup.prefab";

    public static object Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            throw new InvalidOperationException("Preserve user Play.");
        }
        GameObject popup = PrefabUtility.LoadPrefabContents(PopupPath);
        try
        {
            SerializedObject data = new SerializedObject(popup.GetComponent<MirrorPuzzlePopup>());
            Transform pivot = (Transform)data.FindProperty("mirrorPivot").objectReferenceValue;
            pivot.localRotation = Quaternion.identity;
            Camera viewer = (Camera)data.FindProperty("stageCamera").objectReferenceValue;
            Renderer frame = (Renderer)data.FindProperty("frameRenderer").objectReferenceValue;
            if (!MirrorArtworkProjection.AlignCamera(viewer, frame))
            {
                throw new InvalidOperationException("Artwork frame alignment failed.");
            }
            data.FindProperty("initialYaw").floatValue = 0f;
            data.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(popup, PopupPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(popup);
        }
        MirrorPuzzlePopup source = AssetDatabase.LoadAssetAtPath<GameObject>(PopupPath).GetComponent<MirrorPuzzlePopup>();
        MirrorMarkingLayout2D cache = AssetDatabase.LoadAssetAtPath<MirrorMarkingLayout2D>(MirrorPuzzlePreview.Layout2DPath);
        if (!source.ProjectMarkingsTo(cache))
        {
            throw new InvalidOperationException("3D authored markings could not project.");
        }
        EditorUtility.SetDirty(cache);
        foreach (string path in new[] { CleaningPath, PopupPath })
        {
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                foreach (MirrorMarkingBackground background in root.GetComponentsInChildren<MirrorMarkingBackground>(true))
                {
                    SerializedObject data = new SerializedObject(background);
                    data.FindProperty("sourcePopup").objectReferenceValue = source;
                    data.ApplyModifiedPropertiesWithoutUndo();
                }
                foreach (MirrorCompletionHighlight effect in root.GetComponentsInChildren<MirrorCompletionHighlight>(true))
                {
                    SerializedObject data = new SerializedObject(effect);
                    data.FindProperty("sourcePopup").objectReferenceValue = source;
                    data.ApplyModifiedPropertiesWithoutUndo();
                }
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
        Material backgroundMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/06.UI/Puzzle/Chapter1/EP3.001/MirrorMarkingBackground.mat");
        cache.ApplyTo(backgroundMaterial);
        EditorUtility.SetDirty(backgroundMaterial);
        AssetDatabase.SaveAssets();
        SerializedObject final = new SerializedObject(AssetDatabase.LoadAssetAtPath<GameObject>(PopupPath).GetComponent<MirrorPuzzlePopup>());
        Camera camera = (Camera)final.FindProperty("stageCamera").objectReferenceValue;
        object report = new
        {
            cameraPosition = camera.transform.localPosition.ToString("F5"),
            orthoSize = camera.orthographicSize,
            lineMappingX = cache.LineMappingX.ToString("F5"),
            lineMappingY = cache.LineMappingY.ToString("F5"),
            dotMappingX = cache.DotMappingX.ToString("F5"),
            dotMappingY = cache.DotMappingY.ToString("F5"),
            sourceLinked = new[] { CleaningPath, PopupPath }.All(path => AssetDatabase.LoadAssetAtPath<GameObject>(path)
                .GetComponentsInChildren<MirrorMarkingBackground>(true).All(component => new SerializedObject(component).FindProperty("sourcePopup").objectReferenceValue != null))
        };
        File.WriteAllText("Artifacts/Diagnostics/mirror-projection-2026-11-14/applied.json", JsonConvert.SerializeObject(report, Formatting.Indented));
        return report;
    }
}
