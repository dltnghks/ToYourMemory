using UnityEngine;

[DisallowMultipleComponent]
public sealed class PuzzlePresentationGate : MonoBehaviour
{
    [SerializeField] private PuzzleController unlockPuzzle;

    public PuzzleController UnlockPuzzle => unlockPuzzle;
    public bool IsUnlocked => !isActiveAndEnabled || unlockPuzzle == null ||
        unlockPuzzle.State == PuzzleState.Completed || unlockPuzzle.State == PuzzleState.Rewarded;
}
