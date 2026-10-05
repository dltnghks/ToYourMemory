using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public sealed class UIPrefabCatalogTests
{
    [Test]
    public void ProjectCatalog_IsPreloadedAndContainsAllCommonUIPrefabs()
    {
        List<UIPrefabCatalog> catalogs = new List<UIPrefabCatalog>();
        foreach (Object asset in PlayerSettings.GetPreloadedAssets())
        {
            if (asset is UIPrefabCatalog catalog)
            {
                catalogs.Add(catalog);
            }
        }

        Assert.AreEqual(1, catalogs.Count, "The default UI catalog must also be included in player builds.");
        UIPrefabCatalog projectCatalog = catalogs[0];
        Assert.AreSame(projectCatalog, UIPrefabCatalog.GetDefault());
        AssertPrefab<InventoryPopup>(projectCatalog);
        AssertPrefab<AlbumPopup>(projectCatalog);
        AssertPrefab<InGameMenuPopup>(projectCatalog);
        AssertPrefab<UISettingPopup>(projectCatalog);
        AssertPrefab<ExitConfirmationPopup>(projectCatalog);
        AssertPrefab<ItemAcquiredPopup>(projectCatalog);
        AssertPrefab<InGameMenu>(projectCatalog);
        AssertPrefab<UILoadingOverlay>(projectCatalog);
        AssertPrefab<UIPresenterHost>(projectCatalog);
        AssertPrefab<InteractionMessageView>(projectCatalog);
        AssertPrefab<BubbleDialoguePresenter>(projectCatalog);
        AssertPrefab<FixedDialoguePresenter>(projectCatalog);
    }

    [Test]
    public void GetPopup_CatalogAndExplicitReferenceShareOneInventoryInstance()
    {
        GameObject core = new GameObject("UICatalogTest");
        UIManager manager = null;
        try
        {
            core.AddComponent<ResourceManager>();
            manager = core.AddComponent<UIManager>();
            SerializedObject serialized = new SerializedObject(manager);
            serialized.FindProperty("dontDestroyOnLoad").boolValue = false;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            typeof(UIManager).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(manager, null);

            InventoryPopup first = manager.GetPopup<InventoryPopup>();
            InventoryPopup second = manager.GetPopup<InventoryPopup>();
            InventoryPopup explicitReference = manager.GetPopup(manager.GetPrefab<InventoryPopup>());
            Assert.IsNotNull(first);
            Assert.AreSame(first, second);
            Assert.AreSame(first, explicitReference);
            Assert.AreSame(manager, first.Manager);
            Assert.AreEqual(manager.PopupRoot, first.transform.parent);
        }
        finally
        {
            if (manager != null && manager.RootCanvas != null)
            {
                Object.DestroyImmediate(manager.RootCanvas.gameObject);
            }

            Object.DestroyImmediate(core);
        }
    }

    [Test]
    public void GetDefault_ReloadsRegisteredCatalogAfterItWasUnloaded()
    {
        UIPrefabCatalog catalog = UIPrefabCatalog.GetDefault();
        Assert.IsNotNull(catalog);
        Assert.IsFalse(EditorUtility.IsDirty(catalog), "Do not unload an asset with unsaved changes.");
        string guid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(catalog));
        Resources.UnloadAsset(catalog);

        UIPrefabCatalog reloaded = UIPrefabCatalog.GetDefault();
        Assert.IsNotNull(reloaded);
        Assert.AreEqual(guid, AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(reloaded)));
        AssertPrefab<UILoadingOverlay>(reloaded);
    }

    private static void AssertPrefab<T>(UIPrefabCatalog catalog) where T : Component
    {
        T prefab = catalog.GetPrefab<T>();
        Assert.IsNotNull(prefab, typeof(T).Name);
        Assert.IsTrue(PrefabUtility.IsPartOfPrefabAsset(prefab), typeof(T).Name + " must reference a prefab asset.");
    }
}
