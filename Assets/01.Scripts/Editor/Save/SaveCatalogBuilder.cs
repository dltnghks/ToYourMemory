using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public static class SaveCatalogBuilder
{
    public const string CatalogPath = "Assets/Resources/Save/SaveAssetCatalog.asset";

    public static bool Rebuild()
    {
        if (EditorApplication.isPlaying)
        {
            throw new InvalidOperationException("Rebuild the save catalog in Edit Mode.");
        }

        bool changed = EnsurePuzzleTargetIds();
        EnsureFolder("Assets/Resources/Save");
        SaveAssetCatalog catalog = AssetDatabase.LoadAssetAtPath<SaveAssetCatalog>(CatalogPath);
        if (catalog == null)
        {
            catalog = ScriptableObject.CreateInstance<SaveAssetCatalog>();
            AssetDatabase.CreateAsset(catalog, CatalogPath);
            changed = true;
        }

        HashSet<ScriptableObject> changedDefinitions = new HashSet<ScriptableObject>();
        SerializedObject settings = new SerializedObject(catalog);
        AssignReferences<ChapterDefinition>(settings, "chapters");
        AssignReferences<SceneDefinition>(settings, "scenes");
        Assign<ItemDefinition>(settings, "items", "itemId", "item.", changedDefinitions);
        Assign<PuzzleDefinition>(settings, "puzzles", "puzzleId", "puzzle.", changedDefinitions);
        Assign<DialogueGroupAsset>(settings, "dialogues", "groupId", "dialogue.", changedDefinitions);
        Assign<FlowDefinition>(settings, "flows", "flowId", "flow.", changedDefinitions);
        Assign<FlowFlagKey>(settings, "flags", "flagId", "flag.", changedDefinitions);
        Assign<HintChecklistDefinition>(settings, "checklists", "checklistId", "checklist.", changedDefinitions);
        Assign<AlbumEntryDefinition>(settings, "albumEntries", "entryId", "album.entry.", changedDefinitions);
        Assign<AlbumMemoryDefinition>(settings, "albumMemories", "memoryId", "album.memory.", changedDefinitions);
        bool catalogChanged = settings.ApplyModifiedPropertiesWithoutUndo();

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
                    if (string.IsNullOrWhiteSpace(id.stringValue))
                    {
                        id.stringValue = Guid.NewGuid().ToString("N");
                    }
                }
            }

            if (definition.ApplyModifiedPropertiesWithoutUndo())
            {
                changedDefinitions.Add(checklist);
            }
        }

        catalog.Initialize();
        foreach (ScriptableObject definition in changedDefinitions)
        {
            AssetDatabase.SaveAssetIfDirty(definition);
        }

        if (catalogChanged || changed)
        {
            AssetDatabase.SaveAssetIfDirty(catalog);
        }

        return changed || catalogChanged || changedDefinitions.Count > 0;
    }

    private static void Assign<T>(SerializedObject catalog, string field, string idField, string prefix,
        HashSet<ScriptableObject> changedDefinitions) where T : ScriptableObject
    {
        string[] guids = AssetDatabase.FindAssets("t:" + typeof(T).Name);
        Array.Sort(guids, StringComparer.Ordinal);
        SerializedProperty list = catalog.FindProperty(field);
        if (list.arraySize != guids.Length)
        {
            list.arraySize = guids.Length;
        }

        for (int i = 0; i < guids.Length; i++)
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guids[i]));
            SerializedObject definition = new SerializedObject(asset);
            SerializedProperty id = definition.FindProperty(idField);
            if (string.IsNullOrWhiteSpace(id.stringValue))
            {
                id.stringValue = prefix + guids[i];
                definition.ApplyModifiedPropertiesWithoutUndo();
                changedDefinitions.Add(asset);
            }

            SerializedProperty element = list.GetArrayElementAtIndex(i);
            if (element.objectReferenceValue != asset)
            {
                element.objectReferenceValue = asset;
            }
        }
    }

    private static bool EnsurePuzzleTargetIds()
    {
        bool changed = false;
        HashSet<string> paths = new HashSet<string>(StringComparer.Ordinal);
        foreach (string guid in AssetDatabase.FindAssets("t:PuzzleDefinition"))
        {
            PuzzleDefinition definition = AssetDatabase.LoadAssetAtPath<PuzzleDefinition>(AssetDatabase.GUIDToAssetPath(guid));
            string path = AssetDatabase.GetAssetPath(definition.PopupPrefab);
            if (string.IsNullOrEmpty(path) || !paths.Add(path) ||
                !UpdatePuzzleTargetIds(definition.PopupPrefab.gameObject, false))
            {
                continue;
            }

            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                if (UpdatePuzzleTargetIds(root, true))
                {
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                    changed = true;
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        return changed;
    }

    private static bool UpdatePuzzleTargetIds(GameObject root, bool assignMissingIds)
    {
        bool changed = false;
        foreach (MonoBehaviour component in root.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (!(component is DoorKnobPoint) && !(component is HeightChartDustTarget) &&
                !(component is MirrorStainTarget) && !(component is PuzzleItemPickup))
            {
                continue;
            }

            SerializedObject settings = new SerializedObject(component);
            SerializedProperty id = settings.FindProperty("progressId");
            if (!string.IsNullOrWhiteSpace(id.stringValue))
            {
                continue;
            }

            changed = true;
            if (assignMissingIds)
            {
                id.stringValue = "target." + Guid.NewGuid().ToString("N");
                settings.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        return changed;
    }

    private static void AssignReferences<T>(SerializedObject catalog, string field)
        where T : ScriptableObject
    {
        string[] guids = AssetDatabase.FindAssets("t:" + typeof(T).Name);
        Array.Sort(guids, StringComparer.Ordinal);
        SerializedProperty list = catalog.FindProperty(field);
        if (list.arraySize != guids.Length)
        {
            list.arraySize = guids.Length;
        }

        for (int i = 0; i < guids.Length; i++)
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guids[i]));
            SerializedProperty element = list.GetArrayElementAtIndex(i);
            if (element.objectReferenceValue != asset)
            {
                element.objectReferenceValue = asset;
            }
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
