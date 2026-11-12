using UnityEngine;

[DisallowMultipleComponent]
public sealed class ClutterPuzzlePopup : PlacementPuzzlePopup
{
    [Header("Clutter Placement")]
    [SerializeField] private bool allowFreeDropOutsidePlace = true;

    [Header("Placement Feedback")]
    [SerializeField, Min(1f)] private float acceptedFeedbackScale = 1.12f;
    [SerializeField, Min(0f)] private float acceptedFeedbackDuration = 0.24f;
    [SerializeField, Min(0f)] private float returnFeedbackDuration = 0.18f;

    protected override void Awake()
    {
        dragRoot = dragRoot != null ? dragRoot : transform as RectTransform;
        pieces = GetComponentsInChildren<PlacementPuzzlePiece>(true);
        slots = GetComponentsInChildren<PlacementPuzzleSlot>(true);
        RestoreOnWrongDrop = !allowFreeDropOutsidePlace;
        base.Awake();
    }

    protected override void OnDropResolved(PlacementPuzzlePiece piece, PlacementDropResult result, Vector3 releasePosition)
    {
        base.OnDropResolved(piece, result, releasePosition);
        switch (result)
        {
            case PlacementDropResult.Accepted:
                piece.PlayAcceptedFeedback(acceptedFeedbackScale, acceptedFeedbackDuration);
                break;
            case PlacementDropResult.Returned:
                piece.PlayReturnFeedback(releasePosition, returnFeedbackDuration);
                break;
        }
    }

    protected override void OnPuzzleInitialized(PuzzleController controller)
    {
        base.OnPuzzleInitialized(controller);
        if (controller != null && !controller.IsSolved && controller.HasPlacementProgress)
        {
            // Older saves contain only player placements, so retain them and fill the authored starting pieces.
            ApplyConfiguredInitialPlacements();
        }
    }

    // Driver is an optional movable piece. It is acquired after the required pieces are placed.
}
