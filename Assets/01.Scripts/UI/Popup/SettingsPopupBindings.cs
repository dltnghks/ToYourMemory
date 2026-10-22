using System;
using UnityEngine;

public static class SettingsPopupBindings
{
    public static void Bind(UISettingPopup popup, SettingsData settings)
    {
        foreach (SettingChoiceOption option in popup.GetComponentsInChildren<SettingChoiceOption>(true))
        {
            BindChoice(popup, option, settings);
        }

        foreach (SettingSliderOption option in popup.GetComponentsInChildren<SettingSliderOption>(true))
        {
            BindSlider(popup, option, settings);
        }

        foreach (SettingToggleOption option in popup.GetComponentsInChildren<SettingToggleOption>(true))
        {
            BindToggle(popup, option, settings);
        }
    }

    private static void BindChoice(UISettingPopup popup, SettingChoiceOption option, SettingsData settings)
    {
        ChoiceSettingOptionDefinition definition = option.Definition;
        if (definition == null)
        {
            DisableMissingDefinition(option);
            return;
        }

        string[] choices = SettingsBindingCatalog.GetChoiceOptions(definition);
        int index = 0;
        Action<int> valueChanged = null;
        bool hasBinding = choices.Length > 0
            && SettingsBindingCatalog.IsChoiceOptionCountSupported(definition.OptionId, choices.Length)
            && SettingsBindingCatalog.TryCreateChoiceBinding(definition.OptionId, settings, out index, out valueChanged);

        if (!hasBinding)
        {
            index = 0;
            valueChanged = null;
            LogMissingBinding(definition, option);
        }

        option.Initialize(definition.DisplayName, choices, index,
            valueChanged == null ? null : (selectedIndex, _) =>
            {
                valueChanged(selectedIndex);
                popup.HighlightOption(option);
            });
        SetAvailable(option, definition.IsAvailable && hasBinding);
    }

    private static void BindSlider(UISettingPopup popup, SettingSliderOption option, SettingsData settings)
    {
        SliderSettingOptionDefinition definition = option.Definition;
        if (definition == null)
        {
            DisableMissingDefinition(option);
            return;
        }

        option.SetRange(definition.MinimumValue, definition.MaximumValue, definition.Step);
        bool hasBinding = SettingsBindingCatalog.TryCreateSliderBinding(definition.OptionId, settings,
            out float initialValue, out Action<float> valueChanged);
        if (!hasBinding)
        {
            initialValue = definition.MinimumValue;
            LogMissingBinding(definition, option);
        }

        option.Initialize(definition.DisplayName, initialValue, valueChanged == null ? null : value =>
        {
            valueChanged(value);
            if (definition.OptionId == SettingOptionId.MasterVolume ||
                definition.OptionId == SettingOptionId.BgmVolume ||
                definition.OptionId == SettingOptionId.SfxVolume)
            {
                popup.PreviewAudioSettings();
            }
            popup.HighlightOption(option);
        });
        SetAvailable(option, definition.IsAvailable && hasBinding);
    }

    private static void BindToggle(UISettingPopup popup, SettingToggleOption option, SettingsData settings)
    {
        ToggleSettingOptionDefinition definition = option.Definition;
        if (definition == null)
        {
            DisableMissingDefinition(option);
            return;
        }

        bool hasBinding = SettingsBindingCatalog.TryCreateToggleBinding(definition.OptionId, settings,
            out bool initialValue, out Action<bool> valueChanged);
        if (!hasBinding)
        {
            initialValue = false;
            LogMissingBinding(definition, option);
        }

        option.Initialize(definition.DisplayName, initialValue, valueChanged == null ? null : value =>
        {
            valueChanged(value);
            popup.HighlightOption(option);
        });
        SetAvailable(option, definition.IsAvailable && hasBinding);
    }

    private static void DisableMissingDefinition(Component option)
    {
        Debug.LogError($"{option.name} requires its dedicated setting option definition.", option);
        SetAvailable(option, false);
    }

    private static void LogMissingBinding(SettingOptionDefinition definition, Component option)
    {
        if (definition.IsAvailable)
        {
            Debug.LogError($"{definition.name} is enabled but has no compatible settings binding.", option);
        }
    }

    private static void SetAvailable(Component option, bool available)
    {
        foreach (TMPro.TMP_Text text in option.GetComponentsInChildren<TMPro.TMP_Text>(true))
        {
            if (text.name == "ElementTitle")
            {
                text.fontSizeMax = text.fontSize;
                text.fontSizeMin = 18f;
                text.enableAutoSizing = true;
                text.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
            }
        }

        foreach (UnityEngine.UI.Selectable control in option.GetComponentsInChildren<UnityEngine.UI.Selectable>(true))
        {
            control.interactable = available;
        }
    }
}
