using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class SettingChoiceOption : MonoBehaviour
{
    [SerializeField] private TMP_Text labelText;
    [SerializeField] private TMP_Text valueText;
    [SerializeField] private Button previousButton;
    [SerializeField] private Button nextButton;
    [SerializeField] private string[] options;
    [SerializeField] private int index;

    private Action<int, string> onValueChanged;

    public int Index => index;
    public string Value => HasOptions ? options[index] : string.Empty;

    private bool HasOptions => options != null && options.Length > 0;

    private void Awake()
    {
        if (previousButton != null)
        {
            previousButton.onClick.AddListener(SelectPrevious);
        }

        if (nextButton != null)
        {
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
        if (valueText == null)
        {
            return;
        }

        valueText.text = Value;
    }
}
