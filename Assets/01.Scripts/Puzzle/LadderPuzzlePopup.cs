using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class LadderPuzzlePopup : PlacementPuzzlePopup
{
    private const string BoardPlacementPrefix = "LadderBoard";
    private const string BracketPlacementPrefix = "LadderBracket";
    private const string ScrewPlacementPrefix = "LadderScrew";

    private readonly HashSet<LadderScrewTarget> tightenedScrews = new HashSet<LadderScrewTarget>();
    private LadderScrewTarget[] screwTargets = new LadderScrewTarget[0];
    [SerializeField] private LadderScrewTarget[] initiallyTightenedScrews = new LadderScrewTarget[0];
    [SerializeField] private LadderPlacementDependency[] placementDependencies = new LadderPlacementDependency[0];

    protected override void Awake()
    {
        base.Awake();
        screwTargets = GetComponentsInChildren<LadderScrewTarget>(true);
    }

    protected override void OnPuzzleInitialized(PuzzleController controller)
    {
        ResetScrewState();
        base.OnPuzzleInitialized(controller);
        if (controller != null &&
            controller.IsSolved)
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
        TryCompleteFromTightenedScrews();
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    protected override void CompleteDevelopmentStages()
    {
        for (int i = 0; i < screwTargets.Length; i++)
        {
            LadderScrewTarget target = screwTargets[i];
            if (target != null && target.IsPlaced)
            {
                target.ApplyTightenedState();
                tightenedScrews.Add(target);
                Controller.SaveScrewProgress(target.ScrewId);
            }
        }

        TryCompleteFromTightenedScrews();
    }
#endif

    protected override bool CanDragPiece(PlacementPuzzlePiece piece)
    {
        return true;
    }

    protected override bool CanPlacePiece(PlacementPuzzlePiece piece, PlacementPuzzleSlot slot)
    {
        return base.CanPlacePiece(piece, slot) && AreSlotSupportsPlaced(slot);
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
            AreSlotSupportsPlaced(target.CurrentSlot) &&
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
        TryCompleteFromTightenedScrews();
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
        if (screwTargets.Length > 0 && tightenedScrews.Count >= screwTargets.Length &&
            ArePartsPlaced(BoardPlacementPrefix) && ArePartsPlaced(BracketPlacementPrefix) &&
            ArePartsPlaced(ScrewPlacementPrefix))
        {
            CompletePuzzle();
        }
    }

    private bool AreSlotSupportsPlaced(PlacementPuzzleSlot slot)
    {
        if (slot == null)
        {
            return false;
        }

        string placementId = slot.AcceptedPlacementId;
        if (placementId == null || !placementId.StartsWith(BracketPlacementPrefix, System.StringComparison.Ordinal) &&
            !placementId.StartsWith(ScrewPlacementPrefix, System.StringComparison.Ordinal))
        {
            return true;
        }

        if (placementDependencies != null)
        {
            foreach (LadderPlacementDependency dependency in placementDependencies)
            {
                if (dependency == null || dependency.Slot != slot)
                {
                    continue;
                }

                IReadOnlyList<PlacementPuzzleSlot> requiredSlots = dependency.RequiredSlots;
                if (requiredSlots == null || requiredSlots.Count == 0)
                {
                    return false;
                }

                foreach (PlacementPuzzleSlot requiredSlot in requiredSlots)
                {
                    if (requiredSlot == null || requiredSlot.CurrentPiece == null)
                    {
                        return false;
                    }
                }

                return true;
            }
        }

        return false;
    }

    private bool ArePartsPlaced(string placementIdPrefix)
    {
        bool hasParts = false;
        for (int i = 0; i < pieces.Length; i++)
        {
            PlacementPuzzlePiece piece = pieces[i];
            if (!BelongsToGroup(piece, placementIdPrefix))
            {
                continue;
            }

            hasParts = true;
            if (piece.CurrentSlot == null)
            {
                return false;
            }
        }

        return hasParts;
    }

    private static bool BelongsToGroup(PlacementPuzzlePiece piece, string placementIdPrefix)
    {
        return piece != null && piece.PlacementId != null &&
            piece.PlacementId.StartsWith(placementIdPrefix, System.StringComparison.Ordinal);
    }
}
