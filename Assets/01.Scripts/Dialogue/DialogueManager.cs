using System;
using UnityEngine;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
public sealed class DialogueManager : MonoBehaviour
{
    public static DialogueManager Instance { get; private set; }

    [SerializeField] private DialogueDatabase database;
    [SerializeField] private FixedDialoguePresenter fixedPresenter;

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
        if (!IsPlaying || fixedPresenter == null || !fixedPresenter.IsVisible || Keyboard.current == null)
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
        if (group == null || group.Lines == null || group.Lines.Count == 0)
        {
            Debug.LogWarning($"Dialogue group not found or empty: {groupId}", this);
            return false;
        }

        StopCurrentDialogue(false);
        EnsurePresenter();
        currentGroup = group;
        currentLineIndex = -1;
        ApplyPauseState(true);
        Advance();
        return true;
    }

    public bool Play(DialogueGroupAsset group)
    {
        if (group == null || group.Lines == null || group.Lines.Count == 0)
        {
            Debug.LogWarning("Cannot play a null or empty dialogue group.", this);
            return false;
        }

        StopCurrentDialogue(false);
        EnsurePresenter();
        currentGroup = group;
        currentLineIndex = -1;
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
            StopCurrentDialogue(false);
            return;
        }

        DialogueLineDefinition line = CurrentLine;
        PublishEvent(line, DialogueEventTiming.Before);

        if (fixedPresenter == null)
        {
            Debug.LogError("FixedDialoguePresenter is not assigned.", this);
            StopCurrentDialogue(false);
            return;
        }

        fixedPresenter.ShowLine(line, LocalizationManager.ResolveText(line.Text));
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

        if (fixedPresenter != null)
        {
            fixedPresenter.Hide();
        }

        currentGroup = null;
        currentLineIndex = -1;
        ApplyPauseState(false);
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
        if (fixedPresenter != null)
        {
            return;
        }

        UIManager uiManager = GameServices.UI;
        if (uiManager == null || uiManager.OverlayRoot == null)
        {
            return;
        }

        fixedPresenter = uiManager.OverlayRoot.GetComponent<FixedDialoguePresenter>();
        if (fixedPresenter == null)
        {
            fixedPresenter = uiManager.OverlayRoot.gameObject.AddComponent<FixedDialoguePresenter>();
        }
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
