using System;
using UnityEngine;

[Serializable]
public sealed class GameSettingsData
{
    [SerializeField] private string language = "ko";
    [SerializeField] private bool autoSave = true;
    [SerializeField] private bool autoHint = true;
    [SerializeField] private bool outlineEffects = true;
    [SerializeField] private bool showProgressPath = true;
    [SerializeField] private DialogueSpeed dialogueSpeed = DialogueSpeed.Normal;

    public string Language
    {
        get => language;
        set => language = string.IsNullOrWhiteSpace(value) ? "ko" : value;
    }

    public bool AutoSave
    {
        get => autoSave;
        set => autoSave = value;
    }

    public bool AutoHint
    {
        get => autoHint;
        set => autoHint = value;
    }

    public bool OutlineEffects
    {
        get => outlineEffects;
        set => outlineEffects = value;
    }

    public bool ShowProgressPath
    {
        get => showProgressPath;
        set => showProgressPath = value;
    }

    public DialogueSpeed DialogueSpeed
    {
        get => dialogueSpeed;
        set => dialogueSpeed = value;
    }
}
