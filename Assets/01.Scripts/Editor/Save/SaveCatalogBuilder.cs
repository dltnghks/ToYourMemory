using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public static class SaveCatalogBuilder
{
    public const string CatalogPath = "Assets/Resources/Save/SaveAssetCatalog.asset";
    [MenuItem("ToYourMemory/Save/Rebuild Asset Catalog")]
    public static void Rebuild()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            throw new InvalidOperationException("Rebuild the save catalog in Edit Mode.");
        }

        EnsurePuzzleTargetIds();

        EnsureFolder("Assets/Resources/Save");
        SaveAssetCatalog catalog = AssetDatabase.LoadAssetAtPath<SaveAssetCatalog>(CatalogPath);
        if (catalog == null)
        {
            catalog = ScriptableObject.CreateInstance<SaveAssetCatalog>();
            AssetDatabase.CreateAsset(catalog, CatalogPath);
        }

        SerializedObject settings = new SerializedObject(catalog);
        AssignReferences<ChapterDefinition>(settings, "chapters");
        AssignReferences<SceneDefinition>(settings, "scenes");
        Assign<ItemDefinition>(settings, "items", "itemId", "item.");
        Assign<PuzzleDefinition>(settings, "puzzles", "puzzleId", "puzzle.");
        Assign<DialogueGroupAsset>(settings, "dialogues", "groupId", "dialogue.");
        Assign<FlowDefinition>(settings, "flows", "flowId", "flow.");
        Assign<FlowFlagKey>(settings, "flags", "flagId", "flag.");
        Assign<HintChecklistDefinition>(settings, "checklists", "checklistId", "checklist.");
        Assign<AlbumEntryDefinition>(settings, "albumEntries", "entryId", "album.entry.");
        Assign<AlbumMemoryDefinition>(settings, "albumMemories", "memoryId", "album.memory.");
        settings.ApplyModifiedPropertiesWithoutUndo();
        foreach (string guid in AssetDatabase.FindAssets("t:HintChecklistDefinition"))
        {
            HintChecklistDefinition checklist = AssetDatabase.LoadAssetAtPath<HintChecklistDefinition>(AssetDatabase.GUIDToAssetPath(guid));
            SerializedObject definition = new SerializedObject(checklist);
            SerializedProperty pages = definition.FindProperty("pages");
            for (int i = 0; i < pages.arraySize; i++)
            {
                SerializedProperty entries = pages.GetArrayElementAtIndex(i).FindPropertyRelative("entries");
                for (int j = 0; j < entries.arraySize; j++)
                {
                    SerializedProperty id = entries.GetArrayElementAtIndex(j).FindPropertyRelative("entryId");
                    if (string.IsNullOrEmpty(id.stringValue))
                    {
                        id.stringValue = Guid.NewGuid().ToString("N");
                    }
                }
            }

            definition.ApplyModifiedPropertiesWithoutUndo();
        }

        catalog.Initialize();
        AssetDatabase.SaveAssets();
        Debug.Log("Save asset catalog rebuilt.");
    }

    private static void Assign<T>(SerializedObject catalog, string field, string idField, string prefix)
        where T : ScriptableObject
    {
        string[] guids = AssetDatabase.FindAssets("t:" + typeof(T).Name);
        Array.Sort(guids, StringComparer.Ordinal);
        SerializedProperty list = catalog.FindProperty(field);
        list.arraySize = guids.Length;
        for (int i = 0; i < guids.Length; i++)
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guids[i]));
            SerializedObject definition = new SerializedObject(asset);
            SerializedProperty id = definition.FindProperty(idField);
            if (string.IsNullOrWhiteSpace(id.stringValue))
            {
                id.stringValue = prefix + guids[i];
                definition.ApplyModifiedPropertiesWithoutUndo();
            }

            list.GetArrayElementAtIndex(i).objectReferenceValue = asset;
        }
    }

    private static void EnsurePuzzleTargetIds()
    {
        HashSet<string> paths = new HashSet<string>(StringComparer.Ordinal);
        foreach (string guid in AssetDatabase.FindAssets("t:PuzzleDefinition"))
        {
            PuzzleDefinition definition = AssetDatabase.LoadAssetAtPath<PuzzleDefinition>(AssetDatabase.GUIDToAssetPath(guid));
            string path = AssetDatabase.GetAssetPath(definition.PopupPrefab);
            if (string.IsNullOrEmpty(path) || !paths.Add(path)) { continue; }
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                bool changed = false;
                foreach (MonoBehaviour component in root.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (!(component is DoorKnobPoint) && !(component is HeightChartDustTarget) &&
                        !(component is MirrorStainTarget) && !(component is PuzzleItemPickup)) { continue; }
                    SerializedObject settings = new SerializedObject(component);
                    SerializedProperty id = settings.FindProperty("progressId");
                    if (string.IsNullOrWhiteSpace(id.stringValue))
                    {
                        id.stringValue = "target." + Guid.NewGuid().ToString("N");
                        settings.ApplyModifiedPropertiesWithoutUndo();
                        changed = true;
                    }
                }
                if (changed) { PrefabUtility.SaveAsPrefabAsset(root, path); }
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }

    private static void AssignReferences<T>(SerializedObject catalog, string field)
        where T : ScriptableObject
    {
        string[] guids = AssetDatabase.FindAssets("t:" + typeof(T).Name);
        Array.Sort(guids, StringComparer.Ordinal);
        SerializedProperty list = catalog.FindProperty(field);
        list.arraySize = guids.Length;
        for (int i = 0; i < guids.Length; i++)
        {
            list.GetArrayElementAtIndex(i).objectReferenceValue = AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guids[i]));
        }
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
        {
            return;
        }

        int separator = path.LastIndexOf('/');
        string parent = path.Substring(0, separator);
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, path.Substring(separator + 1));
    }
}
