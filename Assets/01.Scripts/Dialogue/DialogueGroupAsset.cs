using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "ToYourMemory/Dialogue Group", fileName = "DialogueGroup")]
public sealed class DialogueGroupAsset : ScriptableObject
{
    [SerializeField] private string groupId;
    [SerializeField] private DialoguePresentationType presentationType;
    [SerializeField] private bool pauseGame;
    [TextArea, SerializeField] private string note;
    [SerializeField] private List<DialogueLineDefinition> lines = new List<DialogueLineDefinition>();

    public string GroupId => groupId;
    public DialoguePresentationType PresentationType => presentationType;
    public bool PauseGame => pauseGame;
    public string Note => note;
    public IReadOnlyList<DialogueLineDefinition> Lines => lines;

    public void ReplaceData(string id, DialoguePresentationType type, bool shouldPause, string groupNote, List<DialogueLineDefinition> groupLines)
    {
        groupId = id;
        presentationType = type;
        pauseGame = shouldPause;
        note = groupNote;
        lines = groupLines ?? new List<DialogueLineDefinition>();
    }
}

