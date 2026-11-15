using System;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class PuzzleCameraPresentation : MonoBehaviour
{
    [SerializeField] private Transform cameraPose;
    [SerializeField] private Transform focusTarget;
    [SerializeField, Range(20f, 75f)] private float fieldOfView = 45f;

    private CameraPresentationDirector director;
    private PuzzleController openedPuzzle;
    private bool hasShownEntry;
    private bool waitingForOpen;
    private Action pendingCancellation;

    private void OnDisable()
    {
        CancelEntry(openedPuzzle);
        director?.Cancel(this);
        waitingForOpen = false;
        openedPuzzle = null;
    }

    public bool TryPresentEntry(PuzzleController puzzle, GameObject actor, Action openPuzzle, Action onCancelled = null)
    {
        if (!isActiveAndEnabled || puzzle == null || puzzle.IsSolved || !puzzle.CanOpenPuzzle(actor) ||
            hasShownEntry || cameraPose == null || focusTarget == null || !ResolveDirector())
        {
            return false;
        }
        if (director.IsOwnedBy(this))
        {
            return true;
        }

        bool started = director.TryFocus(this, cameraPose.position, focusTarget, fieldOfView, whenFocused: () =>
        {
            if (this == null || !isActiveAndEnabled || puzzle == null ||
                (GameServices.Dialogue != null && GameServices.Dialogue.IsPlaying))
            {
                CancelEntry(puzzle);
                return;
            }
            waitingForOpen = false;
            pendingCancellation = null;
            openPuzzle.Invoke();
            hasShownEntry = puzzle.IsPuzzleOpen;
            if (!hasShownEntry)
            {
                director.ReturnToGameplay(this);
            }
        }, ignoreRoot: transform);
        if (started)
        {
            waitingForOpen = true;
            openedPuzzle = puzzle;
            pendingCancellation = onCancelled;
        }
        return started;
    }

    public void CancelEntry(PuzzleController puzzle)
    {
        if (openedPuzzle != puzzle)
        {
            return;
        }
        Action cancelled = pendingCancellation;
        pendingCancellation = null;
        waitingForOpen = false;
        openedPuzzle = null;
        director?.Cancel(this);
        cancelled?.Invoke();
    }

    public void PrepareForNextPuzzle(PuzzleController puzzle)
    {
        if (puzzle == null || puzzle.IsPuzzleOpen || waitingForOpen || (openedPuzzle != null && openedPuzzle != puzzle))
        {
            return;
        }

        director?.ReturnToGameplayForPuzzleTransition(this);
        openedPuzzle = null;
    }

    private void Update()
    {
        if (director == null)
        {
            return;
        }
        if (!waitingForOpen && openedPuzzle != null && !openedPuzzle.IsPuzzleOpen)
        {
            director.ReturnToGameplay(this);
            openedPuzzle = null;
        }
        if (waitingForOpen && !director.IsOwnedBy(this))
        {
            CancelEntry(openedPuzzle);
        }
    }

    private bool ResolveDirector()
    {
        if (director == null)
        {
            director = FindAnyObjectByType<CameraPresentationDirector>();
        }
        return director != null && director.gameObject.scene == gameObject.scene;
    }
}
