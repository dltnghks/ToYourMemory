using UnityEngine;

public abstract class SettingOptionDefinition : ScriptableObject
{
    [SerializeField] private SettingOptionId optionId;
    [SerializeField] private string displayName;
    [SerializeField] private bool isAvailable = true;
    [SerializeField] private string unavailableMessage = "준비 중";

    public SettingOptionId OptionId => optionId;
    public bool IsAvailable => isAvailable;
    public string DisplayName => isAvailable || string.IsNullOrWhiteSpace(unavailableMessage)
        ? displayName
        : $"{displayName} ({unavailableMessage})";
}
