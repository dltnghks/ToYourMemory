using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public sealed class DialoguePortraitTests
{
    private static DialogueDatabase ProjectDatabase()
    {
        DialogueDatabase database = Resources.Load<DialogueDatabase>("Data/Dialogue/DialogueDatabase");
        Assert.IsNotNull(database);
        return database;
    }

    [TestCase("lolo", "normal", "Normal")]
    [TestCase("lolo", " confused ", "Confused")]
    [TestCase("lolo", "SAD", "Sad")]
    [TestCase("lolo", "angry", "Normal")]
    [TestCase("lolo", "", "Normal")]
    [TestCase("sebastian", "normal", "Normal")]
    [TestCase("sebastian", "confused", "Confused")]
    [TestCase("sebastian", "sad", "Normal")]
    [TestCase("sebastian", "angry", "Normal")]
    public void Portrait_UsesEmotionOrDefault(string speaker, string emotion, string expectedSuffix)
    {
        DialogueCharacterDefinition character = ProjectDatabase().CharacterCatalog.FindCharacter(speaker);
        Assert.IsNotNull(character);
        Sprite sprite = character.GetPortrait(emotion);
        Assert.IsNotNull(sprite);
        StringAssert.EndsWith(expectedSuffix, sprite.name);
    }

    [Test]
    public void Catalog_NormalizesIdsAndAllowsUnillustratedSpeakers()
    {
        DialogueCharacterCatalog catalog = ProjectDatabase().CharacterCatalog;
        Assert.AreSame(catalog.FindCharacter("sebastian"), catalog.FindCharacter(" Sebastian "));
        Assert.IsNull(catalog.FindCharacter("unknown(???)"));
        Assert.IsNull(catalog.FindCharacter("walkie"));
        Assert.IsFalse(catalog.TryGetConfigurationError(out string error), error);
    }

    [TestCase("Assets/Resources/UI/Dialogue/FixedDialoguePresenter.prefab")]
    [TestCase("Assets/Resources/UI/Dialogue/BubbleDialoguePresenter.prefab")]
    public void Presenter_ChangesPortraitAndClearsPreviousSpeaker(string path)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            DialoguePresenterBase presenter = root.GetComponent<DialoguePresenterBase>();
            DialoguePortraitView view = new SerializedObject(presenter).FindProperty("portraitView").objectReferenceValue as DialoguePortraitView;
            Assert.IsNotNull(view);
            UnityEngine.UI.Image image = view.GetComponent<UnityEngine.UI.Image>();
            DialogueCharacterCatalog catalog = ProjectDatabase().CharacterCatalog;
            DialogueCharacterDefinition lolo = catalog.FindCharacter("lolo");
            DialogueCharacterDefinition sebastian = catalog.FindCharacter("Sebastian");
            DialogueLineDefinition line = new DialogueLineDefinition { SpeakerId = "lolo", Emotion = "sad" };
            presenter.ShowLine(line, "test", lolo.DisplayName, lolo.GetPortrait(line.Emotion));
            Assert.AreSame(lolo.GetPortrait("sad"), image.sprite);
            Assert.IsTrue(image.enabled);
            line.SpeakerId = "Sebastian";
            line.Emotion = "confused";
            presenter.ShowLine(line, "test", sebastian.DisplayName, sebastian.GetPortrait(line.Emotion));
            Assert.AreSame(sebastian.GetPortrait("confused"), image.sprite);
            presenter.ShowLine(new DialogueLineDefinition { SpeakerId = "walkie" }, "test");
            Assert.IsNull(image.sprite);
            Assert.IsFalse(image.enabled);
            Assert.IsTrue(image.preserveAspect);
            Assert.IsFalse(image.raycastTarget);
        }
        finally
        {
            root.GetComponent<UIPresentation>().Stop();
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    [Test]
    public void ReimportDatabase_PreservesCharacterCatalog()
    {
        DialogueDatabase clone = Object.Instantiate(ProjectDatabase());
        try
        {
            DialogueCharacterCatalog catalog = clone.CharacterCatalog;
            clone.ReplaceData(new List<DialogueGroupAsset>(), new List<DialogueAnchorDefinition>(), new List<DialogueEventDefinition>());
            Assert.AreSame(catalog, clone.CharacterCatalog);
        }
        finally
        {
            Object.DestroyImmediate(clone);
        }
    }

    [Test]
    public void Catalog_NewCharacterRequiresOnlyDataRegistration()
    {
        DialogueCharacterCatalog clone = Object.Instantiate(ProjectDatabase().CharacterCatalog);
        DialogueCharacterDefinition character = Object.Instantiate(clone.FindCharacter("lolo"));
        try
        {
            SerializedObject definition = new SerializedObject(character);
            definition.FindProperty("speakerId").stringValue = "new_character";
            definition.ApplyModifiedPropertiesWithoutUndo();
            SerializedObject catalog = new SerializedObject(clone);
            SerializedProperty characters = catalog.FindProperty("characters");
            characters.arraySize++;
            characters.GetArrayElementAtIndex(characters.arraySize - 1).objectReferenceValue = character;
            catalog.ApplyModifiedPropertiesWithoutUndo();
            Assert.AreSame(character, clone.FindCharacter("NEW_CHARACTER"));
            Assert.IsNotNull(clone.FindCharacter("new_character").GetPortrait("sad"));
        }
        finally
        {
            Object.DestroyImmediate(clone);
            Object.DestroyImmediate(character);
        }
    }

    [Test]
    public void Catalog_DetectsDuplicateSpeakerIds()
    {
        DialogueCharacterCatalog clone = Object.Instantiate(ProjectDatabase().CharacterCatalog);
        try
        {
            SerializedObject serialized = new SerializedObject(clone);
            SerializedProperty characters = serialized.FindProperty("characters");
            characters.arraySize++;
            characters.GetArrayElementAtIndex(characters.arraySize - 1).objectReferenceValue = clone.FindCharacter("lolo");
            serialized.ApplyModifiedPropertiesWithoutUndo();
            Assert.IsTrue(clone.TryGetConfigurationError(out string error));
            StringAssert.Contains("Duplicate SpeakerId", error);
            Assert.IsNull(clone.FindCharacter("lolo"));
        }
        finally
        {
            Object.DestroyImmediate(clone);
        }
    }

    [Test]
    public void Character_DetectsDuplicateEmotionKeys()
    {
        DialogueCharacterDefinition clone = Object.Instantiate(ProjectDatabase().CharacterCatalog.FindCharacter("lolo"));
        try
        {
            SerializedObject serialized = new SerializedObject(clone);
            serialized.FindProperty("emotionPortraits").GetArrayElementAtIndex(1).FindPropertyRelative("emotion").stringValue = " NORMAL ";
            serialized.ApplyModifiedPropertiesWithoutUndo();
            Assert.IsTrue(clone.TryGetConfigurationError(out string error));
            StringAssert.Contains("Duplicate emotion", error);
        }
        finally
        {
            Object.DestroyImmediate(clone);
        }
    }
}
