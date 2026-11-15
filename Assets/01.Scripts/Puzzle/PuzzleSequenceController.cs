using System.Collections;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class PuzzleSequenceController : MonoBehaviour
{
    [Header("Puzzle Sequence")]
    [Tooltip("Puzzles are opened in this order after the previous puzzle is completed.")]
    [SerializeField] private PuzzleController[] puzzles;
    [SerializeField] private PuzzleInteractable puzzleInteractable;
    [Tooltip("Close the completed popup and automatically open the next puzzle when the player completes an open puzzle.")]
    [SerializeField] private bool autoOpenNextPuzzle;

    private Coroutine transitionCoroutine;

    public PuzzleController FirstPuzzle => puzzles != null && puzzles.Length > 0 ? puzzles[0] : null;

    public bool TryRestartFromFirstPuzzle(PuzzleController failedPuzzle)
    {
        if (FirstPuzzle == null || failedPuzzle == null || failedPuzzle.IsSolved ||
            System.Array.IndexOf(puzzles, failedPuzzle) < 0)
        {
            return false;
        }

        if (transitionCoroutine != null)
        {
            StopCoroutine(transitionCoroutine);
            transitionCoroutine = null;
        }

        for (int i = 0; i < puzzles.Length; i++)
        {
            PuzzleController puzzle = puzzles[i];
            if (puzzle == null)
            {
                continue;
            }

            puzzle.ResetProgressToAvailable();
            if (i > 0)
            {
                puzzle.SetLocked();
            }
        }

        AssignCurrentPuzzleInteractable();
        return true;
    }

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

            bool openNext = autoOpenNextPuzzle && eventData.Puzzle.IsPuzzleOpen;
            if (openNext || (eventData.Puzzle.Definition != null && eventData.Puzzle.Definition.AutoClosePopupOnComplete))
            {
                transitionCoroutine = StartCoroutine(TransitionToNextPuzzle(
                    puzzles[i], puzzles[i + 1], eventData.Puzzle.ActiveActor, openNext));
            }
            else
            {
                AdvanceToNextPuzzle(puzzles[i + 1]);
            }

            return;
        }
    }

    private IEnumerator TransitionToNextPuzzle(
        PuzzleController completedPuzzle, PuzzleController nextPuzzle, GameObject actor, bool openNext)
    {
        yield return null;

        if (openNext && completedPuzzle.IsPuzzleOpen &&
            (completedPuzzle.Definition == null || !completedPuzzle.Definition.AutoClosePopupOnComplete))
        {
            completedPuzzle.ClosePuzzle();
        }

        while (completedPuzzle.IsPuzzleOpen)
        {
            yield return null;
        }

        if (openNext)
        {
            PuzzleCameraPresentation presentation = completedPuzzle.GetComponentInParent<PuzzleCameraPresentation>();
            if (presentation != null && presentation.isActiveAndEnabled)
            {
                presentation.PrepareForNextPuzzle(completedPuzzle);
            }
        }

        AdvanceToNextPuzzle(nextPuzzle);
        transitionCoroutine = null;
        if (openNext)
        {
            puzzleInteractable?.PointerInteract(actor);
        }
    }

    private void AdvanceToNextPuzzle(PuzzleController nextPuzzle)
    {
        if (nextPuzzle.State == PuzzleState.Completed || nextPuzzle.State == PuzzleState.Rewarded)
        {
            return;
        }

        nextPuzzle.SetAvailable();
        puzzleInteractable?.SetPuzzleController(nextPuzzle);
    }

    private void LockFollowingPuzzles()
    {
        if (puzzles == null)
        {
            return;
        }

        bool previousPuzzlesCompleted = true;
        for (int i = 0; i < puzzles.Length; i++)
        {
            PuzzleController puzzle = puzzles[i];
            if (puzzle == null)
            {
                previousPuzzlesCompleted = false;
                continue;
            }

            if (i > 0)
            {
                if (previousPuzzlesCompleted)
                {
                    puzzle.SetAvailable();
                }
                else if (puzzle.State == PuzzleState.Available)
                {
                    puzzle.SetLocked();
                }
            }

            previousPuzzlesCompleted &= puzzle.State == PuzzleState.Completed || puzzle.State == PuzzleState.Rewarded;
        }
    }

    private void AssignCurrentPuzzleInteractable()
    {
        if (puzzleInteractable == null || puzzles == null || puzzles.Length == 0)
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
