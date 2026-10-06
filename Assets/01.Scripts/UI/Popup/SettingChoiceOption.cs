using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class SettingChoiceOption : MonoBehaviour
{
    [SerializeField, HideInInspector] private SettingOptionId optionId;
    [SerializeField] private ChoiceSettingOptionDefinition definition;
    [SerializeField] private TMP_Text labelText;
    [SerializeField] private TMP_Text valueText;
    [SerializeField] private Button previousButton;
    [SerializeField] private Button nextButton;
    [SerializeField] private string[] options;
    [SerializeField] private int index;
    [SerializeField] private Image[] levelIndicators;
    [SerializeField] private Sprite activeLevelSprite;
    [SerializeField] private Sprite inactiveLevelSprite;

    private Action<int, string> onValueChanged;

    public ChoiceSettingOptionDefinition Definition => definition;
    public SettingOptionId OptionId => definition != null ? definition.OptionId : optionId;
    public int Index => index;
    public string Value => HasOptions ? options[index] : string.Empty;

    private bool HasOptions => options != null && options.Length > 0;

    private void Awake()
    {
        if (previousButton != null)
        {
            UIButtonSound.ConfigureDefault(previousButton);
            previousButton.onClick.AddListener(SelectPrevious);
        }

        if (nextButton != null)
        {
            UIButtonSound.ConfigureDefault(nextButton);
            nextButton.onClick.AddListener(SelectNext);
        }

        Refresh();
    }

    public void Initialize(string label, string[] optionValues, int initialIndex, Action<int, string> valueChanged)
    {
        if (labelText != null)
        {
            labelText.text = label;
        }

        options = optionValues;
        onValueChanged = valueChanged;
        SetIndex(initialIndex, false);
    }

    public void SetDefinition(ChoiceSettingOptionDefinition optionDefinition)
    {
        definition = optionDefinition;
        if (definition != null)
        {
            optionId = definition.OptionId;
        }
    }

    public void SelectPrevious()
    {
        SetIndex(index - 1, true);
    }

    public void SelectNext()
    {
        SetIndex(index + 1, true);
    }

    private void SetIndex(int newIndex, bool notify)
    {
        if (!HasOptions)
        {
            index = 0;
            Refresh();
            return;
        }

        index = (newIndex % options.Length + options.Length) % options.Length;
        Refresh();

        if (notify)
        {
            onValueChanged?.Invoke(index, Value);
        }
    }

    private void Refresh()
    {
        if (levelIndicators != null)
        {
            for (int i = 0; i < levelIndicators.Length; i++)
            {
                if (levelIndicators[i] == null)
                {
                    continue;
                }

                bool isVisible = HasOptions && i < options.Length;
                levelIndicators[i].gameObject.SetActive(isVisible);
                if (!isVisible)
                {
                    continue;
                }

                Sprite levelSprite = i == index ? activeLevelSprite : inactiveLevelSprite;
                if (levelSprite != null)
                {
                    levelIndicators[i].sprite = levelSprite;
                }

                levelIndicators[i].color = Color.white;
            }
        }

        if (valueText == null)
        {
            return;
        }

        valueText.text = Value;
    }
}
