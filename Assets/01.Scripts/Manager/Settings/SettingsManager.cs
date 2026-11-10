using System;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class SettingsManager : MonoBehaviour
{
    private const string SettingsPlayerPrefsKey = "ToYourMemory.Settings.v1";

    private SettingsData currentSettings;
    private SettingsData workingSettings;
    private SettingsData previewSettings;
    private bool initialized;
    private Image brightnessOverlay;

    public event Action SettingsApplied;
    public event Action SettingsPreviewed;
    public event Action WorkingSettingsChanged;

    public SettingsData Current
    {
        get
        {
            EnsureInitialized();
            return currentSettings;
        }
    }

    public SettingsData Working
    {
        get
        {
            EnsureInitialized();
            return workingSettings;
        }
    }

    public SettingsData Runtime
    {
        get
        {
            EnsureInitialized();
            return previewSettings ?? currentSettings;
        }
    }

    public bool HasPendingChanges
    {
        get
        {
            EnsureInitialized();
            return !string.Equals(GetJson(currentSettings), GetJson(workingSettings), StringComparison.Ordinal);
        }
    }

    private void Awake()
    {
        Initialize();
    }

    private void Start()
    {
        ApplyRuntimeSettings();
    }

    public void Initialize()
    {
        if (initialized)
        {
            return;
        }

        currentSettings = LoadSettings();
        workingSettings = currentSettings.Clone();
        initialized = true;
    }

    public SettingsData BeginEdit()
    {
        EnsureInitialized();
        workingSettings = currentSettings.Clone();
        PreviewSettings();
        WorkingSettingsChanged?.Invoke();
        return workingSettings;
    }

    public void Apply()
    {
        EnsureInitialized();
        workingSettings.Sanitize();
        currentSettings = workingSettings.Clone();
        previewSettings = null;
        Save();
        ApplyRuntimeSettings();
        SettingsApplied?.Invoke();
    }

    public void Cancel()
    {
        EnsureInitialized();
        workingSettings = currentSettings.Clone();
        PreviewSettings();
        WorkingSettingsChanged?.Invoke();
    }

    public void ResetWorkingToDefaults()
    {
        EnsureInitialized();
        workingSettings = SettingsData.CreateDefault();
        PreviewSettings();
        WorkingSettingsChanged?.Invoke();
    }

    public void Reload()
    {
        currentSettings = LoadSettings();
        workingSettings = currentSettings.Clone();
        previewSettings = null;
        initialized = true;
        ApplyRuntimeSettings();
        SettingsApplied?.Invoke();
        WorkingSettingsChanged?.Invoke();
    }

    public void ApplyRuntimeSettings()
    {
        EnsureInitialized();
        SettingsData settings = Runtime;
        ApplyAudioSettings(settings.Audio);
        if (!Application.isPlaying)
        {
            return;
        }

        GraphicsSettingsData graphics = settings.Graphics;
        if (graphics.QualityLevel >= 0)
        {
            int qualityLevel = SettingsBindingCatalog.GetRuntimeQualityLevel(graphics.QualityLevel);
            if (QualitySettings.GetQualityLevel() != qualityLevel)
            {
                QualitySettings.SetQualityLevel(qualityLevel, true);
            }
        }

        // A selected FPS limit must not be overridden by the profile's VSync setting.
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = (int)graphics.FrameRateLimit;

        if (!Application.isEditor)
        {
            FullScreenMode mode = graphics.ScreenMode == GameScreenMode.Windowed
                ? FullScreenMode.Windowed
                : graphics.ScreenMode == GameScreenMode.BorderlessWindow
                    ? FullScreenMode.FullScreenWindow : FullScreenMode.ExclusiveFullScreen;
            if (Screen.width != graphics.ResolutionWidth || Screen.height != graphics.ResolutionHeight ||
                Screen.fullScreenMode != mode)
            {
                Screen.SetResolution(graphics.ResolutionWidth, graphics.ResolutionHeight, mode);
            }
        }

        ApplyBrightness(graphics.Brightness);
    }

    public void PreviewSettings()
    {
        EnsureInitialized();
        workingSettings.Sanitize();
        // Keep live consumers isolated from edits made by stale or rebound UI callbacks.
        previewSettings = workingSettings.Clone();
        ApplyRuntimeSettings();
        SettingsPreviewed?.Invoke();
    }

    public void PreviewAudioSettings()
    {
        EnsureInitialized();
        ApplyAudioSettings(workingSettings.Audio);
    }

    private void ApplyAudioSettings(AudioSettingsData settings)
    {
        AudioManager audio = GameServices.Audio;
        if (audio != null)
        {
            audio.SetVolume(AudioChannel.Master, settings.MasterVolume);
            audio.SetVolume(AudioChannel.Bgm, settings.BgmVolume);
            audio.SetVolume(AudioChannel.Sfx, settings.SfxVolume);
            audio.SetVolume(AudioChannel.Ui, 1f);
            audio.SetVolume(AudioChannel.Ambience, settings.AmbienceVolume);
        }
    }

    private void ApplyBrightness(float brightness)
    {
        if (brightnessOverlay == null && brightness < 1f)
        {
            GameObject overlay = new GameObject("SettingsBrightness", typeof(RectTransform), typeof(Canvas));
            overlay.transform.SetParent(transform, false);
            Canvas canvas = overlay.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = short.MaxValue;

            GameObject panel = new GameObject("Dim", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(overlay.transform, false);
            RectTransform rect = panel.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            brightnessOverlay = panel.GetComponent<Image>();
            brightnessOverlay.raycastTarget = false;
        }

        if (brightnessOverlay != null)
        {
            // Keep the minimum readable so the player can always restore brightness.
            brightnessOverlay.color = new Color(0f, 0f, 0f, (1f - Mathf.Clamp01(brightness)) * 0.6f);
            brightnessOverlay.enabled = brightness < 1f;
        }
    }

    public void DeleteSavedSettings()
    {
        PlayerPrefs.DeleteKey(SettingsPlayerPrefsKey);
        PlayerPrefs.Save();
        Reload();
    }

    private void Save()
    {
        PlayerPrefs.SetString(SettingsPlayerPrefsKey, GetJson(currentSettings));
        PlayerPrefs.Save();
    }

    private SettingsData LoadSettings()
    {
        SettingsData loadedSettings = SettingsData.CreateDefault();
        if (!PlayerPrefs.HasKey(SettingsPlayerPrefsKey))
        {
            return loadedSettings;
        }

        string json = PlayerPrefs.GetString(SettingsPlayerPrefsKey, string.Empty);
        if (string.IsNullOrWhiteSpace(json))
        {
            return loadedSettings;
        }

        try
        {
            JsonUtility.FromJsonOverwrite(json, loadedSettings);
            loadedSettings.Sanitize();
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"Failed to load saved settings. Defaults will be used. {exception.Message}", this);
            loadedSettings = SettingsData.CreateDefault();
        }

        return loadedSettings;
    }

    private void EnsureInitialized()
    {
        if (!initialized)
        {
            Initialize();
        }
    }

    private string GetJson(SettingsData settings)
    {
        return JsonUtility.ToJson(settings);
    }
}
