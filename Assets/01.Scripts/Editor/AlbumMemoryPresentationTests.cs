using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;

public sealed class AlbumMemoryPresentationTests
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

    [Test]
    public void Slot_RebindingLockedMemory_ClearsPhotoAndDate()
    {
        root = PrefabUtility.LoadPrefabContents(AlbumFolder + "AlbumPhotoList.prefab");
        AlbumMemorySlotView slot = root.transform.Find("MemorySlot01").GetComponent<AlbumMemorySlotView>();
        AlbumMemoryDefinition memory = Memory(1);
        TMP_Text date = slot.transform.Find("PhotoFrame/PhotoDate").GetComponent<TMP_Text>();
        UnityEngine.UI.Image artwork = slot.transform.Find("PhotoFrame/Artwork").GetComponent<UnityEngine.UI.Image>();

        slot.Bind(memory, true, null);
        Assert.AreEqual(memory.PhotoDate, date.text);
        Assert.AreEqual(memory.Photo, artwork.sprite);
        Assert.AreEqual(1f, artwork.color.a);

        slot.Bind(memory, false, null);
        Assert.IsEmpty(date.text);
        Assert.IsNull(artwork.sprite);
        Assert.IsFalse(slot.GetComponent<UnityEngine.UI.Button>().interactable);

        slot.Bind(null, true, null);
        Assert.IsEmpty(date.text);
    }

    [Test]
    public void Detail_SwitchingMemories_UpdatesDateAndPhoto()
    {
        root = PrefabUtility.LoadPrefabContents(AlbumFolder + "AlbumPhotoDetail.prefab");
        AlbumMemoryIllustrationView view = root.GetComponent<AlbumMemoryIllustrationView>();
        for (int i = 1; i <= 4; i++)
        {
            AlbumMemoryDefinition memory = Memory(i);
            view.ShowMemory(memory);
            Assert.AreEqual(memory.PhotoDate, root.transform.Find("Polaroid/PhotoDate").GetComponent<TMP_Text>().text);
            Assert.AreEqual(memory.Photo, root.transform.Find("Illustration").GetComponent<UnityEngine.UI.Image>().sprite);
            Assert.AreEqual(memory.Diary, root.transform.Find("PostitLeft/DiaryText").GetComponent<TMP_Text>().text);
        }
    }

    [Test]
    public void Memories_HaveSeparateDatesAndHandwritingGlyphs()
    {
        TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/06.UI/Fonts/Ownglyph_Dailyokja SDF.asset");
        Assert.IsNotNull(font);
        for (int i = 1; i <= 4; i++)
        {
            AlbumMemoryDefinition memory = Memory(i);
            StringAssert.IsMatch(@"^\d{4}\.\d{2}\.\d{2}$", memory.PhotoDate);
            Assert.IsFalse(char.IsDigit(memory.Diary[0]), "Diary should not repeat the date.");
            foreach (char character in memory.PhotoDate + memory.Diary)
            {
                if (!char.IsWhiteSpace(character))
                {
                    Assert.IsTrue(font.HasCharacter(character), $"Missing glyph: {character}");
                }
            }
        }
    }

    [Test]
    public void Popup_HasNoMissingReferencesAndPhotosUseUnrotatedDimensions()
    {
        root = PrefabUtility.LoadPrefabContents("Assets/Resources/UI/Popup/InGame/AlbumPopup.prefab");
        foreach (Component component in root.GetComponentsInChildren<Component>(true))
        {
            Assert.IsNotNull(component, "Missing script");
            SerializedProperty property = new SerializedObject(component).GetIterator();
            while (property.NextVisible(true))
            {
                if (property.propertyType == SerializedPropertyType.ObjectReference && property.objectReferenceValue == null)
                {
                    Assert.AreEqual(0, property.objectReferenceInstanceIDValue, component.name + "/" + property.propertyPath);
                }
            }
        }

        foreach (AlbumMemorySlotView slot in root.GetComponentsInChildren<AlbumMemorySlotView>(true))
        {
            Assert.AreEqual(new Vector2(231f, 308f), ((RectTransform)slot.transform).sizeDelta);
            Assert.IsNotNull(slot.transform.Find("PhotoFrame/PhotoDate"));
        }
    }

    private static AlbumMemoryDefinition Memory(int index)
    {
        return AssetDatabase.LoadAssetAtPath<AlbumMemoryDefinition>(
            $"Assets/Resources/Data/Album/Memory/MemoryIllustration{index:00}.asset");
    }
}
