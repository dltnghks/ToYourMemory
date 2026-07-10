using System;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class LocalizationManager : MonoBehaviour
{
    [SerializeField] private string currentLanguage = "ko";
    [SerializeField] private List<LocalizationEntry> entries = new List<LocalizationEntry>();

    private readonly Dictionary<string, string> table = new Dictionary<string, string>();
    private bool initialized;

    public string CurrentLanguage => currentLanguage;

    public static string ResolveText(LocalizedText text)
    {
        LocalizationManager localization = GameServices.Localization;
        return localization != null ? localization.Resolve(text) : text.GetFallback();
    }

    public static string ResolveText(LocalizedText text, string fallbackOverride)
    {
        if (text.IsEmpty)
        {
            return string.IsNullOrWhiteSpace(fallbackOverride) ? string.Empty : fallbackOverride;
        }

        return ResolveText(text);
    }

    public static string FormatText(LocalizedText text, params object[] args)
    {
        LocalizationManager localization = GameServices.Localization;
        if (localization != null)
        {
            return localization.Format(text, args);
        }

        string format = text.GetFallback();
        if (args == null || args.Length == 0)
        {
            return format;
        }

        try
        {
            return string.Format(format, args);
        }
        catch (FormatException)
        {
            return format;
        }
    }

    private void Awake()
    {
        RebuildTable();
    }

    public string Resolve(LocalizedText text)
    {
        if (!initialized)
        {
            RebuildTable();
        }

        if (text.HasKey && table.TryGetValue(text.Key, out string value) && !string.IsNullOrWhiteSpace(value))
        {
            return value;
        }

        return text.GetFallback();
    }

    public string Format(LocalizedText text, params object[] args)
    {
        string format = Resolve(text);
        if (args == null || args.Length == 0)
        {
            return format;
        }

        try
        {
            return string.Format(format, args);
        }
        catch (FormatException exception)
        {
            Debug.LogWarning($"Localization format failed for key '{text.Key}': {exception.Message}", this);
            return format;
        }
    }

    public void SetLanguage(string language)
    {
        currentLanguage = string.IsNullOrWhiteSpace(language) ? "ko" : language;
        RebuildTable();
    }

    private void RebuildTable()
    {
        table.Clear();
        for (int i = 0; i < entries.Count; i++)
        {
            LocalizationEntry entry = entries[i];
            if (entry == null || string.IsNullOrWhiteSpace(entry.Key))
            {
                continue;
            }

            table[entry.Key] = entry.GetValue(currentLanguage);
        }

        initialized = true;
    }
}
