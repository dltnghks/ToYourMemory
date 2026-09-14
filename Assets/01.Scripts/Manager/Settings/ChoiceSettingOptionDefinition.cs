using System;
using UnityEngine;

[CreateAssetMenu(menuName = "ToYourMemory/Settings/Choice Option Definition", fileName = "ChoiceSettingOptionDefinition")]
public sealed class ChoiceSettingOptionDefinition : SettingOptionDefinition
{
    [SerializeField] private SettingChoiceSource choiceSource;
    [SerializeField] private string[] choiceOptions = Array.Empty<string>();

    public SettingChoiceSource ChoiceSource => choiceSource;
    public string[] ChoiceOptions => choiceOptions ?? Array.Empty<string>();
}
