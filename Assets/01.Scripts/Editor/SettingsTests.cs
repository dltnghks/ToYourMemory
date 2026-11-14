using NUnit.Framework;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

public sealed class SettingsTests
{
    private const string PreferencesKey = "ToYourMemory.Settings.v1";
    private bool hadSavedSettings;
    private string savedSettings;
    private GameObject settingsObject;
    private SettingsManager manager;

    [SetUp]
    public void SetUp()
    {
        hadSavedSettings = PlayerPrefs.HasKey(PreferencesKey);
        savedSettings = PlayerPrefs.GetString(PreferencesKey);
        PlayerPrefs.DeleteKey(PreferencesKey);
        settingsObject = new GameObject("SettingsTest");
        manager = settingsObject.AddComponent<SettingsManager>();
        manager.Initialize();
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(settingsObject);
        if (hadSavedSettings)
        {
            PlayerPrefs.SetString(PreferencesKey, savedSettings);
        }
        else
        {
            PlayerPrefs.DeleteKey(PreferencesKey);
        }
        PlayerPrefs.Save();
    }

    [Test]
    public void OutlineEffects_DefaultsOnForExistingSettingsAndPersistsOff()
    {
        SettingsData legacy = SettingsData.CreateDefault();
        JsonUtility.FromJsonOverwrite("{\"game\":{\"autoHint\":false}}", legacy);
        Assert.That(legacy.Game.OutlineEffects, Is.True);
        Assert.That(legacy.Game.AutoHint, Is.False);
        manager.BeginEdit().Game.OutlineEffects = false;
        manager.Apply();
        manager.Reload();
        Assert.That(manager.Current.Game.OutlineEffects, Is.False);
        Assert.That(manager.Working.Game.OutlineEffects, Is.False);
        manager.ResetWorkingToDefaults();
        Assert.That(manager.Runtime.Game.OutlineEffects, Is.True);
        Assert.That(manager.Current.Game.OutlineEffects, Is.False);
        manager.Cancel();
        Assert.That(manager.Runtime.Game.OutlineEffects, Is.False);
    }

    [Test]
    public void Cancel_DiscardsEditsWithoutChangingSavedSettings()
    {
        manager.BeginEdit().Audio.MasterVolume = 0.25f;
        Assert.IsTrue(manager.HasPendingChanges);
        Assert.AreEqual(1f, manager.Current.Audio.MasterVolume);
        manager.Cancel();
        Assert.AreEqual(1f, manager.Working.Audio.MasterVolume);
        Assert.IsFalse(manager.HasPendingChanges);
        Assert.IsFalse(PlayerPrefs.HasKey(PreferencesKey));
    }

    [Test]
    public void ApplyAndReload_RestoresAllSupportedCategories()
    {
        SettingsData edit = manager.BeginEdit();
        edit.Audio.MasterVolume = 0.35f;
        edit.Game.DialogueSpeed = DialogueSpeed.Fast;
        edit.Control.CameraZoomSpeed = 0.4f;
        edit.Graphics.QualityLevel = 1;
        edit.Graphics.FrameRateLimit = FrameRateLimit.Fps120;
        edit.Graphics.Brightness = 0.6f;
        edit.Accessibility.FontSize = FontSizeLevel.Large;
        manager.Apply();
        edit.Audio.MasterVolume = 0.9f;
        manager.Reload();
        Assert.AreEqual(0.35f, manager.Current.Audio.MasterVolume);
        Assert.AreEqual(DialogueSpeed.Fast, manager.Current.Game.DialogueSpeed);
        Assert.AreEqual(0.4f, manager.Current.Control.CameraZoomSpeed);
        Assert.AreEqual(1, manager.Current.Graphics.QualityLevel);
        Assert.AreEqual(FrameRateLimit.Fps120, manager.Current.Graphics.FrameRateLimit);
        Assert.AreEqual(0.6f, manager.Current.Graphics.Brightness);
        Assert.AreEqual(FontSizeLevel.Large, manager.Current.Accessibility.FontSize);
        Assert.IsFalse(manager.HasPendingChanges);
    }

    [Test]
    public void BeginEdit_UsesLastAppliedValues()
    {
        manager.Working.Audio.SfxVolume = 0.2f;
        manager.Apply();
        manager.Working.Audio.SfxVolume = 0.8f;
        Assert.AreEqual(0.2f, manager.BeginEdit().Audio.SfxVolume);
    }

    [Test]
    public void LegacySave_MissingFieldsKeepDefaults()
    {
        PlayerPrefs.SetString(PreferencesKey, "{\"audio\":{\"masterVolume\":0.4},\"graphics\":{\"brightness\":0.8}}");
        manager.Reload();
        Assert.AreEqual(0.4f, manager.Current.Audio.MasterVolume);
        Assert.AreEqual(1f, manager.Current.Audio.BgmVolume);
        Assert.AreEqual((int)GraphicsQualityLevel.Medium, manager.Current.Graphics.QualityLevel);
        Assert.AreEqual(DialogueSpeed.Normal, manager.Current.Game.DialogueSpeed);
    }

    [Test]
    public void Load_ClampsOutOfRangeValuesAndInvalidEnums()
    {
        PlayerPrefs.SetString(PreferencesKey,
            "{\"audio\":{\"masterVolume\":8},\"graphics\":{\"brightness\":-1,\"frameRateLimit\":3,\"screenMode\":99},\"game\":{\"dialogueSpeed\":99}}");
        manager.Reload();
        Assert.AreEqual(1f, manager.Current.Audio.MasterVolume);
        Assert.AreEqual(0f, manager.Current.Graphics.Brightness);
        Assert.AreEqual(FrameRateLimit.Fps60, manager.Current.Graphics.FrameRateLimit);
        Assert.AreEqual(GameScreenMode.Fullscreen, manager.Current.Graphics.ScreenMode);
        Assert.AreEqual(DialogueSpeed.Normal, manager.Current.Game.DialogueSpeed);
    }

    [Test]
    public void ResetWorkingToDefaults_DoesNotOverwriteAppliedValuesUntilConfirmed()
    {
        manager.Working.Audio.MasterVolume = 0.2f;
        manager.Apply();
        manager.ResetWorkingToDefaults();
        Assert.AreEqual(1f, manager.Working.Audio.MasterVolume);
        Assert.AreEqual(0.2f, manager.Current.Audio.MasterVolume);
        manager.Cancel();
        Assert.AreEqual(0.2f, manager.Working.Audio.MasterVolume);
    }

    [TestCase("Confirm")]
    [TestCase("Escape")]
    [TestCase("Back")]
    [TestCase("Close")]
    [TestCase("Hide")]
    [TestCase("Disable")]
    public void ClosingSettingsPopup_AppliesAndSavesChangesExactlyOnce(string closePath)
    {
        FieldInfo settingsService = typeof(GameServices).GetField("settings", BindingFlags.Static | BindingFlags.NonPublic);
        object previousService = settingsService.GetValue(null);
        GameObject popupObject = PrefabUtility.LoadPrefabContents("Assets/04.Prefabs/UI/Popup/UISetting/UISetting.prefab");
        try
        {
            settingsService.SetValue(null, manager);
            UISettingPopup popup = popupObject.GetComponent<UISettingPopup>();
            SerializedObject presentation = new SerializedObject(popupObject.GetComponent<UIPresentation>());
            presentation.FindProperty("preset").objectReferenceValue = null;
            presentation.ApplyModifiedPropertiesWithoutUndo();
            BindingFlags privateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(UISettingPopup).GetField("confirmSoundId", privateInstance).SetValue(popup, SoundId.None);
            typeof(UISettingPopup).GetField("cancelSoundId", privateInstance).SetValue(popup, SoundId.None);
            typeof(UISettingPopup).GetMethod("Awake", privateInstance).Invoke(popup, null);
            int appliedCount = 0;
            manager.SettingsApplied += () => appliedCount++;
            popup.Show();
            SettingToggleOption autoHint = popupObject.GetComponentsInChildren<SettingToggleOption>(true)
                .Single(option => option.OptionId == SettingOptionId.AutoHint);
            autoHint.SetValue(false);
            manager.Working.Audio.MasterVolume = 0.35f;
            Assert.That(manager.Current.Game.AutoHint, Is.True);
            Assert.That(manager.Current.Audio.MasterVolume, Is.EqualTo(1f));
            Assert.That(PlayerPrefs.HasKey(PreferencesKey), Is.False);
            Assert.That(appliedCount, Is.Zero);

            switch (closePath)
            {
                case "Confirm":
                    popupObject.GetComponentsInChildren<UnityEngine.UI.Button>(true)
                        .Single(button => button.name == "ConfirmButton").onClick.Invoke();
                    break;
                case "Escape":
                    typeof(UISettingPopup).GetMethod("CloseWithCancelSound", privateInstance).Invoke(popup, null);
                    break;
                case "Back":
                    popup.HandleBack();
                    break;
                case "Close":
                    popup.Close();
                    break;
                case "Hide":
                    popup.Hide();
                    break;
                case "Disable":
                    popupObject.SetActive(false);
                    break;
            }
            typeof(UISettingPopup).GetMethod("OnDisable", privateInstance).Invoke(popup, null);
            Assert.That(appliedCount, Is.EqualTo(1));
            Assert.That(manager.Current.Game.AutoHint, Is.False);
            Assert.That(manager.Current.Audio.MasterVolume, Is.EqualTo(0.35f));
            Assert.That(manager.HasPendingChanges, Is.False);
            Assert.That(popupObject.activeSelf, Is.False);
            SettingsData saved = JsonUtility.FromJson<SettingsData>(PlayerPrefs.GetString(PreferencesKey));
            Assert.That(saved.Game.AutoHint, Is.False);
            Assert.That(saved.Audio.MasterVolume, Is.EqualTo(0.35f));
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(popupObject);
            settingsService.SetValue(null, previousService);
        }
    }

    [Test]
    public void ResetButton_RestoresDefaultsAndKeepsEditingInTheOpenTab()
    {
        manager.Working.Audio.MasterVolume = 0.2f;
        manager.Working.Graphics.QualityLevel = (int)GraphicsQualityLevel.High;
        manager.Apply();
        string appliedJson = PlayerPrefs.GetString(PreferencesKey);

        FieldInfo settingsService = typeof(GameServices).GetField("settings", BindingFlags.Static | BindingFlags.NonPublic);
        object previousService = settingsService.GetValue(null);
        GameObject popupObject = PrefabUtility.LoadPrefabContents("Assets/04.Prefabs/UI/Popup/UISetting/UISetting.prefab");
        try
        {
            settingsService.SetValue(null, manager);
            UISettingPopup popup = popupObject.GetComponent<UISettingPopup>();
            SerializedObject presentation = new SerializedObject(popupObject.GetComponent<UIPresentation>());
            presentation.FindProperty("preset").objectReferenceValue = null;
            presentation.ApplyModifiedPropertiesWithoutUndo();
            typeof(UISettingPopup).GetField("confirmSoundId", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(popup, SoundId.None);
            typeof(UISettingPopup).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(popup, null);

            SettingSliderOption volume = popupObject.GetComponentsInChildren<SettingSliderOption>(true)
                .Single(option => option.OptionId == SettingOptionId.MasterVolume);
            typeof(SettingSliderOption).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(volume, null);
            popup.Show();
            typeof(UISettingPopup).GetMethod("ShowCategory", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(popup, new object[] { SettingCategory.Audio });
            int volumeSiblingIndex = volume.transform.GetSiblingIndex();
            volume.SetValue(0.45f);
            Assert.IsTrue(popup.IsOpen);
            Assert.AreEqual(0.45f, manager.Working.Audio.MasterVolume);

            UnityEngine.UI.Button reset = popupObject.GetComponentsInChildren<UnityEngine.UI.Button>(true)
                .Single(button => button.name == "ResetButton");
            reset.onClick.Invoke();
            Assert.IsTrue(popup.IsOpen);
            Assert.IsTrue(popupObject.activeSelf);
            Assert.IsTrue(popupObject.GetComponentsInChildren<SettingPageView>(true)
                .Single(page => page.Category == SettingCategory.Audio).gameObject.activeSelf);
            Assert.AreEqual(JsonUtility.ToJson(SettingsData.CreateDefault()), JsonUtility.ToJson(manager.Working));
            Assert.AreEqual(1f, volume.Value);
            Assert.AreEqual((int)GraphicsQualityLevel.Medium, popupObject.GetComponentsInChildren<SettingChoiceOption>(true)
                .Single(option => option.OptionId == SettingOptionId.QualityLevel).Index);
            Assert.AreEqual(0.2f, manager.Current.Audio.MasterVolume);
            Assert.AreEqual(appliedJson, PlayerPrefs.GetString(PreferencesKey));
            Assert.AreEqual(volumeSiblingIndex, volume.transform.GetSiblingIndex());
            Assert.AreEqual(0, popupObject.GetComponentsInChildren<UnityEngine.UI.Image>(true)
                .Count(image => image.name == "HighlightBorder" && image.gameObject.activeSelf));

            volume.SetValue(0.65f);
            Assert.AreEqual(0.65f, manager.Working.Audio.MasterVolume);
            Assert.IsTrue(popup.IsOpen);
        }
        finally
        {
            settingsService.SetValue(null, previousService);
            PrefabUtility.UnloadPrefabContents(popupObject);
        }
    }
}
