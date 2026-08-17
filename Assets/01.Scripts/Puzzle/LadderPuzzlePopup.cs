using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class LadderPuzzlePopup : PlacementPuzzlePopup
{
    private readonly HashSet<LadderScrewTarget> tightenedScrews = new HashSet<LadderScrewTarget>();
    private LadderScrewTarget[] screwTargets = new LadderScrewTarget[0];
    [SerializeField] private LadderScrewTarget[] initiallyTightenedScrews = new LadderScrewTarget[0];

    protected override void Awake()
    {
        base.Awake();
        screwTargets = GetComponentsInChildren<LadderScrewTarget>(true);
        ResetScrewState();
    }

    protected override void OnPuzzleInitialized(PuzzleController controller)
    {
        ResetScrewState();
        base.OnPuzzleInitialized(controller);
        if (controller != null &&
            (controller.State == PuzzleState.Completed || controller.State == PuzzleState.Rewarded))
        {
            ApplyCompletedScrewState();
        }
        else
        {
            ApplyInitiallyTightenedScrewState();
            ApplySavedTightenedScrewState();
            TryCompleteFromTightenedScrews();
        }
    }

    protected override void OnPlacementCompleted()
    {
    }

    public override void ResetPuzzle()
    {
        Controller?.ClearScrewProgress();
        ResetScrewState();
        base.ResetPuzzle();
    }

    protected override void OnPieceSnapped(PlacementPuzzlePiece piece, PlacementPuzzleSlot slot)
    {
        base.OnPieceSnapped(piece, slot);
        if (piece != null && piece.TryGetComponent(out LadderScrewTarget screwTarget))
        {
            screwTarget.ApplyLoosePlacement(slot != null ? slot.SnapTarget : null);
        }
    }

    internal bool CanTightenScrew(LadderScrewTarget target)
    {
        return target != null &&
            target.IsPlaced &&
            Controller != null &&
            Controller.State == PuzzleState.InProgress;
    }

    internal void NotifyScrewTightened(LadderScrewTarget target)
    {
        if (!CanTightenScrew(target))
        {
            return;
        }

        tightenedScrews.Add(target);
        Controller.SaveScrewProgress(target.ScrewId);
        if (tightenedScrews.Count >= screwTargets.Length && screwTargets.Length > 0)
        {
            CompletePuzzle();
        }
    }

    protected override bool ApplyConfiguredInitialPlacements()
    {
        bool hasConfiguredPlacements = base.ApplyConfiguredInitialPlacements();
        if (!hasConfiguredPlacements)
        {
            return false;
        }

        ApplyInitiallyTightenedScrewState();
        TryCompleteFromTightenedScrews();
        return true;
    }

    private void ResetScrewState()
    {
        tightenedScrews.Clear();
        for (int i = 0; i < screwTargets.Length; i++)
        {
            if (screwTargets[i] != null)
            {
                screwTargets[i].ResetTarget();
            }
        }
    }

    private void ApplyCompletedScrewState()
    {
        for (int i = 0; i < screwTargets.Length; i++)
        {
            LadderScrewTarget screwTarget = screwTargets[i];
            if (screwTarget == null || !screwTarget.IsPlaced)
            {
                continue;
            }

            screwTarget.ApplyTightenedState();
            tightenedScrews.Add(screwTarget);
        }
    }

    private void ApplyInitiallyTightenedScrewState()
    {
        if (initiallyTightenedScrews == null)
        {
            return;
        }

        for (int i = 0; i < initiallyTightenedScrews.Length; i++)
        {
            LadderScrewTarget screwTarget = initiallyTightenedScrews[i];
            if (screwTarget == null || !screwTarget.IsPlaced)
            {
                Debug.LogWarning("An initially tightened screw must be included in the initial placements.", this);
                continue;
            }

            screwTarget.ApplyTightenedState();
            tightenedScrews.Add(screwTarget);
        }
    }

    private void ApplySavedTightenedScrewState()
    {
        if (Controller == null)
        {
            return;
        }

        for (int i = 0; i < screwTargets.Length; i++)
        {
            LadderScrewTarget screwTarget = screwTargets[i];
            if (screwTarget == null || !screwTarget.IsPlaced || !Controller.IsScrewTightened(screwTarget.ScrewId))
            {
                continue;
            }

            screwTarget.ApplyTightenedState();
            tightenedScrews.Add(screwTarget);
        }
    }

    private void TryCompleteFromTightenedScrews()
    {
        if (screwTargets.Length > 0 && tightenedScrews.Count >= screwTargets.Length)
        {
            CompletePuzzle();
        }
    }
}
