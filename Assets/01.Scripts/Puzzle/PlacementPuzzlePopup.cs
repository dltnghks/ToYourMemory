using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

[DisallowMultipleComponent]
public sealed class PlacementPuzzlePopup : PuzzlePopupBase
{
    [Header("Placement Puzzle")]
    [SerializeField] private RectTransform dragRoot;
    [SerializeField] private PlacementPuzzlePiece[] pieces;
    [SerializeField] private PlacementPuzzleSlot[] slots;
    [SerializeField] private bool restoreOnWrongDrop = true;
    [SerializeField] private bool allowReplacement = false;

    private readonly Dictionary<PlacementPuzzlePiece, PlacementPuzzleSlot> pieceSlots = new Dictionary<PlacementPuzzlePiece, PlacementPuzzleSlot>();
    private PlacementPuzzlePiece activePiece;
    private PlacementPuzzleSlot activeOriginSlot;

    protected override void Awake()
    {
        base.Awake();
        RebuildReferences();
        ValidateConfiguration();
    }

    protected override void OnPuzzleInitialized(PuzzleController controller)
    {
        base.OnPuzzleInitialized(controller);
        ResetLayout(controller != null && controller.State != PuzzleState.InProgress);
    }

    protected override void OnShow()
    {
        base.OnShow();
        RebuildReferences();
        if (Controller != null && Controller.State == PuzzleState.InProgress)
        {
            CancelActiveDrag();
        }
    }

    public void ResetPuzzle()
    {
        ResetLayout(false);
    }

    internal bool BeginDrag(PlacementPuzzlePiece piece, PointerEventData eventData)
    {
        if (piece == null || Controller == null || Controller.State != PuzzleState.InProgress || activePiece != null)
        {
            return false;
        }

        activePiece = piece;
        activeOriginSlot = piece.CurrentSlot;
        ClearPieceSlot(piece);
        piece.CacheDragOrigin();
        if (dragRoot != null)
        {
            piece.RectTransform.SetParent(dragRoot, true);
            piece.RectTransform.SetAsLastSibling();
        }

        Drag(piece, eventData);
        return true;
    }

    internal void Drag(PlacementPuzzlePiece piece, PointerEventData eventData)
    {
        if (piece == null || piece != activePiece || eventData == null || dragRoot == null)
        {
            return;
        }

        Camera eventCamera = eventData.pressEventCamera;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(dragRoot, eventData.position, eventCamera, out Vector2 localPoint))
        {
            piece.RectTransform.anchoredPosition = localPoint;
        }
    }

    internal void EndDrag(PlacementPuzzlePiece piece, PointerEventData eventData)
    {
        if (piece != activePiece)
        {
            return;
        }

        if (piece.CurrentSlot == null && restoreOnWrongDrop)
        {
            piece.RestoreDragOrigin();
            RestoreOriginSlot(piece);
        }

        activePiece = null;
        activeOriginSlot = null;
        TryComplete();
    }

    internal void HandleDrop(PlacementPuzzleSlot slot, PlacementPuzzlePiece piece)
    {
        if (slot == null || piece == null || piece != activePiece || Controller == null || Controller.State != PuzzleState.InProgress)
        {
            return;
        }

        bool isCorrectSlot = string.Equals(slot.AcceptedPlacementId, piece.PlacementId, System.StringComparison.Ordinal);
        bool canUseSlot = slot.CurrentPiece == null || slot.CurrentPiece == piece || allowReplacement;
        if (!isCorrectSlot || !canUseSlot)
        {
            return;
        }

        if (slot.CurrentPiece != null && slot.CurrentPiece != piece)
        {
            ClearPieceSlot(slot.CurrentPiece);
        }

        ClearPieceSlot(piece);
        pieceSlots[piece] = slot;
        piece.SetCurrentSlot(slot);
        slot.SetCurrentPiece(piece);
        piece.SnapTo(slot);
    }

    internal void SetSlotHover(PlacementPuzzleSlot slot, bool hovered)
    {
        if (slot != null)
        {
            slot.SetFeedback(hovered && activePiece != null, slot.CurrentPiece != null);
        }
    }

    private void ResetLayout(bool showCompletedLayout)
    {
        RebuildReferences();
        CancelActiveDrag();
        pieceSlots.Clear();

        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i] != null)
            {
                slots[i].SetCurrentPiece(null);
            }
        }

        for (int i = 0; i < pieces.Length; i++)
        {
            PlacementPuzzlePiece piece = pieces[i];
            if (piece == null)
            {
                continue;
            }

            piece.SetCurrentSlot(null);
            piece.SetRaycastsBlocked(false);
        }

        if (showCompletedLayout)
        {
            for (int i = 0; i < pieces.Length; i++)
            {
                PlacementPuzzlePiece piece = pieces[i];
                PlacementPuzzleSlot matchingSlot = FindSlot(piece != null ? piece.PlacementId : string.Empty);
                if (piece != null && matchingSlot != null)
                {
                    pieceSlots[piece] = matchingSlot;
                    piece.SetCurrentSlot(matchingSlot);
                    matchingSlot.SetCurrentPiece(piece);
                    piece.SnapTo(matchingSlot);
                }
            }
        }
    }

    private void CancelActiveDrag()
    {
        if (activePiece != null)
        {
            activePiece.RestoreDragOrigin();
            RestoreOriginSlot(activePiece);
            activePiece.SetRaycastsBlocked(false);
            activePiece = null;
            activeOriginSlot = null;
        }
    }

    private void RestoreOriginSlot(PlacementPuzzlePiece piece)
    {
        if (piece == null || activeOriginSlot == null || activeOriginSlot.CurrentPiece != null)
        {
            return;
        }

        pieceSlots[piece] = activeOriginSlot;
        piece.SetCurrentSlot(activeOriginSlot);
        activeOriginSlot.SetCurrentPiece(piece);
    }

    private void ClearPieceSlot(PlacementPuzzlePiece piece)
    {
        if (piece == null)
        {
            return;
        }

        if (pieceSlots.TryGetValue(piece, out PlacementPuzzleSlot slot))
        {
            if (slot != null && slot.CurrentPiece == piece)
            {
                slot.SetCurrentPiece(null);
            }

            pieceSlots.Remove(piece);
        }

        piece.SetCurrentSlot(null);
    }

    private void TryComplete()
    {
        if (Controller == null || Controller.State != PuzzleState.InProgress || pieces.Length == 0)
        {
            return;
        }

        for (int i = 0; i < pieces.Length; i++)
        {
            if (pieces[i] == null || !pieceSlots.ContainsKey(pieces[i]))
            {
                return;
            }
        }

        CompletePuzzle();
    }

    private PlacementPuzzleSlot FindSlot(string placementId)
    {
        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i] != null && string.Equals(slots[i].AcceptedPlacementId, placementId, System.StringComparison.Ordinal))
            {
                return slots[i];
            }
        }

        return null;
    }

    private void RebuildReferences()
    {
        dragRoot = dragRoot != null ? dragRoot : transform as RectTransform;
        if (pieces == null || pieces.Length == 0)
        {
            pieces = GetComponentsInChildren<PlacementPuzzlePiece>(true);
        }

        if (slots == null || slots.Length == 0)
        {
            slots = GetComponentsInChildren<PlacementPuzzleSlot>(true);
        }
    }

    private void ValidateConfiguration()
    {
        for (int i = 0; i < pieces.Length; i++)
        {
            if (pieces[i] == null || string.IsNullOrWhiteSpace(pieces[i].PlacementId))
            {
                Debug.LogWarning("Placement puzzle contains a piece without a placement id.", this);
            }
            else if (FindSlot(pieces[i].PlacementId) == null)
            {
                Debug.LogWarning($"No slot accepts placement id '{pieces[i].PlacementId}'.", this);
            }
        }
    }
}
