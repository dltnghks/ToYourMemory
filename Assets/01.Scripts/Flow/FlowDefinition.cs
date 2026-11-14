using System;
using System.Collections.Generic;
using UnityEngine;

public enum FlowInteractionType
{
    Interact,
    OpenPuzzle,
    UseItem,
    AcquireItem
}

public enum FlowTriggerType
{
    ObjectInteracted,
    PuzzleStarted,
    PuzzleCompleted,
    DialogueFinished,
    PuzzleStateChanged,
    SceneStarted,
    TutorialCompleted,
    ChapterCompleted
}

public enum FlowInteractionTiming
{
    BeforeInteraction,
    AfterInteraction
}

public enum FlowCheckResult
{
    Proceed,
    Blocked
}

public enum FlowConditionType
{
    PuzzleState,
    FlagValue,
    PuzzleCompleted,
    ItemOwned,
    Custom,
    PuzzleSolved,
    DialogueCompleted,
    PuzzlePlacement
}

public enum FlowActionType
{
    StartDialogue,
    SetFlag,
    PlaySequence,
    ShowFeedback,
    Invoke,
    ShowTutorialThenDialogue,
    AcquireAlbumEntry,
    AcquireAlbumMemory,
    CompleteChapter,
    AdvanceChapter
}

public enum FlowExecutionPolicy
{
    Once,
    Repeatable
}

[CreateAssetMenu(menuName = "ToYourMemory/Flow/Flow Definition", fileName = "FlowDefinition")]
public sealed class FlowDefinition : ScriptableObject
{
    [SerializeField] private string flowId;
    [SerializeField] private List<FlowRule> rules = new List<FlowRule>();

    public string FlowId => flowId;
    public IReadOnlyList<FlowRule> Rules => rules;
}

[Serializable]
public sealed class FlowRule
{
    [SerializeField] private string ruleId;
    [SerializeField] private string displayName;
    [SerializeField] private Vector2 editorPosition = new Vector2(80f, 80f);
    [SerializeField] private FlowTrigger trigger = new FlowTrigger();
    [SerializeField] private List<FlowCondition> conditions = new List<FlowCondition>();
    [SerializeField] private List<FlowAction> successActions = new List<FlowAction>();
    [SerializeField] private List<FlowAction> failureActions = new List<FlowAction>();
    [SerializeField] private FlowExecutionPolicy executionPolicy = FlowExecutionPolicy.Once;

    public string RuleId => ruleId;
    public string DisplayName => displayName;
    public FlowTrigger Trigger => trigger;
    public IReadOnlyList<FlowCondition> Conditions => conditions;
    public IReadOnlyList<FlowAction> SuccessActions => successActions;
    public IReadOnlyList<FlowAction> FailureActions => failureActions;
    public FlowExecutionPolicy ExecutionPolicy => executionPolicy;
}

[Serializable]
public sealed class FlowTrigger
{
    [SerializeField] private FlowTriggerType type;
    [SerializeField] private FlowInteractionTiming interactionTiming = FlowInteractionTiming.AfterInteraction;
    [SerializeField] private FlowObjectDefinition objectDefinition;
    [SerializeField] private bool matchAnyObject;
    [SerializeField] private FlowObjectDefinition excludedObjectDefinition;
    [SerializeField] private FlowInteractionType interactionType;
    [SerializeField] private PuzzleDefinition puzzleDefinition;
    [SerializeField] private DialogueGroupAsset dialogueGroup;
    [SerializeField] private PuzzleState previousPuzzleState = PuzzleState.InProgress;
    [SerializeField] private PuzzleState currentPuzzleState = PuzzleState.Available;
    [SerializeField] private TutorialDefinition tutorialDefinition;
    [SerializeField] private ChapterId chapterId;

    public FlowTriggerType Type => type;
    public FlowInteractionTiming InteractionTiming => interactionTiming;
    public FlowObjectDefinition ObjectDefinition => objectDefinition;
    public bool MatchAnyObject => matchAnyObject;
    public FlowObjectDefinition ExcludedObjectDefinition => excludedObjectDefinition;
    public FlowInteractionType InteractionType => interactionType;
    public PuzzleDefinition PuzzleDefinition => puzzleDefinition;
    public DialogueGroupAsset DialogueGroup => dialogueGroup;
    public PuzzleState PreviousPuzzleState => previousPuzzleState;
    public PuzzleState CurrentPuzzleState => currentPuzzleState;
    public TutorialDefinition TutorialDefinition => tutorialDefinition;
    public ChapterId ChapterId => chapterId;
}

[Serializable]
public sealed class FlowCondition
{
    [SerializeField] private FlowConditionType type;
    [SerializeField] private PuzzleDefinition puzzleDefinition;
    [SerializeField] private PuzzleState puzzleState = PuzzleState.Completed;
    [SerializeField] private DialogueGroupAsset dialogueGroup;
    [SerializeField] private ItemDefinition itemDefinition;
    [Min(1)] [SerializeField] private int itemQuantity = 1;
    [SerializeField] private FlowConditionKey conditionKey;
    [SerializeField] private bool invert;
    [SerializeField] private FlowFlagKey flagKey;
    [SerializeField] private bool flagValue = true;

    [SerializeField] private string placementPieceId;
    [SerializeField] private string placementSlotId;

    public FlowConditionType Type => type;
    public PuzzleDefinition PuzzleDefinition => puzzleDefinition;
    public PuzzleState PuzzleState => puzzleState;
    public DialogueGroupAsset DialogueGroup => dialogueGroup;
    public ItemDefinition ItemDefinition => itemDefinition;
    public int ItemQuantity => Mathf.Max(1, itemQuantity);
    public FlowConditionKey ConditionKey => conditionKey;
    public bool Invert => invert;
    public FlowFlagKey FlagKey => flagKey;
    public bool FlagValue => flagValue;
    public string PlacementPieceId => placementPieceId;
    public string PlacementSlotId => placementSlotId;
}

[Serializable]
public sealed class FlowAction
{
    [SerializeField] private FlowActionType type;
    [SerializeField] private DialogueGroupAsset dialogueGroup;
    [SerializeField] private DialogueGroupAsset followupDialogueGroup;
    [SerializeField] private EventSequenceAsset sequence;
    [SerializeField] private TutorialDefinition tutorialDefinition;
    [SerializeField] private FlowActionKey actionKey;
    [SerializeField] private AlbumEntryDefinition albumEntry;
    [SerializeField] private AlbumMemoryDefinition albumMemory;
    [SerializeField] private ChapterId chapterId;
    [TextArea] [SerializeField] private string message;
    [SerializeField] private bool blockInteraction;
    [SerializeField] private FlowFlagKey flagKey;
    [SerializeField] private bool flagValue = true;

    public FlowActionType Type => type;
    public DialogueGroupAsset DialogueGroup => dialogueGroup;
    public DialogueGroupAsset FollowupDialogueGroup => followupDialogueGroup;
    public EventSequenceAsset Sequence => sequence;
    public TutorialDefinition TutorialDefinition => tutorialDefinition;
    public FlowActionKey ActionKey => actionKey;
    public AlbumEntryDefinition AlbumEntry => albumEntry;
    public AlbumMemoryDefinition AlbumMemory => albumMemory;
    public ChapterId ChapterId => chapterId;
    public string Message => message;
    public bool BlockInteraction => blockInteraction;
    public FlowFlagKey FlagKey => flagKey;
    public bool FlagValue => flagValue;
}
