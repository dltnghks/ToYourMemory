using UnityEngine;

[DisallowMultipleComponent]
public sealed class SequenceRunner : MonoBehaviour
{
    public static SequenceRunner Instance { get; private set; }

    private EventSequenceAsset currentSequence;
    private int currentStepIndex;
    private bool isRunning;

    public bool IsRunning => isRunning;
    public EventSequenceAsset CurrentSequence => currentSequence;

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
        EventBus.Subscribe<PuzzleStateChangedEvent>(HandlePuzzleStateChanged);
    }

    private void OnDisable()
    {
        EventBus.Unsubscribe<PuzzleStateChangedEvent>(HandlePuzzleStateChanged);
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void HandlePuzzleStateChanged(PuzzleStateChangedEvent eventData)
    {
        if (eventData.Puzzle == null || eventData.Puzzle.Definition == null)
        {
            return;
        }

        EventSequenceAsset sequence = eventData.Puzzle.Definition.FindTransitionSequence(eventData.PreviousState, eventData.CurrentState);
        if (sequence == null && eventData.CurrentState == PuzzleState.Completed)
        {
            sequence = eventData.Puzzle.Definition.CompletionSequence;
        }

        Play(sequence);
    }

    public bool Play(EventSequenceAsset sequence)
    {
        if (sequence == null || sequence.Steps == null || sequence.Steps.Count == 0)
        {
            return false;
        }

        if (isRunning)
        {
            Debug.LogWarning("Cannot start an event sequence while another sequence is running.", this);
            return false;
        }

        currentSequence = sequence;
        currentStepIndex = 0;
        isRunning = true;
        ExecuteCurrentStep();
        return true;
    }

    public void Stop()
    {
        currentSequence = null;
        currentStepIndex = 0;
        isRunning = false;
    }

    private void ExecuteCurrentStep()
    {
        if (!isRunning || currentSequence == null || currentStepIndex >= currentSequence.Steps.Count)
        {
            FinishSequence();
            return;
        }

        SequenceStepAsset step = currentSequence.Steps[currentStepIndex];
        if (step == null)
        {
            currentStepIndex++;
            ExecuteCurrentStep();
            return;
        }

        step.Execute(HandleCurrentStepCompleted);
    }

    private void HandleCurrentStepCompleted()
    {
        if (!isRunning)
        {
            return;
        }

        currentStepIndex++;
        ExecuteCurrentStep();
    }

    private void FinishSequence()
    {
        EventSequenceAsset completedSequence = currentSequence;
        currentSequence = null;
        currentStepIndex = 0;
        isRunning = false;
        EventBus.Publish(new EventSequenceFinishedEvent(completedSequence));
    }
}

