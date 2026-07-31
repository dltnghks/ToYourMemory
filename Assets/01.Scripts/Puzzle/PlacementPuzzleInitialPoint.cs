using UnityEngine;

[DisallowMultipleComponent]
public sealed class PlacementPuzzleInitialPoint : MonoBehaviour
{
    [SerializeField] private string placementId;
    [SerializeField] private string placementGroupId;

    public string PlacementId => placementId;
    public string PlacementGroupId => placementGroupId;
    public RectTransform RectTransform => transform as RectTransform;

    public bool Matches(PlacementPuzzlePiece piece)
    {
        if (piece == null)
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(placementGroupId) && !string.IsNullOrWhiteSpace(piece.PlacementGroupId))
        {
            return string.Equals(placementGroupId, piece.PlacementGroupId, System.StringComparison.Ordinal);
        }

        return string.Equals(placementId, piece.PlacementId, System.StringComparison.Ordinal);
    }
}
