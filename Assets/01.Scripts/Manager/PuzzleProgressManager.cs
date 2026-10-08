using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class PuzzleProgressManager : MonoBehaviour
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

    public void SaveScrewProgress(string puzzleId, string screwId)
    {
        if (string.IsNullOrWhiteSpace(puzzleId) || string.IsNullOrWhiteSpace(screwId))
        {
            return;
        }

        GetOrCreateProgress(puzzleId).TightenedScrewIds.Add(screwId);
    }

    public bool IsScrewTightened(string puzzleId, string screwId)
    {
        return TryGetProgress(puzzleId, out PuzzleProgressData progress) &&
            !string.IsNullOrWhiteSpace(screwId) &&
            progress.TightenedScrewIds.Contains(screwId);
    }

    public void SaveCutProgress(string puzzleId, string cutTargetId)
    {
        if (string.IsNullOrWhiteSpace(puzzleId) || string.IsNullOrWhiteSpace(cutTargetId))
        {
            return;
        }

        GetOrCreateProgress(puzzleId).CompletedCutTargetIds.Add(cutTargetId);
    }

    public bool IsCutCompleted(string puzzleId, string cutTargetId)
    {
        return TryGetProgress(puzzleId, out PuzzleProgressData progress) &&
            !string.IsNullOrWhiteSpace(cutTargetId) &&
            progress.CompletedCutTargetIds.Contains(cutTargetId);
    }

    public void SaveSewProgress(string puzzleId, string targetId)
    {
        if (string.IsNullOrWhiteSpace(puzzleId) || string.IsNullOrWhiteSpace(targetId))
        {
            return;
        }

        PuzzleProgressData progress = GetOrCreateProgress(puzzleId);
        progress.CompletedCutTargetIds.Add(targetId);
        progress.CompletedSewTargetIds.Add(targetId);
    }

    public bool IsSewCompleted(string puzzleId, string targetId)
    {
        return TryGetProgress(puzzleId, out PuzzleProgressData progress) &&
            !string.IsNullOrWhiteSpace(targetId) &&
            progress.CompletedSewTargetIds.Contains(targetId);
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

    public void ClearScrewProgress(string puzzleId)
    {
        if (TryGetProgress(puzzleId, out PuzzleProgressData progress))
        {
            progress.TightenedScrewIds.Clear();
        }
    }

    public void ClearCutProgress(string puzzleId)
    {
        if (TryGetProgress(puzzleId, out PuzzleProgressData progress))
        {
            progress.CompletedCutTargetIds.Clear();
            progress.CompletedSewTargetIds.Clear();
        }
    }

    public void ClearSewProgress(string puzzleId)
    {
        if (TryGetProgress(puzzleId, out PuzzleProgressData progress))
        {
            progress.CompletedSewTargetIds.Clear();
        }
    }

    public void ClearAll()
    {
        progressByPuzzle.Clear();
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
        public readonly HashSet<string> TightenedScrewIds = new HashSet<string>();
        public readonly HashSet<string> CompletedCutTargetIds = new HashSet<string>();
        public readonly HashSet<string> CompletedSewTargetIds = new HashSet<string>();
    }
}
