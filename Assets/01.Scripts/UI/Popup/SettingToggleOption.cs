using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class SettingToggleOption : MonoBehaviour
{
    [SerializeField, HideInInspector] private SettingOptionId optionId;
    [SerializeField] private ToggleSettingOptionDefinition definition;
    [SerializeField] private TMP_Text labelText;
    [SerializeField] private Button onButton;
    [SerializeField] private Button offButton;
    [SerializeField] private GameObject onSelectedObject;
    [SerializeField] private GameObject offSelectedObject;
    [SerializeField] private Sprite selectedButtonSprite;
    [SerializeField] private Sprite unselectedButtonSprite;
    [SerializeField] private bool value;

    private Action<bool> onValueChanged;

    public ToggleSettingOptionDefinition Definition => definition;
    public SettingOptionId OptionId => definition != null ? definition.OptionId : optionId;
    public bool Value => value;

    private void Awake()
    {
        if (onButton != null)
        {
            UIButtonSound.ConfigureDefault(onButton);
            onButton.onClick.AddListener(() => SetValue(true));
        }

        if (offButton != null)
        {
            UIButtonSound.ConfigureDefault(offButton);
            offButton.onClick.AddListener(() => SetValue(false));
        }

        Refresh();
    }

    public void Initialize(string label, bool initialValue, Action<bool> valueChanged)
    {
        if (labelText != null)
        {
            labelText.text = label;
        }

        onValueChanged = valueChanged;
        SetValue(initialValue, false);
    }

    public void SetDefinition(ToggleSettingOptionDefinition optionDefinition)
    {
        definition = optionDefinition;
        if (definition != null)
        {
            optionId = definition.OptionId;
        }
    }

    public void SetValue(bool newValue)
    {
        SetValue(newValue, true);
    }

    private void SetValue(bool newValue, bool notify)
    {
        value = newValue;
        Refresh();

        if (notify)
        {
            onValueChanged?.Invoke(value);
        }
    }

    private void Refresh()
    {
        RefreshButton(onButton, value);
        RefreshButton(offButton, !value);

        if (onSelectedObject != null)
        {
            onSelectedObject.SetActive(value);
        }

        if (offSelectedObject != null)
        {
            offSelectedObject.SetActive(!value);
        }
    }

    private void RefreshButton(Button button, bool selected)
    {
        Sprite sprite = selected ? selectedButtonSprite : unselectedButtonSprite;
        if (button != null && button.image != null && sprite != null)
        {
            button.image.sprite = sprite;
        }
    }
}
