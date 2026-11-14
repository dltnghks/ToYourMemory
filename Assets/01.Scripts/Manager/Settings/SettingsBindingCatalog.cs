using System;
using System.Collections.Generic;
using UnityEngine;

public static class SettingsBindingCatalog
{
    private static readonly string[] QualityProfileNames = { "Low", "Medium", "High" };

    private static readonly FrameRateLimit[] FrameRates =
    {
        FrameRateLimit.Unlimited, FrameRateLimit.Fps30, FrameRateLimit.Fps60, FrameRateLimit.Fps120
    };

    private static readonly Dictionary<SettingOptionId, ChoiceAccessor> ChoiceAccessors =
        new Dictionary<SettingOptionId, ChoiceAccessor>
        {
            {
                SettingOptionId.DialogueSpeed,
                new ChoiceAccessor(
                    settings => (int)settings.Game.DialogueSpeed,
                    (settings, index) => settings.Game.DialogueSpeed = (DialogueSpeed)index,
                    3)
            },
            {
                SettingOptionId.ScreenMode,
                new ChoiceAccessor(
                    settings => (int)settings.Graphics.ScreenMode,
                    (settings, index) => settings.Graphics.ScreenMode = (GameScreenMode)index,
                    3)
            },
            {
                SettingOptionId.QualityLevel,
                new ChoiceAccessor(
                    settings => settings.Graphics.QualityLevel < 0
                        ? GetCurrentQualityChoiceIndex()
                        : settings.Graphics.QualityLevel,
                    (settings, index) => settings.Graphics.QualityLevel = index,
                    QualityProfileNames.Length)
            },
            {
                SettingOptionId.FrameRateLimit,
                new ChoiceAccessor(
                    settings => Array.IndexOf(FrameRates, settings.Graphics.FrameRateLimit),
                    (settings, index) =>
                    {
                        if (index >= 0 && index < FrameRates.Length)
                        {
                            settings.Graphics.FrameRateLimit = FrameRates[index];
                        }
                    },
                    FrameRates.Length)
            },
            {
                SettingOptionId.FontSize,
                new ChoiceAccessor(
                    settings => (int)settings.Accessibility.FontSize,
                    (settings, index) => settings.Accessibility.FontSize = (FontSizeLevel)index,
                    3)
            }
        };

    private static readonly Dictionary<SettingOptionId, SliderAccessor> SliderAccessors =
        new Dictionary<SettingOptionId, SliderAccessor>
        {
            { SettingOptionId.MasterVolume, new SliderAccessor(settings => settings.Audio.MasterVolume, (settings, value) => settings.Audio.MasterVolume = value) },
            { SettingOptionId.BgmVolume, new SliderAccessor(settings => settings.Audio.BgmVolume, (settings, value) => settings.Audio.BgmVolume = value) },
            { SettingOptionId.SfxVolume, new SliderAccessor(settings => settings.Audio.SfxVolume, (settings, value) => settings.Audio.SfxVolume = value) },
            { SettingOptionId.Brightness, new SliderAccessor(settings => settings.Graphics.Brightness, (settings, value) => settings.Graphics.Brightness = value) },
            { SettingOptionId.MouseSensitivity, new SliderAccessor(settings => settings.Control.MouseSensitivity, (settings, value) => settings.Control.MouseSensitivity = value) },
            { SettingOptionId.CameraZoomSpeed, new SliderAccessor(settings => settings.Control.CameraZoomSpeed, (settings, value) => settings.Control.CameraZoomSpeed = value) }
        };

    public static string[] GetChoiceOptions(ChoiceSettingOptionDefinition definition)
    {
        if (definition == null)
        {
            return Array.Empty<string>();
        }

        return definition.ChoiceSource == SettingChoiceSource.QualityLevels
            ? QualitySettings.names
            : definition.ChoiceOptions;
    }

    public static int GetRuntimeQualityLevel(int choiceIndex)
    {
        choiceIndex = Mathf.Clamp(choiceIndex, 0, QualityProfileNames.Length - 1);
        string[] names = QualitySettings.names;
        int profileIndex = Array.FindIndex(names,
            name => string.Equals(name, QualityProfileNames[choiceIndex], StringComparison.Ordinal));
        return profileIndex >= 0 ? profileIndex : Mathf.Clamp(choiceIndex, 0, names.Length - 1);
    }

    private static int GetCurrentQualityChoiceIndex()
    {
        string currentName = QualitySettings.names[QualitySettings.GetQualityLevel()];
        int choiceIndex = Array.IndexOf(QualityProfileNames, currentName);
        if (choiceIndex >= 0)
        {
            return choiceIndex;
        }

        return string.Equals(currentName, "Mobile", StringComparison.Ordinal) ? 0 : 1;
    }

    public static bool TryCreateChoiceBinding(SettingOptionId optionId, SettingsData settings,
        out int initialIndex, out Action<int> valueChanged)
    {
        if (ChoiceAccessors.TryGetValue(optionId, out ChoiceAccessor accessor))
        {
            initialIndex = accessor.GetValue(settings);
            valueChanged = index => accessor.SetValue(settings, index);
            return true;
        }

        initialIndex = 0;
        valueChanged = null;
        return false;
    }

    public static bool IsChoiceOptionCountSupported(SettingOptionId optionId, int optionCount)
    {
        return ChoiceAccessors.TryGetValue(optionId, out ChoiceAccessor accessor)
            && (accessor.OptionCount == 0 || accessor.OptionCount == optionCount);
    }

    public static bool TryCreateSliderBinding(SettingOptionId optionId, SettingsData settings,
        out float initialValue, out Action<float> valueChanged)
    {
        if (SliderAccessors.TryGetValue(optionId, out SliderAccessor accessor))
        {
            initialValue = accessor.GetValue(settings);
            valueChanged = value => accessor.SetValue(settings, value);
            return true;
        }

        initialValue = 0f;
        valueChanged = null;
        return false;
    }

    public static bool TryCreateToggleBinding(SettingOptionId optionId, SettingsData settings,
        out bool initialValue, out Action<bool> valueChanged)
    {
        if (optionId == SettingOptionId.OutlineEffects)
        {
            initialValue = settings.Game.OutlineEffects;
            valueChanged = value => settings.Game.OutlineEffects = value;
            return true;
        }

        if (optionId == SettingOptionId.AutoHint)
        {
            initialValue = settings.Game.AutoHint;
            valueChanged = value => settings.Game.AutoHint = value;
            return true;
        }

        initialValue = false;
        valueChanged = null;
        return false;
    }

    private readonly struct ChoiceAccessor
    {
        private readonly Func<SettingsData, int> getValue;
        private readonly Action<SettingsData, int> setValue;

        public ChoiceAccessor(Func<SettingsData, int> getValue, Action<SettingsData, int> setValue, int optionCount)
        {
            this.getValue = getValue;
            this.setValue = setValue;
            OptionCount = optionCount;
        }

        public int OptionCount { get; }

        public int GetValue(SettingsData settings)
        {
            return getValue(settings);
        }

        public void SetValue(SettingsData settings, int value)
        {
            setValue(settings, value);
        }
    }

    private readonly struct SliderAccessor
    {
        private readonly Func<SettingsData, float> getValue;
        private readonly Action<SettingsData, float> setValue;

        public SliderAccessor(Func<SettingsData, float> getValue, Action<SettingsData, float> setValue)
        {
            this.getValue = getValue;
            this.setValue = setValue;
        }

        public float GetValue(SettingsData settings)
        {
            return getValue(settings);
        }

        public void SetValue(SettingsData settings, float value)
        {
            setValue(settings, value);
        }
    }
}
