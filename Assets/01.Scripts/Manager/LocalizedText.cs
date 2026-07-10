using System;
using UnityEngine;

[Serializable]
public struct LocalizedText
{
    [SerializeField] private string key;
    [TextArea]
    [SerializeField] private string fallback;

    public LocalizedText(string key, string fallback)
    {
        this.key = key;
        this.fallback = fallback;
    }

    public string Key => key;
    public string Fallback => fallback;
    public bool HasKey => !string.IsNullOrWhiteSpace(key);
    public bool IsEmpty => string.IsNullOrWhiteSpace(key) && string.IsNullOrWhiteSpace(fallback);

    public string GetFallback()
    {
        if (!string.IsNullOrWhiteSpace(fallback))
        {
            return fallback;
        }

        return string.IsNullOrWhiteSpace(key) ? string.Empty : key;
    }

    public static implicit operator LocalizedText(string fallback)
    {
        return new LocalizedText(string.Empty, fallback);
    }
}
