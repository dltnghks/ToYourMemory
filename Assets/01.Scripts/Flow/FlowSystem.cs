using System;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class FlowSystem : MonoBehaviour
{
    [SerializeField] private FlowDefinition definition;
    [SerializeField] private MonoBehaviour extensionBehaviour;

    private readonly HashSet<string> executedRuleIds = new HashSet<string>();
    private readonly Dictionary<FlowFlagKey, bool> flags = new Dictionary<FlowFlagKey, bool>();
    private bool skipSceneStart;
    private bool deferredSceneStart;

    public FlowDefinition Definition => definition;

    private IFlowExtension Extension => extensionBehaviour as IFlowExtension;

    private void OnEnable()
    {
        EventBus.Subscribe<FlowObjectInteractedEvent>(HandleObjectInteracted);
        EventBus.Subscribe<PuzzleStartedEvent>(HandlePuzzleStarted);
        EventBus.Subscribe<PuzzleCompletedEvent>(HandlePuzzleCompleted);
        EventBus.Subscribe<PuzzleStateChangedEvent>(HandlePuzzleStateChanged);
        EventBus.Subscribe<DialogueFinishedEvent>(HandleDialogueFinished);
        EventBus.Subscribe<TutorialCompletedEvent>(HandleTutorialCompleted);
        EventBus.Subscribe<ChapterCompletedEvent>(HandleChapterCompleted);
    }

    private void Start()
    {
        if (GameServices.SceneFlow != null && GameServices.SceneFlow.IsLoading)
        {
            deferredSceneStart = true;
            return;
        }
        if (!skipSceneStart)
        {
            Evaluate(new FlowEventContext(FlowTriggerType.SceneStarted));
        }
    }

    public void CompleteChapterEntry(ChapterEntryMode mode)
    {
        if (!deferredSceneStart) { return; }
        deferredSceneStart = false;
        if (!skipSceneStart && mode != ChapterEntryMode.LoadGame) { Evaluate(new FlowEventContext(FlowTriggerType.SceneStarted)); }
    }

    internal void SkipSceneStart()
    {
        skipSceneStart = true;
    }

    private void OnDisable()
    {
        EventBus.Unsubscribe<FlowObjectInteractedEvent>(HandleObjectInteracted);
        EventBus.Unsubscribe<PuzzleStartedEvent>(HandlePuzzleStarted);
        EventBus.Unsubscribe<PuzzleCompletedEvent>(HandlePuzzleCompleted);
        EventBus.Unsubscribe<PuzzleStateChangedEvent>(HandlePuzzleStateChanged);
        EventBus.Unsubscribe<DialogueFinishedEvent>(HandleDialogueFinished);
        EventBus.Unsubscribe<TutorialCompletedEvent>(HandleTutorialCompleted);
        EventBus.Unsubscribe<ChapterCompletedEvent>(HandleChapterCompleted);
    }

    public bool HasBeforeInteractionResponse(
        FlowObjectDefinition objectDefinition,
        FlowInteractionType interactionType)
    {
        if (definition == null || definition.Rules == null || objectDefinition == null)
        {
            return false;
        }

        FlowEventContext context = new FlowEventContext(
            FlowTriggerType.ObjectInteracted, objectDefinition, interactionType);

        for (int i = 0; i < definition.Rules.Count; i++)
        {
            FlowRule rule = definition.Rules[i];
            if (!CanEvaluate(rule) || rule.Trigger == null ||
                rule.Trigger.InteractionTiming != FlowInteractionTiming.BeforeInteraction ||
                !MatchesTrigger(rule.Trigger, context))
            {
                continue;
            }

            IReadOnlyList<FlowAction> actions = EvaluateConditions(rule.Conditions)
                ? rule.SuccessActions
                : rule.FailureActions;
            if (actions != null && actions.Count > 0)
            {
                return true;
            }
        }

        return false;
    }

    public FlowCheckResult TryCheckInteraction(
        FlowObjectDefinition objectDefinition,
        FlowInteractionType interactionType,
        GameObject source,
        GameObject actor)
    {
        DialogueManager activeDialogue = GameServices.Dialogue;
        if (activeDialogue != null && activeDialogue.IsPlaying)
        {
            return FlowCheckResult.Blocked;
        }

        if (definition == null || definition.Rules == null || objectDefinition == null)
        {
            return FlowCheckResult.Proceed;
        }

        FlowEventContext context = new FlowEventContext(
            FlowTriggerType.ObjectInteracted, objectDefinition, interactionType);

        for (int i = 0; i < definition.Rules.Count; i++)
        {
            FlowRule rule = definition.Rules[i];
            if (!CanEvaluate(rule) || rule.Trigger == null ||
                rule.Trigger.InteractionTiming != FlowInteractionTiming.BeforeInteraction ||
                !MatchesTrigger(rule.Trigger, context))
            {
                continue;
            }

            bool conditionsMet = EvaluateConditions(rule.Conditions);
            IReadOnlyList<FlowAction> actions = conditionsMet
                ? rule.SuccessActions
                : rule.FailureActions;
            bool succeeded = ExecuteActions(actions, out bool blocksInteraction);
            if (conditionsMet && succeeded)
            {
                MarkExecuted(rule);
            }

            if (blocksInteraction)
            {
                return FlowCheckResult.Blocked;
            }
        }

        return FlowCheckResult.Proceed;
    }

    private void HandleObjectInteracted(FlowObjectInteractedEvent eventData)
    {
        Evaluate(new FlowEventContext(
            FlowTriggerType.ObjectInteracted,
            eventData.ObjectDefinition,
            eventData.InteractionType));
    }

    private void HandlePuzzleStarted(PuzzleStartedEvent eventData)
    {
        Evaluate(new FlowEventContext(
            FlowTriggerType.PuzzleStarted,
            puzzleDefinition: eventData.Definition));
    }

    private void HandlePuzzleCompleted(PuzzleCompletedEvent eventData)
    {
        Evaluate(new FlowEventContext(
            FlowTriggerType.PuzzleCompleted,
            puzzleDefinition: eventData.Definition));
    }

    private void HandlePuzzleStateChanged(PuzzleStateChangedEvent eventData)
    {
        Evaluate(new FlowEventContext(
            FlowTriggerType.PuzzleStateChanged,
            puzzleDefinition: eventData.Puzzle != null ? eventData.Puzzle.Definition : null,
            previousPuzzleState: eventData.PreviousState,
            currentPuzzleState: eventData.CurrentState));
    }

    private void HandleDialogueFinished(DialogueFinishedEvent eventData)
    {
        Evaluate(new FlowEventContext(
            FlowTriggerType.DialogueFinished,
            dialogueGroup: eventData.Group));
    }

    private void HandleTutorialCompleted(TutorialCompletedEvent eventData)
    {
        Evaluate(new FlowEventContext(
            FlowTriggerType.TutorialCompleted,
            tutorialDefinition: eventData.Definition));
    }

    private void HandleChapterCompleted(ChapterCompletedEvent eventData)
    {
        Evaluate(new FlowEventContext(
            FlowTriggerType.ChapterCompleted,
            chapterId: eventData.ChapterId));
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
        if (rule == null)
        {
            return false;
        }

        if (rule.ExecutionPolicy != FlowExecutionPolicy.Once ||
            string.IsNullOrWhiteSpace(rule.RuleId))
        {
            return true;
        }

        FlowProgressManager progress = GameServices.FlowProgress;
        return !executedRuleIds.Contains(rule.RuleId) &&
            (progress == null || !progress.WasExecuted(definition, rule.RuleId));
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
                if (trigger.InteractionType != context.InteractionType)
                {
                    return false;
                }

                return trigger.MatchAnyObject
                    ? context.ObjectDefinition != null &&
                      context.ObjectDefinition != trigger.ExcludedObjectDefinition
                    : trigger.ObjectDefinition == context.ObjectDefinition;
            case FlowTriggerType.PuzzleStarted:
            case FlowTriggerType.PuzzleCompleted:
                return trigger.PuzzleDefinition == context.PuzzleDefinition;
            case FlowTriggerType.PuzzleStateChanged:
                return trigger.PuzzleDefinition == context.PuzzleDefinition &&
                    trigger.PreviousPuzzleState == context.PreviousPuzzleState &&
                    trigger.CurrentPuzzleState == context.CurrentPuzzleState;
            case FlowTriggerType.DialogueFinished:
                return trigger.DialogueGroup == context.DialogueGroup;
            case FlowTriggerType.TutorialCompleted:
                return trigger.TutorialDefinition != null &&
                    trigger.TutorialDefinition == context.TutorialDefinition;
            case FlowTriggerType.ChapterCompleted:
                return trigger.ChapterId != ChapterId.None && trigger.ChapterId == context.ChapterId;
            case FlowTriggerType.SceneStarted:
                return true;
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
                return condition.FlagKey != null && GetFlagValue(condition.FlagKey) == condition.FlagValue;
            case FlowConditionType.PuzzleCompleted:
                return condition.PuzzleDefinition != null &&
                    TryGetPuzzleState(condition.PuzzleDefinition.PuzzleId, out PuzzleState completedState) &&
                    (completedState == PuzzleState.Completed || completedState == PuzzleState.Rewarded);
            case FlowConditionType.PuzzleSolved:
                return condition.PuzzleDefinition != null &&
                    TryGetPuzzleState(condition.PuzzleDefinition.PuzzleId, out PuzzleState solvedState) &&
                    (solvedState == PuzzleState.Solved || solvedState == PuzzleState.Completed || solvedState == PuzzleState.Rewarded);
            case FlowConditionType.ItemOwned:
                return condition.ItemDefinition != null &&
                    GameServices.Inventory != null &&
                    GameServices.Inventory.HasItem(condition.ItemDefinition, condition.ItemQuantity);
            case FlowConditionType.DialogueCompleted:
                return condition.DialogueGroup != null &&
                    GameServices.FlowProgress != null &&
                    GameServices.FlowProgress.WasDialogueCompleted(condition.DialogueGroup);
            case FlowConditionType.Custom:
                return condition.ConditionKey != null &&
                    Extension != null && Extension.EvaluateCondition(condition.ConditionKey);
            case FlowConditionType.PuzzlePlacement:
                return condition.PuzzleDefinition != null && GameServices.PuzzleProgress != null &&
                    !string.IsNullOrWhiteSpace(condition.PlacementPieceId) &&
                    !string.IsNullOrWhiteSpace(condition.PlacementSlotId) &&
                    GameServices.PuzzleProgress.TryGetPlacement(condition.PuzzleDefinition.PuzzleId,
                        condition.PlacementPieceId, out string slotId) && slotId == condition.PlacementSlotId;
            default:
                return false;
        }
    }

    private bool GetFlagValue(FlowFlagKey flagKey)
    {
        FlowProgressManager progress = GameServices.FlowProgress;
        if (progress != null && progress.GetFlag(definition, flagKey))
        {
            return true;
        }

        return flags.TryGetValue(flagKey, out bool value) && value;
    }

    private static bool TryGetPuzzleState(string puzzleId, out PuzzleState state)
    {
        PuzzleProgressManager progress = GameServices.PuzzleProgress;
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
                    DialogueManager dialogue = GameServices.Dialogue;
                    bool dialogueAlreadyPlaying = dialogue != null && dialogue.IsPlaying;
                    bool dialogueStarted = StartDialogue(action.DialogueGroup);
                    succeeded &= dialogueStarted;
                    blocksInteraction |= dialogueStarted || dialogueAlreadyPlaying;
                    break;
                }
                case FlowActionType.SetFlag:
                    if (action.FlagKey == null)
                    {
                        succeeded = false;
                        break;
                    }

                    SetFlag(action.FlagKey, action.FlagValue);
                    break;
                case FlowActionType.PlaySequence:
                    succeeded &= GameServices.Sequence != null &&
                        GameServices.Sequence.Play(action.Sequence);
                    break;
                case FlowActionType.ShowFeedback:
                    if (!string.IsNullOrWhiteSpace(action.Message))
                    {
                        EventBus.Publish(new InteractionBlockedEvent(action.Message));
                    }

                    blocksInteraction |= action.BlockInteraction;
                    break;
                case FlowActionType.Invoke:
                    succeeded &= action.ActionKey != null && Extension != null &&
                        Extension.ExecuteAction(action.ActionKey);
                    blocksInteraction |= action.BlockInteraction;
                    break;
                case FlowActionType.ShowTutorialThenDialogue:
                    succeeded &= ShowTutorialThenDialogue(action);
                    blocksInteraction |= action.BlockInteraction;
                    break;
                case FlowActionType.AcquireAlbumEntry:
                {
                    AlbumCollection album = GameServices.Album;
                    succeeded &= action.AlbumEntry != null && album != null &&
                        (album.IsAcquired(action.AlbumEntry) || album.Acquire(action.AlbumEntry));
                    break;
                }
                case FlowActionType.AcquireAlbumMemory:
                {
                    AlbumCollection album = GameServices.Album;
                    succeeded &= action.AlbumMemory != null && album != null &&
                        (album.IsAcquired(action.AlbumMemory) || album.Acquire(action.AlbumMemory));
                    break;
                }
                case FlowActionType.CompleteChapter:
                    succeeded &= GameServices.SceneFlow != null &&
                        GameServices.SceneFlow.CompleteChapter(action.ChapterId);
                    break;
                case FlowActionType.AdvanceChapter:
                    // Edit Mode flow evaluation records progression without running a cutscene or loading a scene.
                    succeeded &= !Application.isPlaying ||
                        (GameServices.SceneFlow != null && GameServices.SceneFlow.AdvanceChapter(action.ChapterId));
                    break;
            }
        }

        return succeeded;
    }

    private bool ShowTutorialThenDialogue(FlowAction action)
    {
        DialogueGroupAsset followup = action.FollowupDialogueGroup;
        if (followup == null || action.TutorialDefinition == null)
        {
            return false;
        }

        if (Extension != null &&
            Extension.ShowTutorial(action.TutorialDefinition, () => StartDialogue(followup)))
        {
            return true;
        }

        return StartDialogue(followup);
    }

    private static bool StartDialogue(DialogueGroupAsset dialogueGroup)
    {
        if (dialogueGroup == null)
        {
            return false;
        }

        DialogueManager dialogue = GameServices.Dialogue;
        return dialogue != null && !dialogue.IsPlaying &&
            dialogue.Play(dialogueGroup.GroupId);
    }

    private void SetFlag(FlowFlagKey flagKey, bool value)
    {
        if (flagKey == null)
        {
            return;
        }

        flags[flagKey] = value;
        GameServices.FlowProgress?.SetFlag(definition, flagKey, value);
    }

    private void MarkExecuted(FlowRule rule)
    {
        if (rule == null || rule.ExecutionPolicy != FlowExecutionPolicy.Once ||
            string.IsNullOrWhiteSpace(rule.RuleId))
        {
            return;
        }

        executedRuleIds.Add(rule.RuleId);
        GameServices.FlowProgress?.MarkExecuted(definition, rule.RuleId);
    }

    private readonly struct FlowEventContext
    {
        public FlowEventContext(
            FlowTriggerType triggerType,
            FlowObjectDefinition objectDefinition = null,
            FlowInteractionType interactionType = default,
            PuzzleDefinition puzzleDefinition = null,
            DialogueGroupAsset dialogueGroup = null,
            PuzzleState previousPuzzleState = default,
            PuzzleState currentPuzzleState = default,
            TutorialDefinition tutorialDefinition = null,
            ChapterId chapterId = ChapterId.None)
        {
            TriggerType = triggerType;
            ObjectDefinition = objectDefinition;
            InteractionType = interactionType;
            PuzzleDefinition = puzzleDefinition;
            DialogueGroup = dialogueGroup;
            PreviousPuzzleState = previousPuzzleState;
            CurrentPuzzleState = currentPuzzleState;
            TutorialDefinition = tutorialDefinition;
            ChapterId = chapterId;
        }

        public FlowTriggerType TriggerType { get; }
        public FlowObjectDefinition ObjectDefinition { get; }
        public FlowInteractionType InteractionType { get; }
        public PuzzleDefinition PuzzleDefinition { get; }
        public DialogueGroupAsset DialogueGroup { get; }
        public PuzzleState PreviousPuzzleState { get; }
        public PuzzleState CurrentPuzzleState { get; }
        public TutorialDefinition TutorialDefinition { get; }
        public ChapterId ChapterId { get; }
    }
}
