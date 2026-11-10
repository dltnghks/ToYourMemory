using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class SettingsAudioPreviewTests
{
    private const string PreferencesKey = "ToYourMemory.Settings.v1";
    private const string PopupPrefabPath = "Assets/04.Prefabs/UI/Popup/UISetting/UISetting.prefab";
    private GameObject servicesObject;
    private GameObject popupObject;
    private AudioManager audio;
    private SettingsManager settings;
    private UISettingPopup popup;
    private object previousAudioService;
    private object previousSettingsService;
    private bool capturedServices;
    private bool capturedPreferences;
    private bool hadSavedSettings;
    private string savedSettings;
    private string currentJson;

    [SetUp]
    public void SetUp()
    {
        capturedServices = false;
        capturedPreferences = false;
        servicesObject = null;
        popupObject = null;
        // The stopped Editor previews audio without applying native graphics settings.
        Assert.IsFalse(Application.isPlaying, "Run this fixture in the stopped Editor.");
        hadSavedSettings = PlayerPrefs.HasKey(PreferencesKey);
        savedSettings = PlayerPrefs.GetString(PreferencesKey, string.Empty);
        capturedPreferences = true;
        previousAudioService = GetServiceField("audio").GetValue(null);
        previousSettingsService = GetServiceField("settings").GetValue(null);
        capturedServices = true;

        servicesObject = new GameObject("SettingsAudioPreviewTests");
        servicesObject.SetActive(false);
        audio = servicesObject.AddComponent<AudioManager>();
        SetField(audio, "resourcesDefinitionPath", string.Empty);
        SetField(audio, "initialPooledSources", 0);
        Invoke(audio, "Awake");
        // Before Start, SetVolume caches the forwarded values without touching the native mixer.

        settings = servicesObject.AddComponent<SettingsManager>();
        SettingsData current = SettingsData.CreateDefault();
        current.Audio.MasterVolume = 0.6f;
        current.Audio.BgmVolume = 0.7f;
        current.Audio.SfxVolume = 0.8f;
        current.Audio.AmbienceVolume = 0.4f;
        currentJson = JsonUtility.ToJson(current);
        SetField(settings, "currentSettings", current);
        SetField(settings, "workingSettings", current.Clone());
        SetField(settings, "initialized", true);
        GetServiceField("audio").SetValue(null, audio);
        GetServiceField("settings").SetValue(null, settings);

        popupObject = PrefabUtility.LoadPrefabContents(PopupPrefabPath);
        popup = popupObject.GetComponent<UISettingPopup>();
        SetField(popupObject.GetComponent<UIPresentation>(), "preset", null);
        SetField(popup, "selectSoundId", SoundId.None);
        SetField(popup, "confirmSoundId", SoundId.None);
        SetField(popup, "cancelSoundId", SoundId.None);
        Invoke(popup, "Awake");
        foreach (SettingSliderOption option in popupObject.GetComponentsInChildren<SettingSliderOption>(true))
        {
            Invoke(option, "Awake");
        }

        popup.Show();
        Invoke(popup, "ShowCategory", SettingCategory.Audio);
        SuppressSliderSounds();
        Assert.IsTrue(popup.IsOpen);
    }

    [TearDown]
    public void TearDown()
    {
        if (popupObject != null)
        {
            // Unloading an open popup must not commit the test's pending settings.
            SetField(popup, "isEditingSettings", false);
            PrefabUtility.UnloadPrefabContents(popupObject);
        }

        if (servicesObject != null)
        {
            Object.DestroyImmediate(servicesObject);
        }

        if (capturedServices)
        {
            GetServiceField("audio").SetValue(null, previousAudioService);
            GetServiceField("settings").SetValue(null, previousSettingsService);
        }

        if (capturedPreferences && (PlayerPrefs.HasKey(PreferencesKey) != hadSavedSettings ||
            PlayerPrefs.GetString(PreferencesKey, string.Empty) != savedSettings))
        {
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
    }

    [TestCase(SettingOptionId.MasterVolume)]
    [TestCase(SettingOptionId.BgmVolume)]
    [TestCase(SettingOptionId.SfxVolume)]
    public void SliderValueChanged_PreviewsAudioBeforeThePopupCloses(SettingOptionId id)
    {
        GetSlider(id).value = 0.25f;

        Assert.That(GetAudioVolume(id), Is.EqualTo(0.25f).Within(0.0001f));
        Assert.IsTrue(popup.IsOpen);
        Assert.IsTrue(settings.HasPendingChanges);
        AssertCurrentAndPreferencesUnchanged();
    }

    [Test]
    public void KeyboardArrowMove_PreviewsEachAdjustmentWithoutSaving()
    {
        Slider slider = GetSlider(SettingOptionId.MasterVolume);
        AxisEventData move = new AxisEventData(EventSystem.current)
        {
            moveDir = MoveDirection.Left,
            moveVector = Vector2.left
        };

        slider.OnMove(move);
        Assert.That(slider.value, Is.LessThan(0.6f));
        Assert.That(audio.MasterVolume, Is.EqualTo(slider.value).Within(0.0001f));
        Assert.That(settings.Working.Audio.MasterVolume, Is.EqualTo(audio.MasterVolume));

        move.moveDir = MoveDirection.Right;
        move.moveVector = Vector2.right;
        slider.OnMove(move);
        Assert.That(audio.MasterVolume, Is.EqualTo(0.6f).Within(0.0001f));
        AssertCurrentAndPreferencesUnchanged();
    }

    [Test]
    public void SetValue_PreviewsThroughTheSameSliderCallback()
    {
        GetOption(SettingOptionId.BgmVolume).SetValue(0.5f);

        Assert.That(settings.Working.Audio.BgmVolume, Is.EqualTo(0.5f));
        Assert.That(audio.BgmVolume, Is.EqualTo(0.5f));
        AssertCurrentAndPreferencesUnchanged();
    }

    [Test]
    public void Cancel_RestoresAppliedAudioWithoutSavingThePreview()
    {
        GetSlider(SettingOptionId.MasterVolume).value = 0.25f;
        GetSlider(SettingOptionId.SfxVolume).value = 0f;
        Assert.That(audio.MasterVolume, Is.EqualTo(0.25f));
        Assert.That(audio.SfxVolume, Is.Zero);

        settings.Cancel();

        AssertAppliedAudio();
        Assert.That(JsonUtility.ToJson(settings.Working), Is.EqualTo(currentJson));
        Assert.IsFalse(settings.HasPendingChanges);
        AssertCurrentAndPreferencesUnchanged();
    }

    [Test]
    public void ResetButton_PreviewsDefaultsAndRebindsFurtherEdits()
    {
        GetSlider(SettingOptionId.MasterVolume).value = 0.25f;

        GetButton("ResetButton").onClick.Invoke();

        Assert.That(audio.MasterVolume, Is.EqualTo(1f));
        Assert.That(audio.BgmVolume, Is.EqualTo(1f));
        Assert.That(audio.SfxVolume, Is.EqualTo(1f));
        Assert.That(audio.AmbienceVolume, Is.EqualTo(1f));
        Assert.That(GetSlider(SettingOptionId.MasterVolume).value, Is.EqualTo(1f));
        Assert.IsTrue(popup.IsOpen);
        AssertCurrentAndPreferencesUnchanged();

        SuppressSliderSounds();
        GetSlider(SettingOptionId.MasterVolume).value = 0.5f;

        Assert.That(settings.Working.Audio.MasterVolume, Is.EqualTo(0.5f));
        Assert.That(audio.MasterVolume, Is.EqualTo(0.5f));
        AssertCurrentAndPreferencesUnchanged();
    }

    [Test]
    public void NonAudioSlider_PreviewsPendingAudioWithoutApplyingEditorGraphics()
    {
        settings.Working.Audio.MasterVolume = 0.15f;
        int quality = QualitySettings.GetQualityLevel();
        int vSync = QualitySettings.vSyncCount;
        int targetFrameRate = Application.targetFrameRate;
        settings.Working.Graphics.QualityLevel = (quality + 1) % 3;
        settings.Working.Graphics.FrameRateLimit = FrameRateLimit.Fps120;

        GetSlider(SettingOptionId.MouseSensitivity).value = 0.35f;

        Assert.That(settings.Working.Control.MouseSensitivity, Is.EqualTo(0.35f));
        Assert.That(audio.MasterVolume, Is.EqualTo(0.15f));
        Assert.That(QualitySettings.GetQualityLevel(), Is.EqualTo(quality));
        Assert.That(QualitySettings.vSyncCount, Is.EqualTo(vSync));
        Assert.That(Application.targetFrameRate, Is.EqualTo(targetFrameRate));
        AssertCurrentAndPreferencesUnchanged();
    }

    [TestCase("Confirm")]
    [TestCase("Escape")]
    public void ClosingPopup_AppliesAndSavesThePreviewExactlyOnce(string closePath)
    {
        int appliedCount = 0;
        settings.SettingsApplied += () => appliedCount++;
        GetSlider(SettingOptionId.MasterVolume).value = 0.25f;
        AssertCurrentAndPreferencesUnchanged();

        if (closePath == "Confirm")
        {
            GetButton("ConfirmButton").onClick.Invoke();
        }
        else
        {
            Invoke(popup, "CloseWithCancelSound");
        }
        Invoke(popup, "OnDisable");

        Assert.IsFalse(popup.IsOpen);
        Assert.That(appliedCount, Is.EqualTo(1));
        Assert.That(settings.Current.Audio.MasterVolume, Is.EqualTo(0.25f));
        Assert.That(audio.MasterVolume, Is.EqualTo(0.25f));
        Assert.IsFalse(settings.HasPendingChanges);
        SettingsData saved = JsonUtility.FromJson<SettingsData>(PlayerPrefs.GetString(PreferencesKey));
        Assert.That(saved.Audio.MasterVolume, Is.EqualTo(0.25f));
    }

    [Test]
    public void ClosedPopup_DoesNotPreviewItsStaleSliderBinding()
    {
        GetSlider(SettingOptionId.MasterVolume).value = 0.25f;
        popup.Close();
        string appliedJson = PlayerPrefs.GetString(PreferencesKey);
        settings.BeginEdit();
        settings.Working.Audio.MasterVolume = 0.4f;
        audio.SetVolume(AudioChannel.Master, 0.55f);

        GetSlider(SettingOptionId.MasterVolume).value = 0.1f;

        Assert.That(audio.MasterVolume, Is.EqualTo(0.55f));
        Assert.That(settings.Working.Audio.MasterVolume, Is.EqualTo(0.4f));
        Assert.That(settings.Current.Audio.MasterVolume, Is.EqualTo(0.25f));
        Assert.That(PlayerPrefs.GetString(PreferencesKey), Is.EqualTo(appliedJson));
    }

    private void AssertAppliedAudio()
    {
        Assert.That(audio.MasterVolume, Is.EqualTo(0.6f));
        Assert.That(audio.BgmVolume, Is.EqualTo(0.7f));
        Assert.That(audio.SfxVolume, Is.EqualTo(0.8f));
        Assert.That(audio.AmbienceVolume, Is.EqualTo(0.4f));
        Assert.That(audio.UiVolume, Is.EqualTo(1f));
    }

    private void AssertCurrentAndPreferencesUnchanged()
    {
        Assert.That(JsonUtility.ToJson(settings.Current), Is.EqualTo(currentJson));
        Assert.That(PlayerPrefs.HasKey(PreferencesKey), Is.EqualTo(hadSavedSettings));
        Assert.That(PlayerPrefs.GetString(PreferencesKey, string.Empty), Is.EqualTo(savedSettings));
    }

    private float GetAudioVolume(SettingOptionId id)
    {
        switch (id)
        {
            case SettingOptionId.MasterVolume:
                return audio.MasterVolume;
            case SettingOptionId.BgmVolume:
                return audio.BgmVolume;
            default:
                return audio.SfxVolume;
        }
    }

    private SettingSliderOption GetOption(SettingOptionId id)
    {
        return popupObject.GetComponentsInChildren<SettingSliderOption>(true).Single(option => option.OptionId == id);
    }

    private Slider GetSlider(SettingOptionId id)
    {
        return GetOption(id).GetComponentInChildren<Slider>(true);
    }

    private Button GetButton(string name)
    {
        return popupObject.GetComponentsInChildren<Button>(true).Single(button => button.name == name);
    }

    private void SuppressSliderSounds()
    {
        foreach (SettingSliderOption option in popupObject.GetComponentsInChildren<SettingSliderOption>(true))
        {
            SetField(option, "nextSoundTime", float.PositiveInfinity);
        }
    }

    private static FieldInfo GetServiceField(string name)
    {
        return typeof(GameServices).GetField(name, BindingFlags.Static | BindingFlags.NonPublic);
    }

    private static void SetField(object target, string name, object value)
    {
        target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    }

    private static void Invoke(object target, string name, params object[] arguments)
    {
        target.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, arguments);
    }
}
