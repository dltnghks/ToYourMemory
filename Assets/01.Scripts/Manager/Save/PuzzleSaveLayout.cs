using System;
using System.Collections.Generic;

public sealed class PuzzleSaveLayout
{
    private readonly HashSet<string> pieces = new HashSet<string>(StringComparer.Ordinal);
    private readonly HashSet<string> slots = new HashSet<string>(StringComparer.Ordinal);
    private readonly HashSet<string> screws = new HashSet<string>(StringComparer.Ordinal);
    private readonly HashSet<string> cuts = new HashSet<string>(StringComparer.Ordinal);
    private readonly HashSet<string> seams = new HashSet<string>(StringComparer.Ordinal);
    private readonly HashSet<string> targets = new HashSet<string>(StringComparer.Ordinal);
    public PuzzleSaveLayout(PuzzlePopupBase prefab)
    {
        if (prefab == null)
        {
            return;
        }

        foreach (PlacementPuzzlePiece piece in prefab.GetComponentsInChildren<PlacementPuzzlePiece>(true))
        {
            Add(pieces, piece.PlacementId, prefab.name);
        }

        foreach (PlacementPuzzleSlot slot in prefab.GetComponentsInChildren<PlacementPuzzleSlot>(true))
        {
            Add(slots, slot.AcceptedPlacementId, prefab.name);
        }

        foreach (LadderScrewTarget screw in prefab.GetComponentsInChildren<LadderScrewTarget>(true))
        {
            Add(screws, screw.GetComponent<PlacementPuzzlePiece>().PlacementId, prefab.name);
        }

        foreach (RepairCutTarget target in prefab.GetComponentsInChildren<RepairCutTarget>(true))
        {
            Add(cuts, target.ProgressId, prefab.name);
        }

        foreach (RepairSewTarget target in prefab.GetComponentsInChildren<RepairSewTarget>(true))
        {
            Add(seams, target.ProgressId, prefab.name);
        }

        foreach (DoorKnobPoint point in prefab.GetComponentsInChildren<DoorKnobPoint>(true))
        {
            Add(screws, point.ProgressId, prefab.name);
        }

        foreach (HeightChartDustTarget target in prefab.GetComponentsInChildren<HeightChartDustTarget>(true))
        {
            Add(targets, target.ProgressId, prefab.name);
        }

        foreach (MirrorStainTarget target in prefab.GetComponentsInChildren<MirrorStainTarget>(true))
        {
            Add(targets, target.ProgressId, prefab.name);
        }

        foreach (PuzzleItemPickup target in prefab.GetComponentsInChildren<PuzzleItemPickup>(true))
        {
            Add(targets, target.ProgressId, prefab.name);
        }

        if (prefab is DoorPuzzlePopup)
        {
            Add(pieces, DoorPuzzlePopup.DoorknobPlacementId, prefab.name);
            Add(slots, DoorPuzzlePopup.DoorknobSlotId, prefab.name);
        }
    }

    public static PuzzleSaveLayout ForAuxiliaryKey(string progressKey)
    {
        PuzzleSaveLayout layout = new PuzzleSaveLayout(null);
        if (progressKey == "attic_ladder_world")
        {
            layout.pieces.Add("ladder");
            layout.slots.Add("installed");
        }

        return layout;
    }

    public bool HasPlacement(string pieceId, string slotId) => pieces.Contains(pieceId) && slots.Contains(slotId);
    public bool HasScrew(string id) => screws.Contains(id);
    public bool HasCut(string id) => cuts.Contains(id);
    public bool HasSeam(string id) => seams.Contains(id);
    public bool HasTarget(string id) => targets.Contains(id);
    private static void Add(HashSet<string> ids, string id, string prefabName)
    {
        if (string.IsNullOrWhiteSpace(id) || !ids.Add(id))
        {
            throw new InvalidOperationException("Missing or duplicate puzzle save target ID: " + prefabName + "/" + id);
        }
    }
}
