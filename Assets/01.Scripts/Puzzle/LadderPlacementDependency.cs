using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public sealed class LadderPlacementDependency
{
    [SerializeField] private PlacementPuzzleSlot slot;
    [SerializeField] private PlacementPuzzleSlot[] requiredSlots = new PlacementPuzzleSlot[0];

    public PlacementPuzzleSlot Slot => slot;
    public IReadOnlyList<PlacementPuzzleSlot> RequiredSlots => requiredSlots;
}
