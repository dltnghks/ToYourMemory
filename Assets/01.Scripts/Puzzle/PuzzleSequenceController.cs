using System.Collections;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class PuzzleSequenceController : MonoBehaviour
{
    [Header("Puzzle Sequence")]
    [Tooltip("Puzzles are opened in this order after the previous puzzle is completed.")]
    [SerializeField] private PuzzleController[] puzzles;
    [SerializeField] private PuzzleInteractable puzzleInteractable;

    private Coroutine transitionCoroutine;

    private void Start()
    {
        LockFollowingPuzzles();
        AssignCurrentPuzzleInteractable();
    }

    private void OnEnable()
    {
        EventBus.Subscribe<PuzzleCompletedEvent>(HandlePuzzleCompleted);
    }

    private void OnDisable()
    {
        EventBus.Unsubscribe<PuzzleCompletedEvent>(HandlePuzzleCompleted);

        if (transitionCoroutine != null)
        {
            StopCoroutine(transitionCoroutine);
            transitionCoroutine = null;
        }
    }

    private void HandlePuzzleCompleted(PuzzleCompletedEvent eventData)
    {
        if (transitionCoroutine != null || puzzles == null || puzzles.Length < 2 || eventData.Puzzle == null)
        {
            return;
        }

        for (int i = 0; i < puzzles.Length - 1; i++)
        {
            if (puzzles[i] != eventData.Puzzle || puzzles[i + 1] == null)
            {
                continue;
            }

            transitionCoroutine = StartCoroutine(TransitionToNextPuzzle(puzzles[i], puzzles[i + 1]));
            return;
        }
    }

    private IEnumerator TransitionToNextPuzzle(PuzzleController completedPuzzle, PuzzleController nextPuzzle)
    {
        completedPuzzle.ClosePuzzle();

        while (completedPuzzle.IsPuzzleOpen)
        {
            yield return null;
        }

        if (nextPuzzle.State == PuzzleState.Completed || nextPuzzle.State == PuzzleState.Rewarded)
        {
            transitionCoroutine = null;
            yield break;
        }

        nextPuzzle.SetAvailable();
        puzzleInteractable?.SetPuzzleController(nextPuzzle);
        if (!nextPuzzle.OpenPuzzle(null))
        {
            Debug.LogError($"Failed to open the next puzzle '{nextPuzzle.PuzzleId}'.", this);
        }

        transitionCoroutine = null;
    }

    private void LockFollowingPuzzles()
    {
        if (puzzles == null)
        {
            return;
        }

        for (int i = 1; i < puzzles.Length; i++)
        {
            PuzzleController puzzle = puzzles[i];
            if (puzzle != null && puzzle.State == PuzzleState.Available)
            {
                puzzle.SetLocked();
            }
        }
    }

    private void AssignCurrentPuzzleInteractable()
    {
        if (puzzleInteractable == null || puzzles == null)
        {
            return;
        }

        for (int i = 0; i < puzzles.Length; i++)
        {
            PuzzleController puzzle = puzzles[i];
            if (puzzle != null && puzzle.State != PuzzleState.Completed && puzzle.State != PuzzleState.Rewarded)
            {
                puzzleInteractable.SetPuzzleController(puzzle);
                return;
            }
        }

        puzzleInteractable.SetPuzzleController(puzzles[puzzles.Length - 1]);
    }
}
