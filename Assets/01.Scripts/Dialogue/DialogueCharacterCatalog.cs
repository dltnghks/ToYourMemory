using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "ToYourMemory/Dialogue/Character Catalog")]
public sealed class DialogueCharacterCatalog : ScriptableObject
{
    [SerializeField] private List<DialogueCharacterDefinition> characters = new List<DialogueCharacterDefinition>();

    public IReadOnlyList<DialogueCharacterDefinition> Characters => characters;

    public DialogueCharacterDefinition FindCharacter(string speakerId)
    {
        if (string.IsNullOrWhiteSpace(speakerId))
        {
            return null;
        }

        DialogueCharacterDefinition result = null;
        foreach (DialogueCharacterDefinition character in characters)
        {
            if (character == null || !string.Equals(character.SpeakerId?.Trim(), speakerId.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (result != null)
            {
                return null;
            }

            result = character;
        }

        return result;
    }

    public bool TryGetConfigurationError(out string error)
    {
        HashSet<string> ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (DialogueCharacterDefinition character in characters)
        {
            if (character == null)
            {
                error = "Character references cannot be empty.";
                return true;
            }

            if (character.TryGetConfigurationError(out error))
            {
                error = character.name + ": " + error;
                return true;
            }

            if (!ids.Add(character.SpeakerId.Trim()))
            {
                error = $"Duplicate SpeakerId: {character.SpeakerId}.";
                return true;
            }
        }

        error = string.Empty;
        return false;
    }

    [ContextMenu("Validate Catalog")]
    private void ValidateCatalog()
    {
        if (TryGetConfigurationError(out string error))
        {
            Debug.LogWarning(error, this);
        }
    }
}
