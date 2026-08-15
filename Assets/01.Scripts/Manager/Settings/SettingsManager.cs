using System;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class SettingsManager : MonoBehaviour
{
    private const string SettingsPlayerPrefsKey = "ToYourMemory.Settings.v1";

    private SettingsData currentSettings;
    private SettingsData workingSettings;
    private bool initialized;

    public event Action SettingsApplied;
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
        WorkingSettingsChanged?.Invoke();
        return workingSettings;
    }

    public void Apply()
    {
        EnsureInitialized();
        workingSettings.Sanitize();
        currentSettings = workingSettings.Clone();
        Save();
        SettingsApplied?.Invoke();
    }

    public void Cancel()
    {
        EnsureInitialized();
        workingSettings = currentSettings.Clone();
        WorkingSettingsChanged?.Invoke();
    }

    public void ResetWorkingToDefaults()
    {
        EnsureInitialized();
        workingSettings = SettingsData.CreateDefault();
        WorkingSettingsChanged?.Invoke();
    }

    public void Reload()
    {
        currentSettings = LoadSettings();
        workingSettings = currentSettings.Clone();
        initialized = true;
        WorkingSettingsChanged?.Invoke();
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
