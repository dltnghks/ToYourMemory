using System;
using System.Collections;
using UnityEngine;

[DisallowMultipleComponent]
public class PuzzleController : MonoBehaviour
{
    private static PuzzleController activePuzzle;
    private static PuzzleController pendingPuzzle;

    [SerializeField] private PuzzleDefinition definition;
    [SerializeField] private MonoBehaviour puzzleRunner;
    [SerializeField] private PuzzlePopupBase popupPrefabOverride;
    [SerializeField] private PuzzleState state = PuzzleState.Available;

    private IPuzzleRunner runner;
    private IPuzzleRunner activeRunner;
    private GameObject activeActor;
    private GameState stateBeforePuzzle = GameState.Playing;
    private bool hasStateBeforePuzzle;
    private Coroutine autoCloseRoutine;
    private bool hasPendingOpen;
    private GameObject pendingActor;
    private Action<bool> pendingOpenCallback;
    private PuzzleCameraPresentation pendingPresentation;

    public static PuzzleController ActivePuzzle => activePuzzle;
    public PuzzleDefinition Definition => definition;
    public PuzzlePopupBase PopupPrefabOverride => popupPrefabOverride;
    public PuzzleState State => state;
    public bool IsSolved => state == PuzzleState.Solved || state == PuzzleState.Completed || state == PuzzleState.Rewarded;
    public bool IsPuzzleOpen => activeRunner != null;
    public bool IsOpenPending => hasPendingOpen;
    public GameObject ActiveActor => activeActor;
    public string PuzzleId => definition != null ? definition.PuzzleId : name;
    public string DisplayName => definition != null ? definition.DisplayName : name;
    public bool HasPlacementProgress => GameServices.PuzzleProgress != null &&
        GameServices.PuzzleProgress.HasPlacementProgress(PuzzleId);

    protected virtual void Awake()
    {
        if (definition != null)
        {
            state = definition.InitialState;
        }

        if (GameServices.PuzzleProgress != null)
        {
            state = GameServices.PuzzleProgress.GetState(definition, PuzzleId, state);
        }

        ResolveRunner();
    }

    private void OnDisable()
    {
        CancelPendingOpen();
        // Reward claiming disables this component while the popup can still be open.
        if (!gameObject.activeInHierarchy)
        {
            CancelAutomaticClose();
        }
    }

    private void OnDestroy()
    {
        CancelPendingOpen();
        CancelAutomaticClose();
    }

    public bool CanOpenPuzzle(GameObject actor)
    {
        if (!isActiveAndEnabled || state == PuzzleState.Locked || state == PuzzleState.Rewarded || activeRunner != null ||
            (activePuzzle != null && activePuzzle != this) || (pendingPuzzle != null && pendingPuzzle != this))
        {
            return false;
        }

        if (state == PuzzleState.Available && !HasStartRequirements())
        {
            return false;
        }

        PuzzleContext context = CreateContext(actor);
        IPuzzleRunner resolvedRunner = ResolveRunner();
        return resolvedRunner != null && resolvedRunner.CanOpen(context);
    }

    // User-facing routes request entry here. OpenPuzzle remains the immediate runner primitive.
    public bool RequestOpenPuzzle(GameObject actor, Action<bool> onOpened = null)
    {
        if (hasPendingOpen || (pendingPuzzle != null && pendingPuzzle != this))
        {
            return false;
        }

        PuzzleCameraPresentation presentation = GetComponentInParent<PuzzleCameraPresentation>();
        if (presentation != null && CanOpenPuzzle(actor))
        {
            hasPendingOpen = true;
            pendingPuzzle = this;
            pendingActor = actor;
            pendingOpenCallback = onOpened;
            pendingPresentation = presentation;
            if (presentation.TryPresentEntry(this, actor, FinishPendingOpen, CancelPendingOpen))
            {
                return true;
            }
            ClearPendingOpen();
        }

        bool opened = OpenPuzzle(actor);
        onOpened?.Invoke(opened);
        return opened;
    }

    private void FinishPendingOpen()
    {
        if (!hasPendingOpen)
        {
            return;
        }
        GameObject actor = pendingActor;
        Action<bool> callback = pendingOpenCallback;
        ClearPendingOpen();
        bool opened = OpenPuzzle(actor);
        callback?.Invoke(opened);
    }

    private void CancelPendingOpen()
    {
        if (!hasPendingOpen)
        {
            return;
        }
        Action<bool> callback = pendingOpenCallback;
        PuzzleCameraPresentation presentation = pendingPresentation;
        ClearPendingOpen();
        presentation?.CancelEntry(this);
        callback?.Invoke(false);
    }

    private void ClearPendingOpen()
    {
        hasPendingOpen = false;
        if (pendingPuzzle == this)
        {
            pendingPuzzle = null;
        }
        pendingActor = null;
        pendingOpenCallback = null;
        pendingPresentation = null;
    }

    public bool OpenPuzzle(GameObject actor)
    {
        if (pendingPuzzle != null || activeRunner != null || (activePuzzle != null && activePuzzle != this))
        {
            PlaytestLog.Record(PlaytestEventNames.PuzzleOpenRejected, this, result: PlaytestResults.Blocked, reason: PlaytestReasons.AnotherPuzzleOpen, puzzleId: PuzzleId);
            return false;
        }

        if (!CanOpenPuzzle(actor))
        {
            PlaytestLog.Record(PlaytestEventNames.PuzzleOpenRejected, this, result: PlaytestResults.Blocked, puzzleId: PuzzleId, value: state.ToString(),
                reason: !isActiveAndEnabled ? PlaytestReasons.ControllerDisabled : state == PuzzleState.Locked ? PlaytestReasons.Locked :
                    state == PuzzleState.Rewarded ? PlaytestReasons.AlreadyRewarded :
                    state == PuzzleState.Available && !HasStartRequirements() ? PlaytestReasons.MissingStartItems : PlaytestReasons.RunnerOrUiUnavailable);
            PublishBlocked(MissingRequirementsMessage);
            return false;
        }

        CancelAutomaticClose();

        PuzzleContext context = CreateContext(actor);
        IPuzzleRunner resolvedRunner = ResolveRunner();
        if (resolvedRunner == null)
        {
            Debug.LogError("Puzzle runner is missing.", this);
            return false;
        }

        if (state == PuzzleState.Available)
        {
            if (!ConsumeStartRequirements())
            {
                PlaytestLog.Record(PlaytestEventNames.PuzzleOpenRejected, this, result: PlaytestResults.Blocked, reason: PlaytestReasons.RequirementsNotConsumed, puzzleId: PuzzleId);
                PublishBlocked(MissingRequirementsMessage);
                return false;
            }

        }

        EnterPuzzleState();
        activePuzzle = this;

        if (resolvedRunner.Open(context))
        {
            activeRunner = resolvedRunner;
            activeActor = actor;

            if (state == PuzzleState.Available)
            {
                SetPuzzleState(PuzzleState.InProgress);
                EventBus.Publish(new PuzzleStartedEvent(this, Definition));
            }

            if (state == PuzzleState.Solved && definition != null && definition.AutoGrantRewardsOnComplete &&
                PuzzleRewardGrantor.HasRewards(definition) && CanGrantRewards())
            {
                SolvePuzzle();
            }

            return true;
        }

        if (activePuzzle == this)
        {
            activePuzzle = null;
        }

        if (state == PuzzleState.InProgress)
        {
            SetPuzzleState(PuzzleState.Available);
        }

        RestoreGameStateIfNeeded();
        PlaytestLog.Record(PlaytestEventNames.PuzzleOpenRejected, this, result: PlaytestResults.Failed, reason: PlaytestReasons.RunnerOpenFailed, puzzleId: PuzzleId);
        return false;
    }

    public bool SolvePuzzle()
    {
        if (definition == null || definition.CompletionTiming == PuzzleCompletionTiming.WhenSolved)
        {
            return CompletePuzzle();
        }

        if (state == PuzzleState.Locked || state == PuzzleState.Completed || state == PuzzleState.Rewarded)
        {
            return false;
        }

        bool newlySolved = state != PuzzleState.Solved;
        if (newlySolved)
        {
            SetPuzzleState(PuzzleState.Solved);
        }
        if (definition.AutoGrantRewardsOnComplete && PuzzleRewardGrantor.HasRewards(definition))
        {
            return ClaimReward();
        }
        return newlySolved;
    }

    public bool CompletePuzzle()
    {
        return CompletePuzzle(true, true);
    }

    private bool CompletePuzzle(bool grantRewards, bool closePopup)
    {
        if (state == PuzzleState.Rewarded)
        {
            return false;
        }

        if (state != PuzzleState.Completed)
        {
            SetPuzzleState(PuzzleState.Completed);
            EventBus.Publish(new PuzzleCompletedEvent(this, Definition));
        }

        if (grantRewards && definition != null && definition.AutoGrantRewardsOnComplete && PuzzleRewardGrantor.HasRewards(definition))
        {
            ClaimReward();
        }

        if (closePopup && definition != null && definition.AutoClosePopupOnComplete)
        {
            ScheduleAutomaticClose();
        }

        return true;
    }

    public void ClosePuzzle()
    {
        CancelPendingOpen();
        CancelAutomaticClose();
        if (activeRunner != null)
        {
            activeRunner.Close(CreateContext(activeActor));
            return;
        }

        RestoreGameStateIfNeeded();
    }

    public bool ClaimReward()
    {
        bool completesPuzzle = state == PuzzleState.Solved && definition != null &&
            definition.CompletionTiming == PuzzleCompletionTiming.AfterItemPickup;
        if (state != PuzzleState.Completed && !completesPuzzle)
        {
            return false;
        }

        if (!PuzzleRewardGrantor.HasRewards(definition))
        {
            return false;
        }

        if (!CanGrantRewards())
        {
            PlaytestLog.Record(PlaytestEventNames.PuzzleRewardRejected, this, result: PlaytestResults.Blocked, reason: PlaytestReasons.InventoryCapacityOrRequirements, puzzleId: PuzzleId);
            PublishBlocked(RewardBlockedMessage);
            return false;
        }

        GrantRewards();
        if (completesPuzzle)
        {
            CompletePuzzle(false, false);
        }

        SetPuzzleState(PuzzleState.Rewarded);
        EventBus.Publish(new PuzzleRewardedEvent(this, PuzzleId));

        if (definition != null && definition.DisableControllerAfterReward)
        {
            enabled = false;
        }

        if (completesPuzzle && definition.AutoClosePopupOnComplete)
        {
            ScheduleAutomaticClose();
        }
        else if (activeRunner == null)
        {
            RestoreGameStateIfNeeded();
        }

        return true;
    }

    public void SetAvailable()
    {
        if (state == PuzzleState.Locked)
        {
            SetPuzzleState(PuzzleState.Available);
        }
    }

    public void SetLocked()
    {
        if (state != PuzzleState.Rewarded)
        {
            SetPuzzleState(PuzzleState.Locked);
        }
    }

    public void ResetProgressToAvailable()
    {
        if (activeRunner != null)
        {
            ClosePuzzle();
        }

        ClearPlacementProgress();
        ClearScrewProgress();
        ClearCutProgress();
        ClearSewProgress();
        GameServices.PuzzleProgress?.ClearTargetProgress(PuzzleId);
        enabled = true;
        SetPuzzleState(PuzzleState.Available);
    }

    internal void SavePlacementProgress(string pieceId, string slotId)
    {
        GameServices.PuzzleProgress?.SavePlacement(PuzzleId, pieceId, slotId);
    }

    internal void SaveScrewProgress(string screwId)
    {
        GameServices.PuzzleProgress?.SaveScrewProgress(PuzzleId, screwId);
    }

    internal bool IsScrewTightened(string screwId)
    {
        return GameServices.PuzzleProgress != null &&
            GameServices.PuzzleProgress.IsScrewTightened(PuzzleId, screwId);
    }

    internal void SaveCutProgress(string cutTargetId)
    {
        GameServices.PuzzleProgress?.SaveCutProgress(PuzzleId, cutTargetId);
    }

    internal bool IsCutCompleted(string cutTargetId)
    {
        return GameServices.PuzzleProgress != null &&
            GameServices.PuzzleProgress.IsCutCompleted(PuzzleId, cutTargetId);
    }

    internal void SaveSewProgress(string targetId)
    {
        GameServices.PuzzleProgress?.SaveSewProgress(PuzzleId, targetId);
    }

    internal bool IsSewCompleted(string targetId)
    {
        return GameServices.PuzzleProgress != null &&
            GameServices.PuzzleProgress.IsSewCompleted(PuzzleId, targetId);
    }

    internal void SaveTargetProgress(string targetId)
    {
        GameServices.PuzzleProgress?.SaveTargetProgress(PuzzleId, targetId);
    }

    internal bool IsTargetCompleted(string targetId)
    {
        return GameServices.PuzzleProgress != null && GameServices.PuzzleProgress.IsTargetCompleted(PuzzleId, targetId);
    }

    internal bool TryGetPlacementProgress(string pieceId, out string slotId)
    {
        slotId = null;
        PuzzleProgressManager progressManager = GameServices.PuzzleProgress;
        return progressManager != null &&
            progressManager.TryGetPlacement(PuzzleId, pieceId, out slotId);
    }

    internal void RemovePlacementProgress(string pieceId)
    {
        GameServices.PuzzleProgress?.RemovePlacement(PuzzleId, pieceId);
    }

    internal void ClearPlacementProgress()
    {
        GameServices.PuzzleProgress?.ClearPlacementProgress(PuzzleId);
    }

    internal void ClearScrewProgress()
    {
        GameServices.PuzzleProgress?.ClearScrewProgress(PuzzleId);
    }

    internal void ClearCutProgress()
    {
        GameServices.PuzzleProgress?.ClearCutProgress(PuzzleId);
    }

    internal void ClearSewProgress()
    {
        GameServices.PuzzleProgress?.ClearSewProgress(PuzzleId);
    }

    public void NotifyRunnerClosed(IPuzzleRunner closedRunner)
    {
        if (activeRunner != closedRunner)
        {
            return;
        }

        CancelAutomaticClose();
        activeRunner = null;
        activeActor = null;
        if (activePuzzle == this)
        {
            activePuzzle = null;
        }
        if (state == PuzzleState.InProgress)
        {
            SetPuzzleState(PuzzleState.Available);
        }

        RestoreGameStateIfNeeded();

    }

    protected virtual void SetPuzzleState(PuzzleState nextState)
    {
        if (state == nextState)
        {
            return;
        }

        if (nextState != PuzzleState.Completed && nextState != PuzzleState.Rewarded)
        {
            CancelAutomaticClose();
        }

        PuzzleState previousState = state;
        state = nextState;
        GameServices.PuzzleProgress?.SetState(PuzzleId, nextState);
        EventBus.Publish(new PuzzleStateChangedEvent(this, previousState, nextState));
    }

    private void ScheduleAutomaticClose()
    {
        if (autoCloseRoutine != null)
        {
            return;
        }

        float delay = definition.AutoClosePopupDelay;
        if (delay <= 0f)
        {
            ClosePuzzle();
            return;
        }

        if (activeRunner != null)
        {
            autoCloseRoutine = StartCoroutine(CloseAutomaticallyAfterDelay(activeRunner, delay));
        }
    }

    private IEnumerator CloseAutomaticallyAfterDelay(IPuzzleRunner scheduledRunner, float delay)
    {
        yield return new WaitForSecondsRealtime(delay);
        autoCloseRoutine = null;
        if (activeRunner == scheduledRunner && definition != null && definition.AutoClosePopupOnComplete)
        {
            ClosePuzzle();
        }
    }

    private void CancelAutomaticClose()
    {
        if (autoCloseRoutine != null)
        {
            StopCoroutine(autoCloseRoutine);
            autoCloseRoutine = null;
        }
    }

    private bool HasStartRequirements()
    {
        ItemDefinition installedItem = null;
        PuzzlePopupBase popup = popupPrefabOverride;
        if (popup == null && definition != null)
        {
            popup = definition.PopupPrefab;
        }

        if (popup is DoorPuzzlePopup door && definition != null && !definition.ConsumeRequirementsOnStart &&
            TryGetPlacementProgress(DoorPuzzlePopup.DoorknobPlacementId, out string slotId) &&
            slotId == DoorPuzzlePopup.DoorknobSlotId)
        {
            installedItem = door.DoorknobItem;
        }

        return PuzzleRequirementEvaluator.HasStartRequirements(definition, GameServices.Inventory, installedItem);
    }

    private bool ConsumeStartRequirements()
    {
        return PuzzleRequirementEvaluator.ConsumeStartRequirements(definition, GameServices.Inventory);
    }

    private bool CanGrantRewards()
    {
        return PuzzleRewardGrantor.CanGrantRewards(definition, GameServices.Inventory);
    }

    private void GrantRewards()
    {
        PuzzleRewardGrantor.GrantRewards(definition, GameServices.Inventory, this);
    }

    private void EnterPuzzleState()
    {
        GameManager gameManager = GameServices.Manager;
        if (gameManager == null)
        {
            return;
        }

        if (!hasStateBeforePuzzle)
        {
            stateBeforePuzzle = gameManager.CurrentState;
            hasStateBeforePuzzle = true;
        }

        gameManager.SetState(GameState.Puzzle);
    }

    private void RestoreGameStateIfNeeded()
    {
        if (!hasStateBeforePuzzle)
        {
            return;
        }

        GameManager gameManager = GameServices.Manager;
        if (gameManager != null && gameManager.CurrentState == GameState.Puzzle)
        {
            gameManager.SetState(stateBeforePuzzle == GameState.Puzzle ? GameState.Playing : stateBeforePuzzle);
        }

        hasStateBeforePuzzle = false;
        stateBeforePuzzle = GameState.Playing;
    }

    private void PublishBlocked(string message)
    {
        EventBus.Publish(new InteractionBlockedEvent(message));
    }

    private PuzzleContext CreateContext(GameObject actor)
    {
        return new PuzzleContext(this, actor);
    }

    private IPuzzleRunner ResolveRunner()
    {
        if (runner != null)
        {
            return runner;
        }

        if (puzzleRunner is IPuzzleRunner configuredRunner)
        {
            runner = configuredRunner;
            return runner;
        }

        MonoBehaviour[] behaviours = GetComponents<MonoBehaviour>();
        for (int i = 0; i < behaviours.Length; i++)
        {
            if (behaviours[i] != this && behaviours[i] is IPuzzleRunner foundRunner)
            {
                runner = foundRunner;
                puzzleRunner = behaviours[i];
                return runner;
            }
        }

        PopupPuzzleRunner fallbackRunner = gameObject.AddComponent<PopupPuzzleRunner>();
        runner = fallbackRunner;
        puzzleRunner = fallbackRunner;
        return runner;
    }

    private string MissingRequirementsMessage => definition != null
        ? definition.MissingRequirementsMessage
        : "You do not have the required item.";

    private string RewardBlockedMessage => definition != null
        ? definition.RewardBlockedMessage
        : "You cannot receive the reward.";
}
