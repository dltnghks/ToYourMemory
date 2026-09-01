using UnityEngine;

[System.Serializable]
public sealed class PlacementPuzzleInitialPlacement
{
    [SerializeField] private PlacementPuzzlePiece piece;
    [SerializeField] private PlacementPuzzleSlot slot;

    public PlacementPuzzlePiece Piece => piece;
    public PlacementPuzzleSlot Slot => slot;
}
