using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;

public sealed class AlbumCardPresentationTests
{
    private const string AlbumFolder = "Assets/Resources/UI/Popup/InGame/Album/";
    private GameObject root;

    [TearDown]
    public void TearDown()
    {
        if (root != null)
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    [TestCase("Lolo", "GUI_UI_AlbumPudding_01", 160f, 140f)]
    [TestCase("Sebastian", "GUI_UI_Albumbeard_01", 219f, 97f)]
    public void Entry_UsesCharacterVariantWithNativeDecoration(string character, string decorationName,
        float width, float height)
    {
        AlbumEntryDefinition entry = Entry(character);
        Assert.IsNotNull(entry.DetailPrefab);
        Assert.AreEqual(PrefabAssetType.Variant, PrefabUtility.GetPrefabAssetType(entry.DetailPrefab));
        Assert.AreEqual(AlbumFolder + "AlbumCardDetail.prefab",
            AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromSource(entry.DetailPrefab)));

        root = PrefabUtility.LoadPrefabContents(AssetDatabase.GetAssetPath(entry.DetailPrefab));
        AlbumCardDetailView view = root.GetComponent<AlbumCardDetailView>();
        UnityEngine.UI.Image decoration = root.transform.Find("Decoration").GetComponent<UnityEngine.UI.Image>();
        Vector2 authoredSize = decoration.rectTransform.sizeDelta;
        Vector2 authoredPosition = decoration.rectTransform.anchoredPosition;

        view.ShowEntry(entry);

        Assert.AreEqual(decorationName, decoration.sprite.name);
        Assert.AreEqual(new Vector2(width, height), authoredSize);
        Assert.AreEqual(authoredSize, decoration.rectTransform.sizeDelta);
        Assert.AreEqual(authoredPosition, decoration.rectTransform.anchoredPosition);
        Assert.AreEqual(entry.EnglishName, root.transform.Find("EnglishName").GetComponent<TMP_Text>().text);
        Assert.AreEqual(entry.Description, root.transform.Find("Description").GetComponent<TMP_Text>().text);
    }

    [Test]
    public void Detail_SwitchingCharactersAndMemory_ShowsOnePageAndReusesCharacterView()
    {
        root = PrefabUtility.LoadPrefabContents(AlbumFolder + "AlbumDetail.prefab");
        AlbumDetailView detail = root.GetComponent<AlbumDetailView>();
        AlbumEntryDefinition lolo = Entry("Lolo");
        AlbumEntryDefinition sebastian = Entry("Sebastian");

        detail.ShowCard(lolo);
        AlbumCardDetailView loloView = VisibleCard();
        Assert.AreEqual(lolo.DisplayName, loloView.transform.Find("DisplayName").GetComponent<TMP_Text>().text);

        detail.ShowCard(sebastian);
        AlbumCardDetailView sebastianView = VisibleCard();
        Assert.AreNotSame(loloView, sebastianView);
        Assert.AreEqual(sebastian.DisplayName, sebastianView.transform.Find("DisplayName").GetComponent<TMP_Text>().text);
        Assert.IsFalse(loloView.gameObject.activeSelf);

        AlbumMemoryDefinition memory = AssetDatabase.LoadAssetAtPath<AlbumMemoryDefinition>(
            "Assets/Resources/Data/Album/Memory/MemoryIllustration01.asset");
        detail.ShowMemory(memory);
        Assert.IsEmpty(root.GetComponentsInChildren<AlbumCardDetailView>());
        Assert.IsTrue(root.GetComponentInChildren<AlbumMemoryIllustrationView>().gameObject.activeInHierarchy);

        detail.ShowCard(lolo);
        Assert.AreSame(loloView, VisibleCard());
        Assert.AreEqual(2, root.GetComponentsInChildren<AlbumCardDetailView>(true).Length);
        Assert.IsNull(root.GetComponentInChildren<AlbumMemoryIllustrationView>());
    }

    private AlbumCardDetailView VisibleCard()
    {
        return root.GetComponentsInChildren<AlbumCardDetailView>().Single();
    }

    private static AlbumEntryDefinition Entry(string character)
    {
        return AssetDatabase.LoadAssetAtPath<AlbumEntryDefinition>(
            $"Assets/Resources/Data/Album/{character}.asset");
    }
}
