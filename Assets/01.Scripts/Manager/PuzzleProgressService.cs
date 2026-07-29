using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class PuzzleProgressService : MonoBehaviour
{
    private readonly Dictionary<string, PuzzleProgressData> progressByPuzzle = new Dictionary<string, PuzzleProgressData>();

    public bool TryGetState(string puzzleId, out PuzzleState state)
    {
        if (TryGetProgress(puzzleId, out PuzzleProgressData progress))
        {
            state = progress.State;
            return true;
        }

        state = default;
        return false;
    }

    public PuzzleState GetState(PuzzleDefinition definition, string fallbackPuzzleId, PuzzleState fallbackState)
    {
        string puzzleId = definition != null && !string.IsNullOrWhiteSpace(definition.PuzzleId)
            ? definition.PuzzleId
            : fallbackPuzzleId;

        if (TryGetState(puzzleId, out PuzzleState savedState))
        {
            return savedState;
        }

        PuzzleState initialState = definition != null ? definition.InitialState : fallbackState;
        SetState(puzzleId, initialState);
        return initialState;
    }

    public void SetState(string puzzleId, PuzzleState state)
    {
        if (string.IsNullOrWhiteSpace(puzzleId))
        {
            return;
        }

        GetOrCreateProgress(puzzleId).State = state;
    }

    public bool HasPlacementProgress(string puzzleId)
    {
        return TryGetProgress(puzzleId, out PuzzleProgressData progress) && progress.PlacementByPiece.Count > 0;
    }

    public void SavePlacement(string puzzleId, string pieceId, string slotId)
    {
        if (string.IsNullOrWhiteSpace(puzzleId) ||
            string.IsNullOrWhiteSpace(pieceId) ||
            string.IsNullOrWhiteSpace(slotId))
        {
            return;
        }

        GetOrCreateProgress(puzzleId).PlacementByPiece[pieceId] = slotId;
    }

    public bool TryGetPlacement(string puzzleId, string pieceId, out string slotId)
    {
        if (TryGetProgress(puzzleId, out PuzzleProgressData progress))
        {
            return progress.PlacementByPiece.TryGetValue(pieceId, out slotId);
        }

        slotId = null;
        return false;
    }

    public void RemovePlacement(string puzzleId, string pieceId)
    {
        if (TryGetProgress(puzzleId, out PuzzleProgressData progress) && !string.IsNullOrWhiteSpace(pieceId))
        {
            progress.PlacementByPiece.Remove(pieceId);
        }
    }

    public void ClearPlacementProgress(string puzzleId)
    {
        if (TryGetProgress(puzzleId, out PuzzleProgressData progress))
        {
            progress.PlacementByPiece.Clear();
        }
    }

    private bool TryGetProgress(string puzzleId, out PuzzleProgressData progress)
    {
        if (!string.IsNullOrWhiteSpace(puzzleId) && progressByPuzzle.TryGetValue(puzzleId, out progress))
        {
            return true;
        }

        progress = null;
        return false;
    }

    private PuzzleProgressData GetOrCreateProgress(string puzzleId)
    {
        if (!progressByPuzzle.TryGetValue(puzzleId, out PuzzleProgressData progress))
        {
            progress = new PuzzleProgressData();
            progressByPuzzle.Add(puzzleId, progress);
        }

        return progress;
    }

    private sealed class PuzzleProgressData
    {
        public PuzzleState State;
        public readonly Dictionary<string, string> PlacementByPiece = new Dictionary<string, string>();
    }
}
