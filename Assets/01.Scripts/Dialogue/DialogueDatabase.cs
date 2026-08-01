using System;
using System.Collections.Generic;
using UnityEngine;

public enum DialoguePresentationType
{
    FixedPanel,
    SpeechBubble
}

public enum DialogueEventTiming
{
    Before,
    After
}

public enum DialogueAnchorOwnerType
{
    WorldObject,
    PuzzleUI,
    NPC,
    Scene
}

public enum DialogueEventType
{
    ShowTutorial,
    AcquireItem,
    RemoveItem,
    SetPlayerControl,
    EnableInteraction,
    DisableInteraction,
    PlayAnimation,
    PlaySound,
    CompletePuzzle,
    RevealClue,
    ChangeScene,
    StartDialogue
}

[CreateAssetMenu(menuName = "ToYourMeomory/Dialogue Database", fileName = "DialogueDatabase")]
public sealed class DialogueDatabase : ScriptableObject
{
    [SerializeField] private List<DialogueGroupAsset> groups = new List<DialogueGroupAsset>();
    [SerializeField] private List<DialogueAnchorDefinition> anchors = new List<DialogueAnchorDefinition>();
    [SerializeField] private List<DialogueEventDefinition> events = new List<DialogueEventDefinition>();

    public IReadOnlyList<DialogueGroupAsset> Groups => groups;
    public IReadOnlyList<DialogueAnchorDefinition> Anchors => anchors;
    public IReadOnlyList<DialogueEventDefinition> Events => events;

    public void ReplaceData(
        List<DialogueGroupAsset> importedGroups,
        List<DialogueAnchorDefinition> importedAnchors,
        List<DialogueEventDefinition> importedEvents)
    {
        groups = importedGroups ?? new List<DialogueGroupAsset>();
        anchors = importedAnchors ?? new List<DialogueAnchorDefinition>();
        events = importedEvents ?? new List<DialogueEventDefinition>();
    }

    public DialogueGroupAsset FindGroup(string groupId)
    {
        return groups.Find(group => group != null && group.GroupId == groupId);
    }

    public DialogueEventDefinition FindEvent(string eventId)
    {
        return events.Find(gameEvent => gameEvent != null && gameEvent.EventId == eventId);
    }
}

[CreateAssetMenu(menuName = "ToYourMeomory/Dialogue Group", fileName = "DialogueGroup")]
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

[Serializable]
public sealed class DialogueLineDefinition
{
    public string DialogueId;
    public string GroupId;
    public int Order;
    public string SpeakerId;
    public LocalizedText Text;
    public string Emotion;
    public string AnchorId;
    public string EventId;
    public DialogueEventTiming EventTiming;
    [TextArea] public string Note;
}

[Serializable]
public sealed class DialogueAnchorDefinition
{
    public string AnchorId;
    public DialogueAnchorOwnerType OwnerType;
    public string OwnerId;
    [TextArea] public string Description;
    [TextArea] public string Note;
}

[Serializable]
public sealed class DialogueEventDefinition
{
    public string EventId;
    public DialogueEventType EventType;
    public string Parameter;
    [TextArea] public string Description;
    [TextArea] public string Note;
}
