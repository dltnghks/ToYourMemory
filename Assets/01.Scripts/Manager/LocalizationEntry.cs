using System;
using UnityEngine;

[Serializable]
public sealed class LocalizationEntry
{
    [SerializeField] private string key;
    [TextArea]
    [SerializeField] private string korean;
    [TextArea]
    [SerializeField] private string english;

    public string Key => key;

    public string GetValue(string language)
    {
        if (string.Equals(language, "en", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(english))
        {
            return english;
        }

        return !string.IsNullOrWhiteSpace(korean) ? korean : english;
    }
}
