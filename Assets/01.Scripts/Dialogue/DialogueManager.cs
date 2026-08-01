using System;
using UnityEngine;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
public sealed class DialogueManager : MonoBehaviour
{
    private const string DefaultDatabaseResourcesPath = "Data/Dialogue/DialogueDatabase";

    public static DialogueManager Instance { get; private set; }

    [SerializeField] private DialogueDatabase database;
    [SerializeField] private FixedDialoguePresenter fixedPresenter;
    [SerializeField] private BubbleDialoguePresenter bubblePresenter;

    private DialoguePresenterBase activePresenter;
    private DialogueGroupAsset currentGroup;
    private int currentLineIndex = -1;
    private GameState stateBeforePause;
    private bool pausedByDialogue;

    public bool IsPlaying => currentGroup != null;
    public DialogueGroupAsset CurrentGroup => currentGroup;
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
    }

    private void HandleDialogueStartRequested(DialogueStartRequestedEvent eventData)
    {
        Play(eventData.Group);
    }

    private void Update()
    {
        if (!IsPlaying || activePresenter == null || !activePresenter.IsVisible || Keyboard.current == null)
        {
            return;
        }

        if (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.spaceKey.wasPressedThisFrame)
        {
            Advance();
        }
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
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
    public bool Play(string groupId)
    {
        if (string.IsNullOrWhiteSpace(groupId))
        {
            Debug.LogWarning("Cannot play dialogue with an empty GroupId.", this);
            return false;
        }

        if (database == null)
        {
            Debug.LogError("DialogueDatabase is not assigned.", this);
            return false;
        }

        DialogueGroupAsset group = database.FindGroup(groupId);
        return Play(group);
    }

    public bool Play(DialogueGroupAsset group)
    {
        if (group == null || group.Lines == null || group.Lines.Count == 0)
        {
            Debug.LogWarning("Cannot play a null or empty dialogue group.", this);
            return false;
        }

        StopCurrentDialogue(false);
        currentGroup = group;
        currentLineIndex = -1;
        EnsurePresenter();
        ApplyPauseState(true);
        Advance();
        return true;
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

    public void Advance()
    {
        if (!IsPlaying)
        {
            return;
        }

        DialogueLineDefinition previousLine = CurrentLine;
        if (previousLine != null)
        {
            PublishEvent(previousLine, DialogueEventTiming.After);
        }

        currentLineIndex++;
        if (currentLineIndex >= currentGroup.Lines.Count)
        {
            StopCurrentDialogue(true);
            return;
        }

        DialogueLineDefinition line = CurrentLine;
        PublishEvent(line, DialogueEventTiming.Before);

        if (activePresenter == null)
        {
            Debug.LogError("Dialogue presenter is not assigned.", this);
            StopCurrentDialogue(false);
            return;
        }

        if (activePresenter is BubbleDialoguePresenter bubblePresenter)
        {
            DialogueAnchorDefinition anchorDefinition = database != null ? database.FindAnchor(line.AnchorId) : null;
            DialogueAnchor anchor = DialogueAnchorResolver.Resolve(anchorDefinition);
            bubblePresenter.SetAnchor(anchor);
        }

        activePresenter.ShowLine(line, LocalizationManager.ResolveText(line.Text));
    }

    public void Stop()
    {
        StopCurrentDialogue(false);
    }

    private void StopCurrentDialogue(bool completed)
    {
        if (currentGroup == null)
        {
            return;
        }

        DialogueGroupAsset finishedGroup = currentGroup;
        if (activePresenter != null)
        {
            activePresenter.Hide();
        }

        activePresenter = null;
        currentGroup = null;
        currentLineIndex = -1;
        ApplyPauseState(false);

        if (completed)
        {
            EventBus.Publish(new DialogueFinishedEvent(finishedGroup));
        }
    }

    private void PublishEvent(DialogueLineDefinition line, DialogueEventTiming timing)
    {
        if (line == null || string.IsNullOrWhiteSpace(line.EventId) || line.EventTiming != timing || database == null)
        {
            return;
        }

        DialogueEventDefinition gameEvent = database.FindEvent(line.EventId);
        if (gameEvent == null)
        {
            Debug.LogWarning($"Dialogue event not found: {line.EventId}", this);
            return;
        }

        EventBus.Publish(new DialogueEventTriggeredEvent(gameEvent, line.DialogueId));
    }

    private void EnsurePresenter()
    {
        if (currentGroup != null && currentGroup.PresentationType == DialoguePresentationType.SpeechBubble)
        {
            activePresenter = bubblePresenter;
        }
        else
        {
            activePresenter = fixedPresenter;
        }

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
            bubblePresenter = resourceManager.InstantiatePrefab<BubbleDialoguePresenter>("UI/Dialogue/BubbleDialoguePresenter", uiManager.OverlayRoot);
            activePresenter = bubblePresenter;
            return;
        }

        fixedPresenter = resourceManager.InstantiatePrefab<FixedDialoguePresenter>("UI/Dialogue/FixedDialoguePresenter", uiManager.OverlayRoot);
        activePresenter = fixedPresenter;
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
}

public readonly struct DialogueEventTriggeredEvent
{
    public DialogueEventTriggeredEvent(DialogueEventDefinition gameEvent, string dialogueId)
    {
        Event = gameEvent;
        DialogueId = dialogueId;
    }

    public DialogueEventDefinition Event { get; }
    public string DialogueId { get; }
}






