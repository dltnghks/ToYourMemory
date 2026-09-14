public readonly struct DialogueEffectContext
{
    public DialogueEffectContext(
        DialogueEventDefinition gameEvent,
        DialogueGroupAsset group,
        string dialogueId,
        int sessionId,
        DialogueEventTiming timing)
    {
        Event = gameEvent;
        Group = group;
        DialogueId = dialogueId;
        SessionId = sessionId;
        Timing = timing;
    }

    public DialogueEventDefinition Event { get; }
    public DialogueGroupAsset Group { get; }
    public string DialogueId { get; }
    public int SessionId { get; }
    public DialogueEventTiming Timing { get; }
}