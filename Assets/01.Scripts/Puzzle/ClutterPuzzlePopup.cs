using UnityEngine;

[DisallowMultipleComponent]
public sealed class ClutterPuzzlePopup : PlacementPuzzlePopup
{
    [Header("Clutter Placement")]
    [SerializeField] private bool allowFreeDropOutsidePlace = true;

    protected override void Awake()
    {
        dragRoot = dragRoot != null ? dragRoot : transform as RectTransform;
        pieces = GetComponentsInChildren<PlacementPuzzlePiece>(true);
        slots = GetComponentsInChildren<PlacementPuzzleSlot>(true);
        RestoreOnWrongDrop = !allowFreeDropOutsidePlace;
        base.Awake();
    }

    // Driver is an optional movable piece. It is acquired after the required pieces are placed.
}
