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
            eventData.ObjectId,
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
            eventData.PuzzleId,
            null));
    }

    private void HandlePuzzleCompleted(PuzzleCompletedEvent eventData)
    {
        Evaluate(new FlowEventContext(
            FlowTriggerType.PuzzleCompleted,
            null,
            default,
            eventData.PuzzleId,
            null));
    }

    private void HandleDialogueFinished(DialogueFinishedEvent eventData)
    {
        string groupId = eventData.Group != null ? eventData.Group.GroupId : null;
        Evaluate(new FlowEventContext(
            FlowTriggerType.DialogueFinished,
            null,
            default,
            null,
            groupId));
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
            if (!CanEvaluate(rule) || !MatchesTrigger(rule.Trigger, context))
            {
                continue;
            }

            bool conditionsMet = EvaluateConditions(rule.Conditions);
            IReadOnlyList<FlowAction> actions = conditionsMet
                ? rule.SuccessActions
                : rule.FailureActions;

            if (ExecuteActions(actions) && conditionsMet)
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
                return string.Equals(trigger.ObjectId, context.ObjectId, StringComparison.Ordinal) &&
                       trigger.InteractionType == context.InteractionType;
            case FlowTriggerType.PuzzleStarted:
            case FlowTriggerType.PuzzleCompleted:
                return string.Equals(trigger.PuzzleId, context.PuzzleId, StringComparison.Ordinal);
            case FlowTriggerType.DialogueFinished:
                return string.Equals(trigger.DialogueGroupId, context.DialogueGroupId, StringComparison.Ordinal);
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
                return TryGetPuzzleState(condition.PuzzleId, out PuzzleState state) && state == condition.PuzzleState;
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

    private bool ExecuteActions(IReadOnlyList<FlowAction> actions)
    {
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
                    succeeded &= StartDialogue(action.DialogueGroupId);
                    break;
                case FlowActionType.SetFlag:
                    SetFlag(action.FlagId, action.FlagValue);
                    break;
            }
        }

        return succeeded;
    }

    private bool StartDialogue(string dialogueGroupId)
    {
        if (string.IsNullOrWhiteSpace(dialogueGroupId))
        {
            return false;
        }

        DialogueManager dialogue = GameServices.Dialogue;
        if (dialogue != null && !dialogue.IsPlaying)
        {
            return dialogue.Play(dialogueGroupId);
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
            string objectId,
            FlowInteractionType interactionType,
            string puzzleId,
            string dialogueGroupId)
        {
            TriggerType = triggerType;
            ObjectId = objectId;
            InteractionType = interactionType;
            PuzzleId = puzzleId;
            DialogueGroupId = dialogueGroupId;
        }

        public FlowTriggerType TriggerType { get; }
        public string ObjectId { get; }
        public FlowInteractionType InteractionType { get; }
        public string PuzzleId { get; }
        public string DialogueGroupId { get; }
    }
}
