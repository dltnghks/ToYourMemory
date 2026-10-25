using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class SettingSliderOption : MonoBehaviour
{
    private const float SliderSoundInterval = 0.1f;

    [SerializeField, HideInInspector] private SettingOptionId optionId;
    [SerializeField] private SliderSettingOptionDefinition definition;
    [SerializeField] private TMP_Text labelText;
    [SerializeField] private TMP_Text valueText;
    [SerializeField] private Slider slider;
    [SerializeField] private Button decreaseButton;
    [SerializeField] private Button increaseButton;
    [SerializeField] private float step = 0.1f;

    private Action<float> onValueChanged;
    private float previousValue;
    private float nextSoundTime;
    private bool settingValue;

    public SliderSettingOptionDefinition Definition => definition;
    public SettingOptionId OptionId => definition != null ? definition.OptionId : optionId;
    public float Value => slider != null ? slider.value : 0f;

    private void Awake()
    {
        if (slider != null)
        {
            previousValue = slider.value;
            slider.onValueChanged.AddListener(HandleSliderValueChanged);
        }

        UIButtonSound.Configure(decreaseButton, SoundId.None);
        UIButtonSound.Configure(increaseButton, SoundId.None);

        if (decreaseButton != null)
        {
            decreaseButton.onClick.AddListener(() => AddValue(-step));
        }

        if (increaseButton != null)
        {
            increaseButton.onClick.AddListener(() => AddValue(step));
        }

        RefreshValueText();
    }

    private void OnEnable()
    {
        nextSoundTime = 0f;
    }

    public void Initialize(string label, float initialValue, Action<float> valueChanged)
    {
        if (labelText != null)
        {
            labelText.text = label;
        }

        onValueChanged = valueChanged;
        SetValue(initialValue, false);
    }

    public void SetDefinition(SliderSettingOptionDefinition optionDefinition)
    {
        definition = optionDefinition;
        if (definition != null)
        {
            optionId = definition.OptionId;
        }
    }

    public void SetRange(float minimumValue, float maximumValue, float valueStep)
    {
        step = Mathf.Max(0.01f, valueStep);
        if (slider == null)
        {
            return;
        }

        bool wasSettingValue = settingValue;
        settingValue = true;
        try
        {
            slider.minValue = minimumValue;
            slider.maxValue = Mathf.Max(minimumValue, maximumValue);
        }
        finally
        {
            settingValue = wasSettingValue;
            previousValue = slider.value;
        }
    }

    public void SetValue(float newValue)
    {
        SetValue(newValue, true);
    }

    private void SetValue(float newValue, bool notify)
    {
        if (slider == null)
        {
            return;
        }

        if (notify)
        {
            bool wasSettingValue = settingValue;
            settingValue = true;
            try
            {
                slider.value = newValue;
            }
            finally
            {
                settingValue = wasSettingValue;
                previousValue = slider.value;
            }

            return;
        }

        slider.SetValueWithoutNotify(newValue);
        previousValue = slider.value;
        RefreshValueText();
    }

    private void AddValue(float delta)
    {
        if (slider == null)
        {
            return;
        }

        slider.value += delta;
    }

    private void HandleSliderValueChanged(float newValue)
    {
        int previousDisplayedValue = GetDisplayedValue(previousValue);
        int displayedValue = GetDisplayedValue(newValue);
        float delta = newValue - previousValue;
        previousValue = newValue;
        RefreshValueText();
        onValueChanged?.Invoke(newValue);

        if (!settingValue && previousDisplayedValue != displayedValue &&
            !Mathf.Approximately(delta, 0f) && Time.unscaledTime >= nextSoundTime && GameServices.Audio != null)
        {
            nextSoundTime = Time.unscaledTime + SliderSoundInterval;
            GameServices.Audio.Play(delta > 0f ? SoundId.UiSliderIncrease : SoundId.UiSliderDecrease);
        }
    }

    private int GetDisplayedValue(float value)
    {
        return slider != null
            ? Mathf.RoundToInt(Mathf.InverseLerp(slider.minValue, slider.maxValue, value) * 100f)
            : 0;
    }

    private void RefreshValueText()
    {
        if (valueText == null || slider == null)
        {
            return;
        }

        valueText.text = GetDisplayedValue(slider.value).ToString();
    }
}
