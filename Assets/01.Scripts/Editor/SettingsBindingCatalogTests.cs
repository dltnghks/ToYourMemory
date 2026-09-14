using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public sealed class SettingsBindingCatalogTests
{
    private const string ChoiceOptionsFolder = "Assets/08.ScriptableObjects/UI/Settings/Options/Choice";
    private const string PopupPrefabPath = "Assets/04.Prefabs/UI/Popup/UISetting/UISetting.prefab";

    [Test]
    public void UISettingPopup_AllRowsReferenceMatchingDefinitions()
    {
        GameObject popup = PrefabUtility.LoadPrefabContents(PopupPrefabPath);
        HashSet<SettingOptionId> optionIds = new HashSet<SettingOptionId>();

        try
        {
            Assert.IsTrue(typeof(SettingOptionDefinition).IsAbstract);

            foreach (SettingChoiceOption option in popup.GetComponentsInChildren<SettingChoiceOption>(true))
            {
                Assert.IsNotNull(option.Definition, option.name);
                Assert.AreEqual(option.OptionId, option.Definition.OptionId, option.name);
                optionIds.Add(option.OptionId);
            }

            foreach (SettingSliderOption option in popup.GetComponentsInChildren<SettingSliderOption>(true))
            {
                Assert.IsNotNull(option.Definition, option.name);
                Assert.AreEqual(option.OptionId, option.Definition.OptionId, option.name);
                optionIds.Add(option.OptionId);
            }

            foreach (SettingToggleOption option in popup.GetComponentsInChildren<SettingToggleOption>(true))
            {
                Assert.IsNotNull(option.Definition, option.name);
                Assert.AreEqual(option.OptionId, option.Definition.OptionId, option.name);
                optionIds.Add(option.OptionId);
            }
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(popup);
        }

        Assert.AreEqual(Enum.GetValues(typeof(SettingOptionId)).Length - 1, optionIds.Count);
    }

    [Test]
    public void SettingsBindingCatalog_MapsSupportedValuesAndQualityChoices()
    {
        SettingsData settings = SettingsData.CreateDefault();

        Assert.IsTrue(SettingsBindingCatalog.TryCreateChoiceBinding(SettingOptionId.DialogueSpeed,
            settings, out int dialogueIndex, out Action<int> setDialogueSpeed));
        Assert.AreEqual((int)DialogueSpeed.Normal, dialogueIndex);
        setDialogueSpeed((int)DialogueSpeed.Fast);
        Assert.AreEqual(DialogueSpeed.Fast, settings.Game.DialogueSpeed);

        Assert.IsTrue(SettingsBindingCatalog.TryCreateSliderBinding(SettingOptionId.MasterVolume,
            settings, out float volume, out Action<float> setVolume));
        Assert.AreEqual(1f, volume);
        setVolume(0.3f);
        Assert.AreEqual(0.3f, settings.Audio.MasterVolume);

        ChoiceSettingOptionDefinition qualityDefinition = AssetDatabase.LoadAssetAtPath<ChoiceSettingOptionDefinition>(
            ChoiceOptionsFolder + "/QualityLevel.asset");
        Assert.IsNotNull(qualityDefinition);
        CollectionAssert.AreEqual(QualitySettings.names, SettingsBindingCatalog.GetChoiceOptions(qualityDefinition));
    }
}
