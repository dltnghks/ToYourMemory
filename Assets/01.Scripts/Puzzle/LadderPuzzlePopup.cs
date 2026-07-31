using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class LadderPuzzlePopup : PlacementPuzzlePopup
{
    private readonly HashSet<LadderScrewTarget> tightenedScrews = new HashSet<LadderScrewTarget>();
    private LadderScrewTarget[] screwTargets = new LadderScrewTarget[0];
    private bool screwPhaseActive;

    protected override void Awake()
    {
        base.Awake();
        screwTargets = GetComponentsInChildren<LadderScrewTarget>(true);
        ResetScrewPhase();
    }

    protected override void OnPuzzleInitialized(PuzzleController controller)
    {
        base.OnPuzzleInitialized(controller);
        ResetScrewPhase();
    }

    protected override void OnPlacementCompleted()
    {
        screwPhaseActive = true;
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
        return screwPhaseActive &&
            target != null &&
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
        if (tightenedScrews.Count >= screwTargets.Length && screwTargets.Length > 0)
        {
            CompletePuzzle();
        }
    }

    private void ResetScrewPhase()
    {
        screwPhaseActive = false;
        tightenedScrews.Clear();
        for (int i = 0; i < screwTargets.Length; i++)
        {
            screwTargets[i].ResetTarget();
        }
    }
}
