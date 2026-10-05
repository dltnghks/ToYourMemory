using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "ToYourMemory/Dialogue/Character")]
public sealed class DialogueCharacterDefinition : ScriptableObject
{
    [SerializeField] private string speakerId;
    [SerializeField] private string displayName;
    [SerializeField] private Sprite defaultPortrait;
    [SerializeField] private List<EmotionPortrait> emotionPortraits = new List<EmotionPortrait>();

    public string SpeakerId => speakerId;
    public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? speakerId : displayName;

    public Sprite GetPortrait(string emotion)
    {
        string key = string.IsNullOrWhiteSpace(emotion) ? "normal" : emotion.Trim();
        Sprite portrait = null;
        bool found = false;
        foreach (EmotionPortrait entry in emotionPortraits)
        {
            if (entry == null || !string.Equals(entry.Emotion?.Trim(), key, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (found)
            {
                return defaultPortrait;
            }

            found = true;
            portrait = entry.Portrait;
        }

        return portrait != null ? portrait : defaultPortrait;
    }

    public bool TryGetConfigurationError(out string error)
    {
        if (string.IsNullOrWhiteSpace(speakerId))
        {
            error = "SpeakerId is required.";
            return true;
        }

        HashSet<string> emotions = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (EmotionPortrait entry in emotionPortraits)
        {
            if (entry == null || string.IsNullOrWhiteSpace(entry.Emotion))
            {
                error = "Emotion entries require a key.";
                return true;
            }

            if (!emotions.Add(entry.Emotion.Trim()))
            {
                error = $"Duplicate emotion: {entry.Emotion}.";
                return true;
            }
        }

        error = string.Empty;
        return false;
    }

    [ContextMenu("Validate Character")]
    private void ValidateCharacter()
    {
        if (TryGetConfigurationError(out string error))
        {
            Debug.LogWarning(error, this);
        }
    }

    [Serializable]
    public sealed class EmotionPortrait
    {
        [SerializeField] private string emotion;
        [SerializeField] private Sprite portrait;

        public string Emotion => emotion;
        public Sprite Portrait => portrait;
    }
}
