#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class FeatureTestHubMenu
{
    private const string ScenePath = "Assets/00.Scenes/Debug/FeatureTestHub.unity";
    private const string CatalogPath = "Assets/08.ScriptableObjects/Debug/FeatureTestHub/FeatureTestCatalog.asset";

    [MenuItem("ToYourMemory/Testing/Feature Test Hub/Open", false, 500)]
    private static void Open()
    {
        if (Application.isPlaying)
        {
            Debug.LogWarning("Stop Play Mode before opening the Feature Test Hub scene.");
            return;
        }

        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null)
        {
            Debug.LogError("Feature Test Hub scene is missing.");
            return;
        }

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        EditorSceneManager.OpenScene(ScenePath);
    }

    [MenuItem("ToYourMemory/Testing/Feature Test Hub/Refresh Custom Setup Catalog", false, 501)]
    private static void RefreshCustomSetupCatalog()
    {
        FeatureTestCatalog catalog = AssetDatabase.LoadAssetAtPath<FeatureTestCatalog>(CatalogPath);
        if (catalog == null)
        {
            catalog = ScriptableObject.CreateInstance<FeatureTestCatalog>();
            AssetDatabase.CreateAsset(catalog, CatalogPath);
        }

        SerializedObject serializedCatalog = new SerializedObject(catalog);
        SetReferences(serializedCatalog.FindProperty("scenes"), LoadAssets<SceneDefinition>());
        SetReferences(serializedCatalog.FindProperty("items"), LoadAssets<ItemDefinition>());
        SetReferences(serializedCatalog.FindProperty("albumEntries"), LoadAssets<AlbumEntryDefinition>());
        SetReferences(serializedCatalog.FindProperty("albumMemories"), LoadAssets<AlbumMemoryDefinition>());
        SetReferences(serializedCatalog.FindProperty("puzzles"), LoadAssets<PuzzleDefinition>());
        serializedCatalog.ApplyModifiedPropertiesWithoutUndo();

        EditorUtility.SetDirty(catalog);
        AssetDatabase.SaveAssets();
        Debug.Log("Feature Test Hub custom setup catalog was refreshed.", catalog);
    }

    private static List<T> LoadAssets<T>() where T : Object
    {
        string[] guids = AssetDatabase.FindAssets($"t:{typeof(T).Name}");
        List<T> assets = new List<T>();

        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null)
            {
                assets.Add(asset);
            }
        }

        assets.Sort((left, right) => string.Compare(AssetDatabase.GetAssetPath(left), AssetDatabase.GetAssetPath(right), System.StringComparison.Ordinal));
        return assets;
    }

    private static void SetReferences<T>(SerializedProperty property, List<T> assets) where T : Object
    {
        property.arraySize = assets.Count;
        for (int i = 0; i < assets.Count; i++)
        {
            property.GetArrayElementAtIndex(i).objectReferenceValue = assets[i];
        }
    }
}
#endif
