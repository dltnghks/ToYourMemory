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

        PuzzleProgressData progress = GetOrCreateProgress(puzzleId);
        if (progress.State == state) { return; }
        progress.State = state;
        EventBus.Publish(new SessionProgressChangedEvent());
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
        EventBus.Publish(new SessionProgressChangedEvent());
    }

    public void SaveScrewProgress(string puzzleId, string screwId)
    {
        if (string.IsNullOrWhiteSpace(puzzleId) || string.IsNullOrWhiteSpace(screwId))
        {
            return;
        }

        if (GetOrCreateProgress(puzzleId).TightenedScrewIds.Add(screwId)) { EventBus.Publish(new SessionProgressChangedEvent()); }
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

        if (GetOrCreateProgress(puzzleId).CompletedCutTargetIds.Add(cutTargetId)) { EventBus.Publish(new SessionProgressChangedEvent()); }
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
        EventBus.Publish(new SessionProgressChangedEvent());
    }

    public bool IsSewCompleted(string puzzleId, string targetId)
    {
        return TryGetProgress(puzzleId, out PuzzleProgressData progress) &&
            !string.IsNullOrWhiteSpace(targetId) &&
            progress.CompletedSewTargetIds.Contains(targetId);
    }

    public void SaveTargetProgress(string puzzleId, string targetId)
    {
        if (string.IsNullOrWhiteSpace(puzzleId) || string.IsNullOrWhiteSpace(targetId)) { return; }
        if (GetOrCreateProgress(puzzleId).CompletedTargetIds.Add(targetId))
        {
            EventBus.Publish(new SessionProgressChangedEvent());
        }
    }

    public bool IsTargetCompleted(string puzzleId, string targetId)
    {
        return TryGetProgress(puzzleId, out PuzzleProgressData progress) &&
            !string.IsNullOrWhiteSpace(targetId) && progress.CompletedTargetIds.Contains(targetId);
    }

    public void ClearTargetProgress(string puzzleId)
    {
        if (TryGetProgress(puzzleId, out PuzzleProgressData progress) && progress.CompletedTargetIds.Count > 0)
        {
            progress.CompletedTargetIds.Clear();
            EventBus.Publish(new SessionProgressChangedEvent());
        }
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
            if (progress.PlacementByPiece.Remove(pieceId)) { EventBus.Publish(new SessionProgressChangedEvent()); }
        }
    }

    public void ClearPlacementProgress(string puzzleId)
    {
        if (TryGetProgress(puzzleId, out PuzzleProgressData progress))
        {
            progress.PlacementByPiece.Clear();
            EventBus.Publish(new SessionProgressChangedEvent());
        }
    }

    public void ClearScrewProgress(string puzzleId)
    {
        if (TryGetProgress(puzzleId, out PuzzleProgressData progress))
        {
            progress.TightenedScrewIds.Clear();
            EventBus.Publish(new SessionProgressChangedEvent());
        }
    }

    public void ClearCutProgress(string puzzleId)
    {
        if (TryGetProgress(puzzleId, out PuzzleProgressData progress))
        {
            progress.CompletedCutTargetIds.Clear();
            progress.CompletedSewTargetIds.Clear();
            EventBus.Publish(new SessionProgressChangedEvent());
        }
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    public void RemoveDevelopmentCutProgress(string puzzleId, string targetId)
    {
        if (TryGetProgress(puzzleId, out PuzzleProgressData progress))
        {
            bool changed = progress.CompletedCutTargetIds.Remove(targetId);
            changed |= progress.CompletedSewTargetIds.Remove(targetId);
            if (changed)
            {
                EventBus.Publish(new SessionProgressChangedEvent());
            }
        }
    }
#endif

    public void ClearSewProgress(string puzzleId)
    {
        if (TryGetProgress(puzzleId, out PuzzleProgressData progress))
        {
            progress.CompletedSewTargetIds.Clear();
            EventBus.Publish(new SessionProgressChangedEvent());
        }
    }

    public void ClearAll()
    {
        progressByPuzzle.Clear();
        EventBus.Publish(new SessionProgressChangedEvent());
    }

    public List<GameSaveData.PuzzleProgress> CaptureState()
    {
        List<GameSaveData.PuzzleProgress> result = new List<GameSaveData.PuzzleProgress>();
        foreach (KeyValuePair<string, PuzzleProgressData> pair in progressByPuzzle)
        {
            PuzzleProgressData progress = pair.Value;
            GameSaveData.PuzzleProgress saved = new GameSaveData.PuzzleProgress
            {
                progressKey = pair.Key,
                state = progress.State,
                screws = new List<string>(progress.TightenedScrewIds),
                cuts = new List<string>(progress.CompletedCutTargetIds),
                seams = new List<string>(progress.CompletedSewTargetIds),
                completedTargets = new List<string>(progress.CompletedTargetIds)
            };
            foreach (KeyValuePair<string, string> placement in progress.PlacementByPiece)
            {
                saved.placements.Add(new GameSaveData.Placement { pieceId = placement.Key, slotId = placement.Value });
            }
            result.Add(saved);
        }
        return result;
    }

    public void RestoreState(List<GameSaveData.PuzzleProgress> records)
    {
        Dictionary<string, PuzzleProgressData> restored = new Dictionary<string, PuzzleProgressData>();
        foreach (GameSaveData.PuzzleProgress saved in records)
        {
            PuzzleProgressData progress = new PuzzleProgressData { State = saved.state };
            foreach (GameSaveData.Placement placement in saved.placements) { progress.PlacementByPiece.Add(placement.pieceId, placement.slotId); }
            progress.TightenedScrewIds.UnionWith(saved.screws);
            progress.CompletedCutTargetIds.UnionWith(saved.cuts);
            progress.CompletedSewTargetIds.UnionWith(saved.seams);
            progress.CompletedTargetIds.UnionWith(saved.completedTargets);
            restored.Add(saved.progressKey, progress);
        }
        progressByPuzzle.Clear();
        foreach (KeyValuePair<string, PuzzleProgressData> pair in restored) { progressByPuzzle.Add(pair.Key, pair.Value); }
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
        public readonly HashSet<string> CompletedTargetIds = new HashSet<string>();
    }
}
