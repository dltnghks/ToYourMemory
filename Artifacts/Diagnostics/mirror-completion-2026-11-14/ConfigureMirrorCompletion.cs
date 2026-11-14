using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class ConfigureMirrorCompletion
{
    private const string Folder = "Assets/04.Prefabs/UI/Popup/Puzzle/";
    private const string CleaningPath = Folder + "MirrorCleaningPuzzlePopup.prefab";
    private const string RotationPath = Folder + "MirrorPuzzlePopup.prefab";

    public static object Apply()
    {
        if (EditorApplication.isPlaying || UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty)
        {
            throw new InvalidOperationException("Expected stopped Editor and a clean scene.");
        }
        Shader shader = Shader.Find("UI/MirrorCompletionShimmer");
        if (shader == null) { throw new InvalidOperationException("Shimmer shader missing."); }
        string materialPath = "Assets/06.UI/Puzzle/Chapter1/EP3.001/MirrorCompletionShimmer.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (material == null)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, materialPath);
        }
        material.SetVector("_MarkRect", new Vector4(0.59f, 0.385f, 0.675f, 0.505f));
        material.SetColor("_MarkColor", new Color(52f / 255f, 68f / 255f, 65f / 255f, 1f));
        material.SetFloat("_ColorTolerance", 0.045f);
        EditorUtility.SetDirty(material);
        AssetDatabase.SaveAssetIfDirty(material);
        Sprite backgroundSprite = null;
        GameObject cleaning = PrefabUtility.LoadPrefabContents(CleaningPath);
        try
        {
            UnityEngine.UI.Image background = cleaning.GetComponentsInChildren<UnityEngine.UI.Image>(true)
                .Single(i => i.sprite != null && i.sprite.name == "CH01_BG_Mirror_01");
            backgroundSprite = background.sprite;
            Transform parent = background.transform.parent;
            Transform existing = parent.Find("CompletionShimmer");
            GameObject overlay = existing != null ? existing.gameObject : new GameObject("CompletionShimmer", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            overlay.transform.SetParent(parent, false);
            CopyRect(background.rectTransform, (RectTransform)overlay.transform);
            UnityEngine.UI.Image image = overlay.GetComponent<UnityEngine.UI.Image>();
            image.sprite = backgroundSprite;
            image.material = material;
            image.raycastTarget = false;
            image.enabled = false;
            MirrorCompletionHighlight effect = overlay.GetComponent<MirrorCompletionHighlight>();
            if (effect == null) { effect = overlay.AddComponent<MirrorCompletionHighlight>(); }
            SerializedObject effectSettings = new SerializedObject(effect);
            effectSettings.FindProperty("highlightImage").objectReferenceValue = image;
            effectSettings.FindProperty("highlightMaterial").objectReferenceValue = material;
            effectSettings.ApplyModifiedPropertiesWithoutUndo();
            SerializedObject popup = new SerializedObject(cleaning.GetComponent<MirrorCleaningPuzzlePopup>());
            popup.FindProperty("completionHighlight").objectReferenceValue = effect;
            popup.ApplyModifiedPropertiesWithoutUndo();
            UIPresentation presentation = cleaning.GetComponent<UIPresentation>();
            UIPresentationPreset preset = CopyPreset(presentation, Folder + "MirrorCleaningCompletionPresentation.asset");
            SerializedObject presetSettings = new SerializedObject(preset);
            presetSettings.FindProperty("exitAlpha").floatValue = 1f;
            presetSettings.FindProperty("exitScale").vector3Value = Vector3.one;
            presetSettings.FindProperty("exitDuration").floatValue = 0.08f;
            presetSettings.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(preset);
            AssetDatabase.SaveAssetIfDirty(preset);
            PrefabUtility.SaveAsPrefabAsset(cleaning, CleaningPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(cleaning); }

        GameObject rotation = PrefabUtility.LoadPrefabContents(RotationPath);
        try
        {
            UnityEngine.UI.RawImage stage = rotation.GetComponentsInChildren<UnityEngine.UI.RawImage>(true).Single(i => i.name == "MirrorStageView");
            Transform existing = stage.transform.parent.Find("CleaningTransitionOverlay");
            GameObject overlay = existing != null ? existing.gameObject : new GameObject("CleaningTransitionOverlay", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            overlay.transform.SetParent(stage.transform.parent, false);
            CopyRect(stage.rectTransform, (RectTransform)overlay.transform);
            UnityEngine.UI.Image image = overlay.GetComponent<UnityEngine.UI.Image>();
            image.sprite = backgroundSprite;
            image.raycastTarget = false;
            overlay.SetActive(false);
            SerializedObject popup = new SerializedObject(rotation.GetComponent<MirrorPuzzlePopup>());
            popup.FindProperty("cleaningTransitionOverlay").objectReferenceValue = image;
            popup.FindProperty("revealDuration").floatValue = 0.65f;
            popup.ApplyModifiedPropertiesWithoutUndo();
            UIPresentationPreset preset = CopyPreset(rotation.GetComponent<UIPresentation>(), Folder + "MirrorRotationRevealPresentation.asset");
            SerializedObject presetSettings = new SerializedObject(preset);
            presetSettings.FindProperty("enterAlpha").floatValue = 1f;
            presetSettings.FindProperty("enterScale").vector3Value = Vector3.one;
            presetSettings.FindProperty("enterDuration").floatValue = 0f;
            presetSettings.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(preset);
            AssetDatabase.SaveAssetIfDirty(preset);
            PrefabUtility.SaveAsPrefabAsset(rotation, RotationPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(rotation); }

        PuzzleDefinition definition = AssetDatabase.LoadAssetAtPath<PuzzleDefinition>(
            "Assets/08.ScriptableObjects/Core/ChapterContent/Attic/Puzzle/Attic_MirrorCleaning.asset");
        SerializedObject definitionSettings = new SerializedObject(definition);
        definitionSettings.FindProperty("autoClosePopupOnComplete").boolValue = true;
        definitionSettings.FindProperty("autoClosePopupDelay").floatValue = 2f;
        definitionSettings.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(definition);
        AssetDatabase.SaveAssetIfDirty(definition);
        foreach (string path in new[] { "Assets/04.Prefabs/Chapter01/Gameplay/Puzzles/CH01_Mirror.prefab" })
        {
            GameObject contents = PrefabUtility.LoadPrefabContents(path);
            try
            {
                PuzzleSequenceController sequence = contents.GetComponentsInChildren<PuzzleSequenceController>(true)
                    .Single(s => s.FirstPuzzle != null && s.FirstPuzzle.PuzzleId == "attic_mirror_cleaning");
                SerializedObject sequenceSettings = new SerializedObject(sequence);
                sequenceSettings.FindProperty("autoOpenNextPuzzle").boolValue = true;
                sequenceSettings.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(contents, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(contents); }
        }
        return new { emphasisSeconds = 2f, revealSeconds = 0.65f, autoOpen = true };
    }

    private static void CopyRect(RectTransform source, RectTransform target)
    {
        target.anchorMin = source.anchorMin;
        target.anchorMax = source.anchorMax;
        target.pivot = source.pivot;
        target.sizeDelta = source.sizeDelta;
        target.anchoredPosition3D = source.anchoredPosition3D;
        target.localRotation = source.localRotation;
        target.localScale = source.localScale;
    }

    private static UIPresentationPreset CopyPreset(UIPresentation presentation, string path)
    {
        SerializedObject settings = new SerializedObject(presentation);
        UIPresentationPreset preset = AssetDatabase.LoadAssetAtPath<UIPresentationPreset>(path);
        if (preset == null)
        {
            preset = UnityEngine.Object.Instantiate((UIPresentationPreset)settings.FindProperty("preset").objectReferenceValue);
            AssetDatabase.CreateAsset(preset, path);
        }
        settings.FindProperty("preset").objectReferenceValue = preset;
        settings.ApplyModifiedPropertiesWithoutUndo();
        return preset;
    }
}
