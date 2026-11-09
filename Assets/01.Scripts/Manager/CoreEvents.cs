using UnityEngine;

public readonly struct GameStateChangedEvent
{
    public GameStateChangedEvent(GameState previousState, GameState currentState)
    {
        PreviousState = previousState;
        CurrentState = currentState;
    }

    public GameState PreviousState { get; }
    public GameState CurrentState { get; }
}

public readonly struct PopupStackChangedEvent
{
    public PopupStackChangedEvent(UIManager manager)
    {
        Manager = manager;
    }

    public UIManager Manager { get; }
}

public readonly struct ChapterLoadRequestedEvent
{
    public ChapterLoadRequestedEvent(ChapterId chapterId, SceneId sceneId, string sceneName)
        : this(chapterId, sceneId, sceneName, ChapterEntryMode.Travel)
    {
    }

    public ChapterLoadRequestedEvent(ChapterId chapterId, SceneId sceneId, string sceneName, ChapterEntryMode entryMode)
    {
        ChapterId = chapterId;
        SceneId = sceneId;
        SceneName = sceneName;
        EntryMode = entryMode;
    }

    public ChapterId ChapterId { get; }
    public SceneId SceneId { get; }
    public string SceneName { get; }
    public ChapterEntryMode EntryMode { get; }
}

public readonly struct ChapterCompletedEvent
{
    public ChapterCompletedEvent(ChapterId chapterId)
    {
        ChapterId = chapterId;
    }

    public ChapterId ChapterId { get; }
}

public readonly struct EndingRequestedEvent
{
    public EndingRequestedEvent(string endingId)
    {
        EndingId = endingId;
    }

    public string EndingId { get; }
}

public readonly struct InteractionTargetChangedEvent
{
    public InteractionTargetChangedEvent(IInteractionTarget target, string prompt, float distance)
    {
        Target = target;
        Prompt = prompt;
        Distance = distance;
    }

    public IInteractionTarget Target { get; }
    public string Prompt { get; }
    public float Distance { get; }
}

public readonly struct InteractionBlockedEvent
{
    public InteractionBlockedEvent(string message)
    {
        Message = message;
    }

    public string Message { get; }
}

public readonly struct FlowObjectInteractedEvent
{
    public FlowObjectInteractedEvent(
        FlowObjectDefinition objectDefinition,
        FlowInteractionType interactionType,
        GameObject source,
        GameObject actor)
    {
        ObjectDefinition = objectDefinition;
        InteractionType = interactionType;
        Source = source;
        Actor = actor;
    }

    public FlowObjectDefinition ObjectDefinition { get; }
    public FlowInteractionType InteractionType { get; }
    public GameObject Source { get; }
    public GameObject Actor { get; }
}

public readonly struct InventoryChangedEvent
{
    public InventoryChangedEvent(InventoryManager inventory)
    {
        Inventory = inventory;
    }

    public InventoryManager Inventory { get; }
}

public readonly struct ItemQuantityChangedEvent
{
    public ItemQuantityChangedEvent(ItemDefinition item, int quantity)
    {
        Item = item;
        Quantity = quantity;
    }

    public ItemDefinition Item { get; }
    public int Quantity { get; }
}

public readonly struct ItemAcquiredEvent
{
    public ItemAcquiredEvent(ItemDefinition item, int quantity)
        : this(item, quantity, null)
    {
    }

    public ItemAcquiredEvent(ItemDefinition item, int quantity, UnityEngine.Object source)
    {
        Item = item;
        Quantity = quantity;
        Source = source;
    }

    public ItemDefinition Item { get; }
    public int Quantity { get; }
    public UnityEngine.Object Source { get; }
}

public readonly struct PuzzleStartedEvent
{
    public PuzzleStartedEvent(PuzzleController puzzle, PuzzleDefinition definition)
    {
        Puzzle = puzzle;
        Definition = definition;
    }

    public PuzzleController Puzzle { get; }
    public PuzzleDefinition Definition { get; }
    public string PuzzleId => Definition != null ? Definition.PuzzleId : Puzzle != null ? Puzzle.PuzzleId : null;
}

public readonly struct PuzzleCompletedEvent
{
    public PuzzleCompletedEvent(PuzzleController puzzle, PuzzleDefinition definition)
    {
        Puzzle = puzzle;
        Definition = definition;
    }

    public PuzzleController Puzzle { get; }
    public PuzzleDefinition Definition { get; }
    public string PuzzleId => Definition != null ? Definition.PuzzleId : Puzzle != null ? Puzzle.PuzzleId : null;
}

public readonly struct PuzzleRewardedEvent
{
    public PuzzleRewardedEvent(PuzzleController puzzle, string puzzleId)
    {
        Puzzle = puzzle;
        PuzzleId = puzzleId;
    }

    public PuzzleController Puzzle { get; }
    public string PuzzleId { get; }
}
public readonly struct PuzzleStateChangedEvent
{
    public PuzzleStateChangedEvent(PuzzleController puzzle, PuzzleState previousState, PuzzleState currentState)
    {
        Puzzle = puzzle;
        PreviousState = previousState;
        CurrentState = currentState;
    }

    public PuzzleController Puzzle { get; }
    public PuzzleState PreviousState { get; }
    public PuzzleState CurrentState { get; }
}


public readonly struct DialogueStartRequestedEvent
{
    public DialogueStartRequestedEvent(DialogueGroupAsset group)
        : this(group, DialogueRequestPolicy.Queue)
    {
    }

    public DialogueStartRequestedEvent(DialogueGroupAsset group, DialogueRequestPolicy policy)
    {
        Group = group;
        Policy = policy;
    }

    public DialogueGroupAsset Group { get; }
    public DialogueRequestPolicy Policy { get; }
}

public readonly struct DialogueStartedEvent
{
    public DialogueStartedEvent(int sessionId, DialogueGroupAsset group)
    {
        SessionId = sessionId;
        Group = group;
    }

    public int SessionId { get; }
    public DialogueGroupAsset Group { get; }
}

public readonly struct DialogueEndedEvent
{
    public DialogueEndedEvent(int sessionId, DialogueGroupAsset group, DialogueEndReason reason)
    {
        SessionId = sessionId;
        Group = group;
        Reason = reason;
    }

    public int SessionId { get; }
    public DialogueGroupAsset Group { get; }
    public DialogueEndReason Reason { get; }
}

public readonly struct DialogueFinishedEvent
{
    public DialogueFinishedEvent(DialogueGroupAsset group)
    {
        Group = group;
    }

    public DialogueGroupAsset Group { get; }
}

public readonly struct TutorialCompletedEvent
{
    public TutorialCompletedEvent(TutorialDefinition definition)
    {
        Definition = definition;
    }

    public TutorialDefinition Definition { get; }
}

public readonly struct EventSequenceFinishedEvent
{
    public EventSequenceFinishedEvent(EventSequenceAsset sequence)
    {
        Sequence = sequence;
    }

    public EventSequenceAsset Sequence { get; }
}

public readonly struct FlowProgressChangedEvent
{
    public FlowProgressChangedEvent(FlowProgressManager progress, bool isReset = false)
    {
        Progress = progress;
        IsReset = isReset;
    }

    public FlowProgressManager Progress { get; }
    public bool IsReset { get; }
}

