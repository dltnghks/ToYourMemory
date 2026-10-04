using UnityEngine;

[DisallowMultipleComponent]
public sealed class PuzzleCompletionUnlocks : MonoBehaviour
{
    [SerializeField] private PuzzleController prerequisite;
    [SerializeField] private PuzzleController[] puzzles = new PuzzleController[0];

    private bool hasStarted;

    private void OnEnable()
    {
        EventBus.Subscribe<PuzzleStateChangedEvent>(HandleStateChanged);
        if (hasStarted)
        {
            RefreshState();
        }
    }

    private void Start()
    {
        hasStarted = true;
        RefreshState();
    }

    private void OnDisable()
    {
        EventBus.Unsubscribe<PuzzleStateChangedEvent>(HandleStateChanged);
    }

    public void RefreshState()
    {
        if (prerequisite != null &&
            (prerequisite.State == PuzzleState.Completed || prerequisite.State == PuzzleState.Rewarded))
        {
            foreach (PuzzleController puzzle in puzzles)
            {
                puzzle?.SetAvailable();
            }
        }
    }

    private void HandleStateChanged(PuzzleStateChangedEvent eventData)
    {
        if (eventData.Puzzle == prerequisite)
        {
            RefreshState();
        }
    }
}
