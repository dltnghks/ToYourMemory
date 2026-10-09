using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
public sealed class DialogueManager : MonoBehaviour
{
    private const string DefaultDatabaseResourcesPath = "Data/Dialogue/DialogueDatabase";
    private const string DialogueActionMapName = "Dialogue";
    private const string DialogueAdvanceActionName = "Advance";

    [SerializeField] private DialogueDatabase database;
    [SerializeField] private FixedDialoguePresenter fixedPresenter;
    [SerializeField] private BubbleDialoguePresenter bubblePresenter;

    private readonly Queue<DialogueSession> queuedSessions = new Queue<DialogueSession>();

    private DialoguePresenterBase activePresenter;
    private DialogueGroupAsset currentGroup;
    private PlayerInput dialoguePlayerInput;
    private InputAction dialogueAdvanceAction;
    private string actionMapBeforeDialogue;
    private int currentLineIndex = -1;
    private int nextSessionId = 1;
    private GameState stateBeforePause;
    private bool pausedByDialogue;
    private bool isEndingSession;
    private bool isAdvancing;
    private bool presentationSuppressed;
    private bool loggedMissingDialogueAction;
    private DialogueSession currentSession;

    public static DialogueManager Instance { get; private set; }

    public bool IsPlaying => currentGroup != null;
    public DialogueGroupAsset CurrentGroup => currentGroup;
    public int CurrentSessionId => IsPlaying ? currentSession.Id : 0;
    public DialogueLineDefinition CurrentLine => IsPlaying && currentLineIndex >= 0 && currentLineIndex < currentGroup.Lines.Count
        ? currentGroup.Lines[currentLineIndex]
        : null;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        EnsureDatabase();
    }

    private void OnEnable()
    {
        EventBus.Subscribe<DialogueStartRequestedEvent>(HandleDialogueStartRequested);
    }

    private void OnDisable()
    {
        EventBus.Unsubscribe<DialogueStartRequestedEvent>(HandleDialogueStartRequested);
        StopAll(DialogueEndReason.Cancelled);
        presentationSuppressed = false;
    }

    private void OnDestroy()
    {
        UnbindDialogueInput();

        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void Update()
    {
        if (IsPlaying && dialoguePlayerInput == null)
        {
            TryBindDialogueInput();
        }
    }

    public bool Play(string groupId)
    {
        return RequestPlay(groupId, DialogueRequestPolicy.Queue).IsAccepted;
    }

    public bool Play(DialogueGroupAsset group)
    {
        return RequestPlay(group, DialogueRequestPolicy.Queue).IsAccepted;
    }

    public DialoguePlayResult RequestPlay(string groupId, DialogueRequestPolicy policy = DialogueRequestPolicy.Queue)
    {
        if (string.IsNullOrWhiteSpace(groupId))
        {
            Debug.LogWarning("Cannot play dialogue with an empty GroupId.", this);
            return new DialoguePlayResult(0, DialoguePlayStatus.Rejected);
        }

        if (database == null)
        {
            Debug.LogError("DialogueDatabase is not assigned.", this);
            return new DialoguePlayResult(0, DialoguePlayStatus.Rejected);
        }

        return RequestPlay(database.FindGroup(groupId), policy);
    }

    public DialoguePlayResult RequestPlay(DialogueGroupAsset group, DialogueRequestPolicy policy = DialogueRequestPolicy.Queue)
    {
        if (group == null || group.Lines == null || group.Lines.Count == 0)
        {
            Debug.LogWarning("Cannot play a null or empty dialogue group.", this);
            return new DialoguePlayResult(0, DialoguePlayStatus.Rejected);
        }

        if (IsPlaying || isEndingSession)
        {
            if (policy == DialogueRequestPolicy.IgnoreIfPlaying)
            {
                return new DialoguePlayResult(0, DialoguePlayStatus.Rejected);
            }

            DialogueSession queuedSession = CreateSession(group);
            if (policy == DialogueRequestPolicy.Interrupt && IsPlaying && !isEndingSession)
            {
                EndCurrentSession(DialogueEndReason.Interrupted, false);
                BeginSession(queuedSession);
                return new DialoguePlayResult(queuedSession.Id, DialoguePlayStatus.Started);
            }

            queuedSessions.Enqueue(queuedSession);
            return new DialoguePlayResult(queuedSession.Id, DialoguePlayStatus.Queued);
        }

        DialogueSession session = CreateSession(group);
        BeginSession(session);
        return new DialoguePlayResult(session.Id, DialoguePlayStatus.Started);
    }

    public void Advance()
    {
        UIManager uiManager = GameServices.UI;
        if (uiManager != null && uiManager.HasOpenPopup)
        {
            return;
        }

        Advance(true);
    }

    private void Advance(bool playSound)
    {
        if (!IsPlaying || isAdvancing)
        {
            return;
        }

        if (playSound && CurrentLine != null && GameServices.Audio != null)
        {
            GameServices.Audio.Play(SoundId.UiDialogueAdvance);
        }

        if (activePresenter != null && activePresenter.TryCompleteCurrentLine())
        {
            return;
        }

        isAdvancing = true;
        int advancingSessionId = currentSession.Id;

        try
        {
            DialogueLineDefinition previousLine = CurrentLine;
            if (previousLine != null)
            {
                PublishEvent(previousLine, DialogueEventTiming.After);
            }

            if (!IsCurrentSession(advancingSessionId))
            {
                return;
            }

            currentLineIndex++;
            if (currentLineIndex >= currentGroup.Lines.Count)
            {
                EndCurrentSession(DialogueEndReason.Completed, true);
                return;
            }

            DialogueLineDefinition line = CurrentLine;
            PublishEvent(line, DialogueEventTiming.Before);
            if (!IsCurrentSession(advancingSessionId))
            {
                return;
            }

            if (activePresenter == null)
            {
                Debug.LogError("Dialogue presenter is not assigned.", this);
                EndCurrentSession(DialogueEndReason.Cancelled, true);
                return;
            }

            if (activePresenter is BubbleDialoguePresenter bubbleDialoguePresenter)
            {
                DialogueAnchor anchor = DialogueAnchorResolver.Resolve(line.AnchorDefinition);
                bubbleDialoguePresenter.SetAnchor(anchor);
            }

            DialogueCharacterDefinition character = database != null && database.CharacterCatalog != null
                ? database.CharacterCatalog.FindCharacter(line.SpeakerId)
                : null;
            string displayName = !string.IsNullOrWhiteSpace(line.Name)
                ? line.Name
                : character != null ? character.DisplayName : null;
            activePresenter.ShowLine(line, line.Text, displayName,
                character != null ? character.GetPortrait(line.Emotion) : null);
            if (presentationSuppressed)
            {
                activePresenter.SetTemporarilyHidden(true);
            }
        }
        finally
        {
            isAdvancing = false;
        }
    }

    public void Stop()
    {
        StopAll(DialogueEndReason.Cancelled);
    }

    public void SetPresentationSuppressed(bool suppressed)
    {
        presentationSuppressed = suppressed;
        activePresenter?.SetTemporarilyHidden(suppressed);
    }

    public void SetDatabase(DialogueDatabase dialogueDatabase)
    {
        database = dialogueDatabase;
    }

    public void SetPresenter(FixedDialoguePresenter presenter)
    {
        fixedPresenter = presenter;
    }

    public void SetPresenter(BubbleDialoguePresenter presenter)
    {
        bubblePresenter = presenter;
    }

    private void HandleDialogueStartRequested(DialogueStartRequestedEvent eventData)
    {
        RequestPlay(eventData.Group, eventData.Policy);
    }

    private void BeginSession(DialogueSession session)
    {
        currentSession = session;
        currentGroup = session.Group;
        currentLineIndex = -1;
        EnsurePresenter();
        if (activePresenter == null)
        {
            Debug.LogError("Dialogue presenter is not assigned.", this);
            EndCurrentSession(DialogueEndReason.Cancelled, true);
            return;
        }

        ApplyPauseState(true);
        TryBindDialogueInput();
        EventBus.Publish(new DialogueStartedEvent(session.Id, session.Group));

        if (IsCurrentSession(session.Id))
        {
            Advance(false);
        }
    }

    private void EndCurrentSession(DialogueEndReason reason, bool startNextSession)
    {
        if (!IsPlaying)
        {
            if (startNextSession && !isEndingSession)
            {
                StartNextQueuedSession();
            }

            return;
        }

        DialogueSession endedSession = currentSession;
        if (activePresenter != null)
        {
            activePresenter.Hide();
        }

        activePresenter = null;
        currentGroup = null;
        currentLineIndex = -1;
        currentSession = default;
        UnbindDialogueInput();
        ApplyPauseState(false);

        bool wasEndingSession = isEndingSession;
        isEndingSession = true;
        EventBus.Publish(new DialogueEndedEvent(endedSession.Id, endedSession.Group, reason));
        if (reason == DialogueEndReason.Completed)
        {
            EventBus.Publish(new DialogueFinishedEvent(endedSession.Group));
        }

        isEndingSession = wasEndingSession;
        if (startNextSession && !isEndingSession)
        {
            StartNextQueuedSession();
        }
    }

    private void StopAll(DialogueEndReason reason)
    {
        bool wasEndingSession = isEndingSession;
        isEndingSession = true;
        EndCurrentSession(reason, false);

        int queuedCount = queuedSessions.Count;
        for (int i = 0; i < queuedCount; i++)
        {
            DialogueSession queuedSession = queuedSessions.Dequeue();
            EventBus.Publish(new DialogueEndedEvent(queuedSession.Id, queuedSession.Group, reason));
        }

        isEndingSession = wasEndingSession;
        UnbindDialogueInput();
    }

    private void StartNextQueuedSession()
    {
        if (IsPlaying || isEndingSession || queuedSessions.Count == 0)
        {
            return;
        }

        BeginSession(queuedSessions.Dequeue());
    }

    private void PublishEvent(DialogueLineDefinition line, DialogueEventTiming timing)
    {
        if (line == null || line.EventDefinition == null || line.EventTiming != timing)
        {
            return;
        }

        DialogueEventDefinition gameEvent = line.EventDefinition;

        EventBus.Publish(new DialogueEventTriggeredEvent(
            gameEvent,
            currentGroup,
            line.DialogueId,
            currentSession.Id,
            timing));
    }

    private void EnsureDatabase()
    {
        if (database != null)
        {
            return;
        }

        database = Resources.Load<DialogueDatabase>(DefaultDatabaseResourcesPath);
        if (database == null)
        {
            Debug.LogError($"DialogueDatabase could not be loaded from Resources: {DefaultDatabaseResourcesPath}", this);
        }
    }

    private void EnsurePresenter()
    {
        activePresenter = currentGroup != null && currentGroup.PresentationType == DialoguePresentationType.SpeechBubble
            ? bubblePresenter
            : fixedPresenter;

        if (activePresenter != null)
        {
            return;
        }

        UIManager uiManager = GameServices.UI;
        ResourceManager resourceManager = GameServices.Resources;
        if (uiManager == null || uiManager.OverlayRoot == null || resourceManager == null)
        {
            Debug.LogError("Dialogue presenter dependencies are missing.", this);
            return;
        }

        if (currentGroup != null && currentGroup.PresentationType == DialoguePresentationType.SpeechBubble)
        {
            bubblePresenter = uiManager.CreateOverlay<BubbleDialoguePresenter>();
            activePresenter = bubblePresenter;
            return;
        }

        fixedPresenter = uiManager.CreateOverlay<FixedDialoguePresenter>();
        activePresenter = fixedPresenter;
    }

    private void TryBindDialogueInput()
    {
        if (!IsPlaying || dialoguePlayerInput != null)
        {
            return;
        }

        PlayerInput playerInput = FindFirstObjectByType<PlayerInput>();
        if (playerInput == null || playerInput.actions == null)
        {
            return;
        }

        InputActionMap dialogueMap = playerInput.actions.FindActionMap(DialogueActionMapName, false);
        InputAction advanceAction = dialogueMap != null
            ? dialogueMap.FindAction(DialogueAdvanceActionName, false)
            : null;
        if (advanceAction == null)
        {
            if (!loggedMissingDialogueAction)
            {
                Debug.LogWarning("Dialogue input action 'Dialogue/Advance' is missing from PlayerInput.", this);
                loggedMissingDialogueAction = true;
            }

            return;
        }

        actionMapBeforeDialogue = playerInput.currentActionMap != null
            ? playerInput.currentActionMap.name
            : string.Empty;
        playerInput.SwitchCurrentActionMap(DialogueActionMapName);
        dialoguePlayerInput = playerInput;
        dialogueAdvanceAction = playerInput.currentActionMap != null
            ? playerInput.currentActionMap.FindAction(DialogueAdvanceActionName, false)
            : null;
        if (dialogueAdvanceAction == null)
        {
            UnbindDialogueInput();
            return;
        }

        dialogueAdvanceAction.performed += HandleDialogueAdvancePerformed;
    }

    private void UnbindDialogueInput()
    {
        if (dialogueAdvanceAction != null)
        {
            dialogueAdvanceAction.performed -= HandleDialogueAdvancePerformed;
        }

        if (dialoguePlayerInput != null &&
            dialoguePlayerInput.currentActionMap != null &&
            dialoguePlayerInput.currentActionMap.name == DialogueActionMapName &&
            !string.IsNullOrWhiteSpace(actionMapBeforeDialogue) &&
            dialoguePlayerInput.actions != null &&
            dialoguePlayerInput.actions.FindActionMap(actionMapBeforeDialogue, false) != null)
        {
            dialoguePlayerInput.SwitchCurrentActionMap(actionMapBeforeDialogue);
        }

        dialogueAdvanceAction = null;
        dialoguePlayerInput = null;
        actionMapBeforeDialogue = null;
    }

    private void HandleDialogueAdvancePerformed(InputAction.CallbackContext context)
    {
        Advance();
    }

    private bool IsCurrentSession(int sessionId)
    {
        return IsPlaying && currentSession.Id == sessionId;
    }

    private DialogueSession CreateSession(DialogueGroupAsset group)
    {
        DialogueSession session = new DialogueSession(nextSessionId, group);
        nextSessionId++;
        return session;
    }

    private void ApplyPauseState(bool shouldPause)
    {
        if (currentGroup == null || !currentGroup.PauseGame)
        {
            if (!shouldPause && pausedByDialogue && GameServices.Manager != null)
            {
                GameServices.Manager.SetState(stateBeforePause);
                pausedByDialogue = false;
            }

            return;
        }

        GameManager gameManager = GameServices.Manager;
        if (gameManager == null)
        {
            return;
        }

        if (shouldPause && !pausedByDialogue &&
            (gameManager.CurrentState == GameState.Playing || gameManager.CurrentState == GameState.Puzzle))
        {
            stateBeforePause = gameManager.CurrentState;
            pausedByDialogue = true;
            gameManager.Pause();
        }
        else if (!shouldPause && pausedByDialogue)
        {
            gameManager.SetState(stateBeforePause);
            pausedByDialogue = false;
        }
    }

    private readonly struct DialogueSession
    {
        public DialogueSession(int id, DialogueGroupAsset group)
        {
            Id = id;
            Group = group;
        }

        public int Id { get; }
        public DialogueGroupAsset Group { get; }
    }
}

public readonly struct DialogueEventTriggeredEvent
{
    public DialogueEventTriggeredEvent(DialogueEventDefinition gameEvent, string dialogueId)
        : this(gameEvent, null, dialogueId, 0, DialogueEventTiming.Before)
    {
    }

    public DialogueEventTriggeredEvent(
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
