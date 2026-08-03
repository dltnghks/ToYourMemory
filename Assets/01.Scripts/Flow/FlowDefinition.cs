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
    DialogueFinished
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
    FlagValue
}

public enum FlowActionType
{
    StartDialogue,
    SetFlag,
    PlaySequence
}

public enum FlowExecutionPolicy
{
    Once,
    Repeatable
}

[CreateAssetMenu(menuName = "ToYourMemory/Flow/Flow Definition", fileName = "FlowDefinition")]
public sealed class FlowDefinition : ScriptableObject
{
    [SerializeField] private List<FlowRule> rules = new List<FlowRule>();

    public IReadOnlyList<FlowRule> Rules => rules;
}

[Serializable]
public sealed class FlowRule
{
    [SerializeField] private string ruleId;
    [SerializeField] private Vector2 editorPosition = new Vector2(80f, 80f);
    [SerializeField] private FlowTrigger trigger = new FlowTrigger();
    [SerializeField] private List<FlowCondition> conditions = new List<FlowCondition>();
    [SerializeField] private List<FlowAction> successActions = new List<FlowAction>();
    [SerializeField] private List<FlowAction> failureActions = new List<FlowAction>();
    [SerializeField] private FlowExecutionPolicy executionPolicy = FlowExecutionPolicy.Once;

    public string RuleId => ruleId;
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
    [SerializeField] private FlowInteractionType interactionType;
    [SerializeField] private PuzzleDefinition puzzleDefinition;
    [SerializeField] private DialogueGroupAsset dialogueGroup;

    public FlowTriggerType Type => type;
    public FlowInteractionTiming InteractionTiming => interactionTiming;
    public FlowObjectDefinition ObjectDefinition => objectDefinition;
    public FlowInteractionType InteractionType => interactionType;
    public PuzzleDefinition PuzzleDefinition => puzzleDefinition;
    public DialogueGroupAsset DialogueGroup => dialogueGroup;
}

[Serializable]
public sealed class FlowCondition
{
    [SerializeField] private FlowConditionType type;
    [SerializeField] private PuzzleDefinition puzzleDefinition;
    [SerializeField] private PuzzleState puzzleState = PuzzleState.Completed;
    [SerializeField] private bool invert;
    [SerializeField] private string flagId;
    [SerializeField] private bool flagValue = true;

    public FlowConditionType Type => type;
    public PuzzleDefinition PuzzleDefinition => puzzleDefinition;
    public PuzzleState PuzzleState => puzzleState;
    public bool Invert => invert;
    public string FlagId => flagId;
    public bool FlagValue => flagValue;
}

[Serializable]
public sealed class FlowAction
{
    [SerializeField] private FlowActionType type;
    [SerializeField] private DialogueGroupAsset dialogueGroup;
    [SerializeField] private EventSequenceAsset sequence;
    [SerializeField] private string flagId;
    [SerializeField] private bool flagValue = true;

    public FlowActionType Type => type;
    public DialogueGroupAsset DialogueGroup => dialogueGroup;
    public EventSequenceAsset Sequence => sequence;
    public string FlagId => flagId;
    public bool FlagValue => flagValue;
}
