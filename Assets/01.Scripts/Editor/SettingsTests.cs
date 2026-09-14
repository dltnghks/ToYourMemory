using NUnit.Framework;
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
        Assert.AreEqual(-1, manager.Current.Graphics.QualityLevel);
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
}
