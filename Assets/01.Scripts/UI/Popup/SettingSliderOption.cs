using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class SettingSliderOption : MonoBehaviour
{
    [SerializeField] private TMP_Text labelText;
    [SerializeField] private TMP_Text valueText;
    [SerializeField] private Slider slider;
    [SerializeField] private Button decreaseButton;
    [SerializeField] private Button increaseButton;
    [SerializeField] private float step = 0.1f;

    private Action<float> onValueChanged;

    public float Value => slider != null ? slider.value : 0f;

    private void Awake()
    {
        if (slider != null)
        {
            slider.onValueChanged.AddListener(HandleSliderValueChanged);
        }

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

    public void Initialize(string label, float initialValue, Action<float> valueChanged)
    {
        if (labelText != null)
        {
            labelText.text = label;
        }

        onValueChanged = valueChanged;
        SetValue(initialValue, false);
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
            slider.value = newValue;
            return;
        }

        slider.SetValueWithoutNotify(newValue);
        RefreshValueText();
    }

    private void AddValue(float delta)
    {
        if (slider == null)
        {
            return;
        }

        SetValue(slider.value + delta);
    }

    private void HandleSliderValueChanged(float newValue)
    {
        RefreshValueText();
        onValueChanged?.Invoke(newValue);
    }

    private void RefreshValueText()
    {
        if (valueText == null || slider == null)
        {
            return;
        }

        valueText.text = Mathf.RoundToInt(slider.normalizedValue * 100f).ToString();
    }
}
