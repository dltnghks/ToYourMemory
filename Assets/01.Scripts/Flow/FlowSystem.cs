using System;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class FlowSystem : MonoBehaviour
{
    [SerializeField] private FlowDefinition definition;

    private readonly HashSet<string> executedRuleIds = new HashSet<string>();
    private readonly Dictionary<string, bool> flags = new Dictionary<string, bool>();

    public FlowDefinition Definition => definition;

    public FlowCheckResult TryCheckInteraction(
        FlowObjectDefinition objectDefinition,
        FlowInteractionType interactionType,
        GameObject source,
        GameObject actor)
    {
        if (definition == null || definition.Rules == null)
        {
            return FlowCheckResult.Proceed;
        }

        if (objectDefinition == null)
        {
            return FlowCheckResult.Proceed;
        }

        for (int i = 0; i < definition.Rules.Count; i++)
        {
            FlowRule rule = definition.Rules[i];
            if (!CanEvaluate(rule) || rule.Trigger == null ||
                rule.Trigger.InteractionTiming != FlowInteractionTiming.BeforeInteraction ||
                !MatchesTrigger(rule.Trigger, new FlowEventContext(
                    FlowTriggerType.ObjectInteracted,
                    objectDefinition,
                    interactionType,
                    null,
                    null)))
            {
                continue;
            }

            bool conditionsMet = EvaluateConditions(rule.Conditions);
            IReadOnlyList<FlowAction> actions = conditionsMet
                ? rule.SuccessActions
                : rule.FailureActions;

            bool blocksInteraction;
            bool actionsSucceeded = ExecuteActions(actions, out blocksInteraction);
            if (conditionsMet && actionsSucceeded)
            {
                MarkExecuted(rule);
            }

            if (actionsSucceeded && blocksInteraction)
            {
                return FlowCheckResult.Blocked;
            }
        }

        return FlowCheckResult.Proceed;
    }

    private void OnEnable()
    {
        EventBus.Subscribe<FlowObjectInteractedEvent>(HandleObjectInteracted);
        EventBus.Subscribe<PuzzleStartedEvent>(HandlePuzzleStarted);
        EventBus.Subscribe<PuzzleCompletedEvent>(HandlePuzzleCompleted);
        EventBus.Subscribe<DialogueFinishedEvent>(HandleDialogueFinished);
    }

    private void OnDisable()
    {
        EventBus.Unsubscribe<FlowObjectInteractedEvent>(HandleObjectInteracted);
        EventBus.Unsubscribe<PuzzleStartedEvent>(HandlePuzzleStarted);
        EventBus.Unsubscribe<PuzzleCompletedEvent>(HandlePuzzleCompleted);
        EventBus.Unsubscribe<DialogueFinishedEvent>(HandleDialogueFinished);
    }

    private void HandleObjectInteracted(FlowObjectInteractedEvent eventData)
    {
        Evaluate(new FlowEventContext(
            FlowTriggerType.ObjectInteracted,
            eventData.ObjectDefinition,
            eventData.InteractionType,
            null,
            null));
    }

    private void HandlePuzzleStarted(PuzzleStartedEvent eventData)
    {
        Evaluate(new FlowEventContext(
            FlowTriggerType.PuzzleStarted,
            null,
            default,
            eventData.Definition,
            null));
    }

    private void HandlePuzzleCompleted(PuzzleCompletedEvent eventData)
    {
        Evaluate(new FlowEventContext(
            FlowTriggerType.PuzzleCompleted,
            null,
            default,
            eventData.Definition,
            null));
    }

    private void HandleDialogueFinished(DialogueFinishedEvent eventData)
    {
        Evaluate(new FlowEventContext(
            FlowTriggerType.DialogueFinished,
            null,
            default,
            null,
            eventData.Group));
    }

    private void Evaluate(FlowEventContext context)
    {
        if (definition == null || definition.Rules == null)
        {
            return;
        }

        for (int i = 0; i < definition.Rules.Count; i++)
        {
            FlowRule rule = definition.Rules[i];
            if (!CanEvaluate(rule) || !MatchesTrigger(rule.Trigger, context) ||
                (context.TriggerType == FlowTriggerType.ObjectInteracted &&
                 rule.Trigger.InteractionTiming != FlowInteractionTiming.AfterInteraction))
            {
                continue;
            }

            bool conditionsMet = EvaluateConditions(rule.Conditions);
            IReadOnlyList<FlowAction> actions = conditionsMet
                ? rule.SuccessActions
                : rule.FailureActions;

            if (ExecuteActions(actions, out _) && conditionsMet)
            {
                MarkExecuted(rule);
            }
        }
    }

    private bool CanEvaluate(FlowRule rule)
    {
        if (rule == null || rule.ExecutionPolicy != FlowExecutionPolicy.Once)
        {
            return rule != null;
        }

        return string.IsNullOrWhiteSpace(rule.RuleId) || !executedRuleIds.Contains(rule.RuleId);
    }

    private static bool MatchesTrigger(FlowTrigger trigger, FlowEventContext context)
    {
        if (trigger == null || trigger.Type != context.TriggerType)
        {
            return false;
        }

        switch (context.TriggerType)
        {
            case FlowTriggerType.ObjectInteracted:
                return trigger.ObjectDefinition == context.ObjectDefinition &&
                       trigger.InteractionType == context.InteractionType;
            case FlowTriggerType.PuzzleStarted:
            case FlowTriggerType.PuzzleCompleted:
                return trigger.PuzzleDefinition == context.PuzzleDefinition;
            case FlowTriggerType.DialogueFinished:
                return trigger.DialogueGroup == context.DialogueGroup;
            default:
                return false;
        }
    }

    private bool EvaluateConditions(IReadOnlyList<FlowCondition> conditions)
    {
        if (conditions == null)
        {
            return true;
        }

        for (int i = 0; i < conditions.Count; i++)
        {
            FlowCondition condition = conditions[i];
            if (condition == null)
            {
                continue;
            }

            bool result = EvaluateCondition(condition);
            if (condition.Invert)
            {
                result = !result;
            }

            if (!result)
            {
                return false;
            }
        }

        return true;
    }

    private bool EvaluateCondition(FlowCondition condition)
    {
        switch (condition.Type)
        {
            case FlowConditionType.PuzzleState:
                return condition.PuzzleDefinition != null &&
                       TryGetPuzzleState(condition.PuzzleDefinition.PuzzleId, out PuzzleState state) &&
                       state == condition.PuzzleState;
            case FlowConditionType.FlagValue:
                return GetFlagValue(condition.FlagId) == condition.FlagValue;
            default:
                return false;
        }
    }

    private bool GetFlagValue(string flagId)
    {
        return flags.TryGetValue(flagId, out bool value) && value;
    }

    private bool TryGetPuzzleState(string puzzleId, out PuzzleState state)
    {
        PuzzleProgressService progress = GameServices.PuzzleProgress;
        if (progress != null && progress.TryGetState(puzzleId, out state))
        {
            return true;
        }

        state = default;
        return false;
    }

    private bool ExecuteActions(IReadOnlyList<FlowAction> actions, out bool blocksInteraction)
    {
        blocksInteraction = false;
        if (actions == null)
        {
            return true;
        }

        bool succeeded = true;

        for (int i = 0; i < actions.Count; i++)
        {
            FlowAction action = actions[i];
            if (action == null)
            {
                continue;
            }

            switch (action.Type)
            {
                case FlowActionType.StartDialogue:
                {
                    bool dialogueStarted = StartDialogue(action.DialogueGroup);
                    succeeded &= dialogueStarted;
                    blocksInteraction |= dialogueStarted;
                    break;
                }
                case FlowActionType.SetFlag:
                    SetFlag(action.FlagId, action.FlagValue);
                    break;
                case FlowActionType.PlaySequence:
                    succeeded &= GameServices.Sequence != null &&
                                 GameServices.Sequence.Play(action.Sequence);
                    break;
            }
        }

        return succeeded;
    }

    private bool StartDialogue(DialogueGroupAsset dialogueGroup)
    {
        if (dialogueGroup == null)
        {
            return false;
        }

        DialogueManager dialogue = GameServices.Dialogue;
        if (dialogue != null && !dialogue.IsPlaying)
        {
            return dialogue.Play(dialogueGroup.GroupId);
        }

        return false;
    }

    private void SetFlag(string flagId, bool value)
    {
        if (!string.IsNullOrWhiteSpace(flagId))
        {
            flags[flagId] = value;
        }
    }

    private void MarkExecuted(FlowRule rule)
    {
        if (rule != null && rule.ExecutionPolicy == FlowExecutionPolicy.Once && !string.IsNullOrWhiteSpace(rule.RuleId))
        {
            executedRuleIds.Add(rule.RuleId);
        }
    }

    private readonly struct FlowEventContext
    {
        public FlowEventContext(
            FlowTriggerType triggerType,
            FlowObjectDefinition objectDefinition,
            FlowInteractionType interactionType,
            PuzzleDefinition puzzleDefinition,
            DialogueGroupAsset dialogueGroup)
        {
            TriggerType = triggerType;
            ObjectDefinition = objectDefinition;
            InteractionType = interactionType;
            PuzzleDefinition = puzzleDefinition;
            DialogueGroup = dialogueGroup;
        }

        public FlowTriggerType TriggerType { get; }
        public FlowObjectDefinition ObjectDefinition { get; }
        public FlowInteractionType InteractionType { get; }
        public PuzzleDefinition PuzzleDefinition { get; }
        public DialogueGroupAsset DialogueGroup { get; }
    }
}
