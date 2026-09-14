using UnityEngine;

[CreateAssetMenu(menuName = "ToYourMemory/Settings/Slider Option Definition", fileName = "SliderSettingOptionDefinition")]
public sealed class SliderSettingOptionDefinition : SettingOptionDefinition
{
    [SerializeField] private float minimumValue;
    [SerializeField] private float maximumValue = 1f;
    [SerializeField] private float step = 0.1f;

    public float MinimumValue => minimumValue;
    public float MaximumValue => Mathf.Max(minimumValue, maximumValue);
    public float Step => Mathf.Max(0.01f, step);
}
