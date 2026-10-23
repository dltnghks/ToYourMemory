using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

public sealed class SaveCatalogBuilderTests
{
    private string folder;

    [SetUp]
    public void SetUp()
    {
        string name = "__SaveCatalogTests_" + Guid.NewGuid().ToString("N");
        folder = "Assets/" + name;
        AssetDatabase.CreateFolder("Assets", name);
    }

    [TearDown]
    public void TearDown()
    {
        AssetDatabase.DeleteAsset(folder);
        SaveCatalogAutoUpdater.RefreshNow();
    }

    [UnityTest]
    public IEnumerator AssetLifecycle_AutomaticallyRegistersUpdatesAndRemovesItems()
    {
        string path = folder + "/Item.asset";
        ItemDefinition item = CreateItem(path);
        yield return WaitFor(() => !string.IsNullOrWhiteSpace(item.ItemId) &&
            SaveAssetCatalog.GetDefault().GetItem(item.ItemId) == item);
        string originalId = item.ItemId;

        string movedPath = folder + "/RenamedItem.asset";
        Assert.That(AssetDatabase.MoveAsset(path, movedPath), Is.Empty);
        AssetDatabase.ImportAsset(movedPath, ImportAssetOptions.ForceUpdate);
        yield return WaitFor(() => SaveAssetCatalog.GetDefault().GetItem(originalId) == item);
        Assert.That(item.ItemId, Is.EqualTo(originalId));

        string updatedId = "catalog_test." + Guid.NewGuid().ToString("N");
        Set(item, "itemId", updatedId);
        AssetDatabase.SaveAssetIfDirty(item);
        yield return WaitFor(() => SaveAssetCatalog.GetDefault().GetItem(updatedId) == item);
        Assert.That(SaveAssetCatalog.GetDefault().GetItem(originalId), Is.Null);

        AssetDatabase.CreateFolder(folder, "Nested");
        string nestedPath = folder + "/Nested";
        Assert.That(AssetDatabase.MoveAsset(movedPath, nestedPath + "/Item.asset"), Is.Empty);
        Assert.That(AssetDatabase.MoveAsset(nestedPath, folder + "/RenamedFolder"), Is.Empty);
        Assert.That(item.ItemId, Is.EqualTo(updatedId));
        Assert.That(AssetDatabase.DeleteAsset(folder + "/RenamedFolder"), Is.True);
        yield return WaitFor(() => !HasItemReference(updatedId));
    }

    [UnityTest]
    public IEnumerator ImportedPuzzle_AssignsOnlyMissingTargetIdsAndPreservesThemOnReimport()
    {
        PuzzleDefinition source = SaveAssetCatalog.GetDefault().GetPuzzle("attic_heightchart");
        GameObject root = PrefabUtility.LoadPrefabContents(AssetDatabase.GetAssetPath(source.PopupPrefab));
        string path = folder + "/Popup.prefab";
        string preservedId;
        try
        {
            HeightChartDustTarget[] targets = root.GetComponentsInChildren<HeightChartDustTarget>(true);
            Assert.That(targets.Length, Is.GreaterThanOrEqualTo(2));
            preservedId = targets[1].ProgressId;
            Set(targets[0], "progressId", string.Empty);
            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        PuzzleDefinition puzzle = ScriptableObject.CreateInstance<PuzzleDefinition>();
        SerializedObject settings = new SerializedObject(puzzle);
        settings.FindProperty("popupPrefab").objectReferenceValue =
            AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<PuzzlePopupBase>();
        settings.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.CreateAsset(puzzle, folder + "/Puzzle.asset");
        yield return WaitFor(() => !string.IsNullOrWhiteSpace(puzzle.PuzzleId) &&
            !string.IsNullOrWhiteSpace(GetFirstTargetId(path)));

        string generatedId = GetFirstTargetId(path);
        HeightChartDustTarget[] savedTargets = AssetDatabase.LoadAssetAtPath<GameObject>(path)
            .GetComponentsInChildren<HeightChartDustTarget>(true);
        Assert.That(savedTargets[1].ProgressId, Is.EqualTo(preservedId));
        Assert.That(generatedId, Does.StartWith("target."));
        Assert.That(SaveAssetCatalog.GetDefault().GetPuzzle(puzzle.PuzzleId), Is.SameAs(puzzle));

        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        yield return null;
        yield return null;
        Assert.That(GetFirstTargetId(path), Is.EqualTo(generatedId));
    }

    [Test]
    public void RebuildWithoutChanges_DoesNotSavePendingEditsOrRewriteTheCatalog()
    {
        string path = folder + "/Item.asset";
        ItemDefinition item = CreateItem(path, "catalog_test." + Guid.NewGuid().ToString("N"));
        SaveCatalogAutoUpdater.RefreshNow();
        string itemOnDisk = File.ReadAllText(path);
        string catalogOnDisk = File.ReadAllText(SaveCatalogBuilder.CatalogPath);
        DateTime catalogWriteTime = File.GetLastWriteTimeUtc(SaveCatalogBuilder.CatalogPath);
        Set(item, "displayName", "Unsaved authoring change");
        Assert.That(EditorUtility.IsDirty(item), Is.True);

        Assert.That(SaveCatalogBuilder.Rebuild(), Is.False);
        Assert.That(SaveCatalogBuilder.Rebuild(), Is.False);

        Assert.That(File.ReadAllText(path), Is.EqualTo(itemOnDisk));
        Assert.That(EditorUtility.IsDirty(item), Is.True);
        Assert.That(File.ReadAllText(SaveCatalogBuilder.CatalogPath), Is.EqualTo(catalogOnDisk));
        Assert.That(File.GetLastWriteTimeUtc(SaveCatalogBuilder.CatalogPath), Is.EqualTo(catalogWriteTime));
    }

    [Test]
    public void BuildPreprocessor_RegistersNewContentBeforeBuilding()
    {
        ItemDefinition item = CreateItem(folder + "/Item.asset");
        new SaveCatalogBuildProcessor().OnPreprocessBuild(null);

        Assert.That(item.ItemId, Is.Not.Empty);
        Assert.That(SaveAssetCatalog.GetDefault().GetItem(item.ItemId), Is.SameAs(item));
    }

    [Test]
    public void BuildPreprocessor_RejectsDuplicateIds()
    {
        string id = "catalog_test." + Guid.NewGuid().ToString("N");
        CreateItem(folder + "/First.asset", id);
        CreateItem(folder + "/Second.asset", id);

        BuildFailedException error = Assert.Throws<BuildFailedException>(
            () => new SaveCatalogBuildProcessor().OnPreprocessBuild(null));
        Assert.That(error.Message, Does.Contain("Duplicate save ID"));
    }

    private static ItemDefinition CreateItem(string path, string id = null)
    {
        ItemDefinition item = ScriptableObject.CreateInstance<ItemDefinition>();
        if (id != null)
        {
            Set(item, "itemId", id);
        }

        AssetDatabase.CreateAsset(item, path);
        return item;
    }

    private static void Set(Object target, string field, string value)
    {
        SerializedObject settings = new SerializedObject(target);
        settings.FindProperty(field).stringValue = value;
        settings.ApplyModifiedPropertiesWithoutUndo();
    }

    private static string GetFirstTargetId(string path)
    {
        return AssetDatabase.LoadAssetAtPath<GameObject>(path)
            .GetComponentsInChildren<HeightChartDustTarget>(true)[0].ProgressId;
    }

    private static bool HasItemReference(string id)
    {
        SerializedObject settings = new SerializedObject(SaveAssetCatalog.GetDefault());
        SerializedProperty items = settings.FindProperty("items");
        for (int i = 0; i < items.arraySize; i++)
        {
            ItemDefinition item = items.GetArrayElementAtIndex(i).objectReferenceValue as ItemDefinition;
            if (item == null || item.ItemId == id)
            {
                return true;
            }
        }

        return false;
    }

    private static IEnumerator WaitFor(Func<bool> condition)
    {
        double deadline = EditorApplication.timeSinceStartup + 10d;
        while (!condition())
        {
            Assert.That(EditorApplication.timeSinceStartup, Is.LessThan(deadline),
                "The save catalog was not updated automatically.");
            yield return null;
        }
    }
}
