using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

[DisallowMultipleComponent]
public class PlacementPuzzlePopup : PuzzlePopupBase
{
    protected enum PlacementDropResult
    {
        Accepted,
        FreePlaced,
        Returned
    }

    [Header("Placement Puzzle")]
    [SerializeField] protected RectTransform dragRoot;
    [SerializeField] protected PlacementPuzzlePiece[] pieces;
    [SerializeField] protected PlacementPuzzleSlot[] slots;
    [SerializeField] protected PlacementPuzzleInitialPoint[] initialPoints;
    [SerializeField] protected PlacementPuzzleInitialPlacement[] initialPlacements;
    [SerializeField] protected bool restoreOnWrongDrop = true;
    [SerializeField] private bool allowReplacement = false;
    [SerializeField] protected RectTransform boardRect;

    protected bool RestoreOnWrongDrop
    {
        get => restoreOnWrongDrop;
        set => restoreOnWrongDrop = value;
    }

    private readonly Dictionary<PlacementPuzzlePiece, PlacementPuzzleSlot> pieceSlots = new Dictionary<PlacementPuzzlePiece, PlacementPuzzleSlot>();
    private PlacementPuzzlePiece activePiece;
    private PlacementPuzzleSlot activeOriginSlot;
    private PuzzleItemUseController itemUseController;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    private PlacementPuzzleDevelopmentControls developmentControls;
#endif

    private bool IsObjectDragBlocked
    {
        get
        {
            BindItemUseController();
            return itemUseController != null && itemUseController.BlocksPuzzleObjectDrag;
        }
    }

    protected virtual bool ShowCompletedPlacementLayout => true;

    protected override void Awake()
    {
        base.Awake();
        RebuildReferences();
        ValidateConfiguration();
        PrioritizeUnplacedPieces();
    }

    protected override void OnPuzzleInitialized(PuzzleController controller)
    {
        base.OnPuzzleInitialized(controller);
        bool showCompletedLayout = ShowCompletedPlacementLayout && controller != null &&
            controller.IsSolved;
        ResetLayout(showCompletedLayout);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        developmentControls = PlacementPuzzleDevelopmentControls.Attach(this, TitleText);
#endif
    }

    protected override void OnShow()
    {
        base.OnShow();
        RebuildReferences();
        if (Controller != null && Controller.State == PuzzleState.InProgress)
        {
            CancelActiveDrag();
        }

        PrioritizeUnplacedPieces();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        developmentControls?.ResetForPuzzle();
#endif
    }

    protected override void OnHide()
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        developmentControls?.ResetForPuzzle();
#endif
        StopPlacementFeedback();
        CancelActiveDrag();
        base.OnHide();
    }

    protected virtual void OnDisable()
    {
        StopPlacementFeedback();
        CancelActiveDrag();
    }

    protected virtual void OnDestroy()
    {
        if (itemUseController != null)
        {
            itemUseController.SelectedItemChanged -= HandleSelectedItemChanged;
        }
    }

    public virtual void ResetPuzzle()
    {
        PlaytestLog.Record(PlaytestEventNames.PuzzleReset, this);
        Controller?.ClearPlacementProgress();
        ResetLayout(false);
    }

    internal bool BeginDrag(PlacementPuzzlePiece piece, PointerEventData eventData)
    {
        if (piece == null || Controller == null || Controller.State != PuzzleState.InProgress ||
            IsObjectDragBlocked || activePiece != null || !CanDragPiece(piece))
        {
            PlaytestLog.Record(PlaytestEventNames.PlacementDrag, this, result: PlaytestResults.Rejected, targetId: piece != null ? piece.PlacementId : null,
                reason: IsObjectDragBlocked ? PlaytestReasons.SelectedItemBlocksDrag : PlaytestReasons.StateOrPlacementOrder);
            return false;
        }

        piece.StopPlacementFeedback();
        activePiece = piece;
        GameServices.Audio?.Play(SoundId.UiObjectClick);
        activeOriginSlot = piece.CurrentSlot;
        SetSlotRaycasts(true);
        ClearPieceSlot(piece);
        OnPieceUnsnapped(piece, activeOriginSlot);
        Controller?.RemovePlacementProgress(piece.PlacementId);
        piece.CacheDragOrigin();
        if (dragRoot != null)
        {
            piece.RectTransform.SetParent(dragRoot, true);
            piece.RectTransform.SetAsLastSibling();
            PrioritizeUnplacedPieces();
        }

        ApplyPlacementPointRotation(piece);
        Drag(piece, eventData);
        return true;
    }

    internal void Drag(PlacementPuzzlePiece piece, PointerEventData eventData)
    {
        if (IsObjectDragBlocked)
        {
            CancelActiveDrag();
            return;
        }

        if (piece == null || piece != activePiece || eventData == null || dragRoot == null)
        {
            return;
        }

        Camera eventCamera = eventData.pressEventCamera;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(dragRoot, eventData.position, eventCamera, out Vector2 localPoint))
        {
            piece.RectTransform.anchoredPosition = localPoint;
        }

        PlacementPuzzleSlot hoveredSlot = FindSlotAtPosition(eventData);
        if (IsCompatible(piece, hoveredSlot) && hoveredSlot.SnapTarget != null)
        {
            piece.RectTransform.rotation = hoveredSlot.SnapTarget.rotation;
        }
    }

    internal void EndDrag(PlacementPuzzlePiece piece, PointerEventData eventData)
    {
        if (IsObjectDragBlocked)
        {
            CancelActiveDrag();
            return;
        }

        if (piece == null || piece != activePiece)
        {
            return;
        }

        Vector3 releasePosition = piece.RectTransform.position;
        PlacementDropResult result = PlacementDropResult.Accepted;
        if (piece.CurrentSlot == null)
        {
            TryHandleOverlappingDrop(piece, eventData);
        }

        if (piece.CurrentSlot == null)
        {
            PlaytestLog.Record(PlaytestEventNames.PlacementDrop, this, result: PlaytestResults.Unaccepted, targetId: piece.PlacementId, reason: PlaytestReasons.NoAcceptedSlot);
            result = HandleUnacceptedDrop(piece, eventData);
        }

        activePiece = null;
        activeOriginSlot = null;
        SetSlotRaycasts(false);
        OnDropResolved(piece, result, releasePosition);
        TryComplete();
    }

    protected virtual PlacementDropResult HandleUnacceptedDrop(PlacementPuzzlePiece piece, PointerEventData eventData)
    {
        if (IsOutsideBoard(eventData))
        {
            piece.RestoreDragOrigin();
            RestoreOriginSlot(piece);
            return PlacementDropResult.Returned;
        }

        if (restoreOnWrongDrop)
        {
            piece.RestoreDragOrigin();
            RestoreOriginSlot(piece);
            return PlacementDropResult.Returned;
        }

        piece.RestoreDragRotation();
        return PlacementDropResult.FreePlaced;
    }

    protected virtual void OnDropResolved(PlacementPuzzlePiece piece, PlacementDropResult result, Vector3 releasePosition)
    {
    }

    protected virtual bool IsOutsideBoard(PointerEventData eventData)
    {
        RectTransform targetBoard = boardRect != null ? boardRect : dragRoot;
        return targetBoard != null && (eventData == null || !RectTransformUtility.RectangleContainsScreenPoint(
            targetBoard,
            eventData.position,
            eventData.pressEventCamera));
    }

    private void TryHandleOverlappingDrop(PlacementPuzzlePiece piece, PointerEventData eventData)
    {
        if (piece == null || eventData == null)
        {
            return;
        }

        for (int i = 0; i < slots.Length; i++)
        {
            PlacementPuzzleSlot slot = slots[i];
            if (!IsCompatible(piece, slot))
            {
                continue;
            }

            RectTransform dropArea = slot.transform as RectTransform;
            if (dropArea == null || !RectTransformUtility.RectangleContainsScreenPoint(dropArea, eventData.position, eventData.pressEventCamera))
            {
                continue;
            }

            HandleDrop(slot, piece);
            return;
        }
    }

    internal void HandleDrop(PlacementPuzzleSlot slot, PlacementPuzzlePiece piece)
    {
        if (IsObjectDragBlocked)
        {
            CancelActiveDrag();
            return;
        }

        if (slot == null || piece == null || piece != activePiece || Controller == null ||
            Controller.State != PuzzleState.InProgress || !CanPlacePiece(piece, slot))
        {
            return;
        }

        bool isCorrectSlot = IsCompatible(piece, slot);
        bool canUseSlot = slot.CurrentPiece == null || slot.CurrentPiece == piece || allowReplacement;
        if (!isCorrectSlot || !canUseSlot)
        {
            PlaytestLog.Record(PlaytestEventNames.PlacementDrop, this, result: PlaytestResults.Rejected, targetId: piece.PlacementId,
                value: slot.AcceptedPlacementId, reason: !isCorrectSlot ? PlaytestReasons.IncompatibleSlot : PlaytestReasons.OccupiedSlot);
            return;
        }

        if (slot.CurrentPiece != null && slot.CurrentPiece != piece)
        {
            PlacementPuzzlePiece replacedPiece = slot.CurrentPiece;
            ClearPieceSlot(replacedPiece);
            OnPieceUnsnapped(replacedPiece, slot);
        }

        if (piece.CurrentSlot == slot)
        {
            return;
        }

        SnapPieceToSlot(piece, slot);
    }

    private void SnapPieceToSlot(PlacementPuzzlePiece piece, PlacementPuzzleSlot slot)
    {
        ClearPieceSlot(piece);
        pieceSlots[piece] = slot;
        piece.SetCurrentSlot(slot);
        slot.SetCurrentPiece(piece);
        piece.SnapTo(slot);
        OnPieceSnapped(piece, slot);
        Controller?.SavePlacementProgress(piece.PlacementId, slot.AcceptedPlacementId);
        PlaytestLog.Record(PlaytestEventNames.PlacementDrop, this, result: PlaytestResults.Accepted, targetId: piece.PlacementId, value: slot.AcceptedPlacementId);
        GameServices.Audio?.Play(SoundId.ItemPlaced);
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    public bool CanClearForDevelopment => IsOpen && isActiveAndEnabled && Controller != null &&
        (Controller.State == PuzzleState.InProgress || Controller.State == PuzzleState.Solved ||
         Controller.State == PuzzleState.Completed && PuzzleRewardGrantor.HasRewards(Controller.Definition));

    public bool ClearForDevelopment()
    {
        if (!CanClearForDevelopment)
        {
            return false;
        }

        PuzzleController controller = Controller;
        PuzzleState previousState = controller.State;
        PlaytestLog.Record(PlaytestEventNames.DevelopmentClear, this, result: PlaytestResults.Requested, puzzleId: controller.PuzzleId);
        CancelActiveDrag();
        itemUseController?.CancelUse();
        AutoPlaceForDevelopment();
        if (this != null && controller.State == PuzzleState.InProgress && AreDevelopmentPlacementsComplete())
        {
            CompleteDevelopmentStages();
        }

        if (this != null && controller.IsSolved)
        {
            EnableDevelopmentPickup();
            foreach (PuzzleItemPickup pickup in GetComponentsInChildren<PuzzleItemPickup>(true))
            {
                if (this != null && pickup != null && pickup.isActiveAndEnabled)
                {
                    pickup.OnPointerClick(null);
                }
            }

            if (this != null && controller.State == PuzzleState.Completed && controller.Definition != null &&
                (!controller.Definition.AutoGrantRewardsOnComplete || previousState == PuzzleState.Completed) &&
                PuzzleRewardGrantor.HasRewards(controller.Definition))
            {
                ClaimReward();
            }
        }

        bool cleared = controller.State == PuzzleState.Completed || controller.State == PuzzleState.Rewarded;
        PlaytestLog.Record(PlaytestEventNames.DevelopmentClear, this, result: cleared ? PlaytestResults.Completed : PlaytestResults.Incomplete, puzzleId: controller.PuzzleId);
        return cleared;
    }

    protected virtual void CompleteDevelopmentStages()
    {
        OnPlacementCompleted();
    }

    private bool AreDevelopmentPlacementsComplete()
    {
        bool hasRequiredPiece = false;
        for (int i = 0; i < pieces.Length; i++)
        {
            PlacementPuzzlePiece piece = pieces[i];
            if (piece == null || !piece.RequiredForCompletion)
            {
                continue;
            }

            hasRequiredPiece = true;
            if (piece.CurrentSlot == null || !IsDevelopmentPlacementMatch(piece, piece.CurrentSlot))
            {
                return false;
            }
        }

        return hasRequiredPiece;
    }

    public bool CanAutoPlaceForDevelopment
    {
        get
        {
            if (!IsOpen || !isActiveAndEnabled || Controller == null || Controller.State != PuzzleState.InProgress)
            {
                return false;
            }

            for (int i = 0; i < pieces.Length; i++)
            {
                PlacementPuzzlePiece piece = pieces[i];
                if (piece != null && piece.RequiredForCompletion &&
                    (piece.CurrentSlot == null || !IsDevelopmentPlacementMatch(piece, piece.CurrentSlot)))
                {
                    return true;
                }
            }

            return false;
        }
    }

    public bool AutoPlaceForDevelopment()
    {
        if (!CanAutoPlaceForDevelopment)
        {
            return false;
        }

        CancelActiveDrag();
        itemUseController?.CancelUse();
        for (int i = 0; i < pieces.Length; i++)
        {
            PlacementPuzzlePiece piece = pieces[i];
            if (piece == null || !piece.RequiredForCompletion || piece.CurrentSlot == null ||
                IsDevelopmentPlacementMatch(piece, piece.CurrentSlot))
            {
                continue;
            }

            PlacementPuzzleSlot previousSlot = piece.CurrentSlot;
            OnDevelopmentPieceMoved(piece, previousSlot);
            ClearPieceSlot(piece);
            OnPieceUnsnapped(piece, previousSlot);
            Controller.RemovePlacementProgress(piece.PlacementId);
            piece.RestoreInitialLayout();
        }

        bool placedAny = false;
        bool placedThisPass;
        // Later passes handle dependencies even when pieces are ordered screws, brackets, boards.
        do
        {
            placedThisPass = false;
            for (int i = 0; i < pieces.Length; i++)
            {
                PlacementPuzzlePiece piece = pieces[i];
                if (piece == null || !piece.RequiredForCompletion || piece.CurrentSlot != null || !CanPlacePiece(piece))
                {
                    continue;
                }

                PlacementPuzzleSlot slot = FindDevelopmentSlot(piece);
                if (slot == null)
                {
                    continue;
                }

                SnapPieceToSlot(piece, slot);
                piece.SetRaycastsBlocked(false);
                placedThisPass = true;
                placedAny = true;
            }
        }
        while (placedThisPass);

        SetSlotRaycasts(false);
        PrioritizeUnplacedPieces();
        if (placedAny)
        {
            TryComplete();
        }

        return placedAny;
    }

    protected virtual bool IsDevelopmentPlacementMatch(PlacementPuzzlePiece piece, PlacementPuzzleSlot slot)
    {
        return IsCompatible(piece, slot);
    }

    protected virtual void OnDevelopmentPieceMoved(PlacementPuzzlePiece piece, PlacementPuzzleSlot previousSlot)
    {
    }

    private PlacementPuzzleSlot FindDevelopmentSlot(PlacementPuzzlePiece piece)
    {
        PlacementPuzzleSlot compatibleSlot = null;
        for (int i = 0; i < slots.Length; i++)
        {
            PlacementPuzzleSlot slot = slots[i];
            if (slot == null || slot.CurrentPiece != null || !IsDevelopmentPlacementMatch(piece, slot) || !CanPlacePiece(piece, slot))
            {
                continue;
            }

            if (string.Equals(piece.PlacementId, slot.AcceptedPlacementId, System.StringComparison.Ordinal))
            {
                return slot;
            }

            compatibleSlot = compatibleSlot != null ? compatibleSlot : slot;
        }

        return compatibleSlot;
    }
#endif

    protected virtual void OnPieceSnapped(PlacementPuzzlePiece piece, PlacementPuzzleSlot slot)
    {
    }

    protected virtual bool CanDragPiece(PlacementPuzzlePiece piece)
    {
        return CanPlacePiece(piece);
    }

    protected virtual bool CanPlacePiece(PlacementPuzzlePiece piece)
    {
        return true;
    }

    protected virtual bool CanPlacePiece(PlacementPuzzlePiece piece, PlacementPuzzleSlot slot)
    {
        return CanPlacePiece(piece);
    }

    protected virtual void OnPieceUnsnapped(PlacementPuzzlePiece piece, PlacementPuzzleSlot slot)
    {
    }

    protected virtual bool ApplyConfiguredInitialPlacements()
    {
        if (initialPlacements == null || initialPlacements.Length == 0)
        {
            return false;
        }

        for (int i = 0; i < initialPlacements.Length; i++)
        {
            PlacementPuzzleInitialPlacement initialPlacement = initialPlacements[i];
            if (initialPlacement == null || initialPlacement.Piece == null || initialPlacement.Slot == null)
            {
                Debug.LogWarning("Placement puzzle contains an incomplete initial placement.", this);
                continue;
            }

            PlacementPuzzlePiece piece = initialPlacement.Piece;
            PlacementPuzzleSlot slot = initialPlacement.Slot;
            if (piece.CurrentSlot != null || Controller != null && Controller.TryGetPlacementProgress(piece.PlacementId, out _))
            {
                continue;
            }

            if (!IsCompatible(piece, slot) || slot.CurrentPiece != null)
            {
                Debug.LogWarning($"Initial placement '{piece.name}' does not match slot '{slot.name}'.", this);
                continue;
            }

            pieceSlots[piece] = slot;
            piece.SetCurrentSlot(slot);
            slot.SetCurrentPiece(piece);
            piece.SnapTo(slot);
            OnPieceSnapped(piece, slot);
            Controller?.SavePlacementProgress(piece.PlacementId, slot.AcceptedPlacementId);
        }

        return true;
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
        StopPlacementFeedback();
        CancelActiveDrag();
        SetSlotRaycasts(false);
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

            if (!showCompletedLayout)
            {
                piece.RestoreInitialLayout();
            }

            piece.SetCurrentSlot(null);
            piece.SetRaycastsBlocked(false);
        }

        if (!showCompletedLayout)
        {
            if (Controller != null && Controller.HasPlacementProgress)
            {
                RestoreSavedPlacements();
            }
            else if (!ApplyConfiguredInitialPlacements())
            {
                ApplyInitialLayout();
            }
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
                    OnPieceSnapped(piece, matchingSlot);
                }
            }
        }

        PrioritizeUnplacedPieces();
    }

    private void StopPlacementFeedback()
    {
        if (pieces == null)
        {
            return;
        }

        foreach (PlacementPuzzlePiece piece in pieces)
        {
            if (piece != null)
            {
                piece.StopPlacementFeedback();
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
            SetSlotRaycasts(false);
        }
    }

    private void SetSlotRaycasts(bool enabled)
    {
        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i] != null)
            {
                slots[i].SetRaycastTarget(enabled);
            }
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
        Controller?.SavePlacementProgress(piece.PlacementId, activeOriginSlot.AcceptedPlacementId);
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

        bool hasRequiredPiece = false;
        for (int i = 0; i < pieces.Length; i++)
        {
            if (pieces[i] == null || !pieces[i].RequiredForCompletion)
            {
                continue;
            }

            hasRequiredPiece = true;
            if (!pieceSlots.ContainsKey(pieces[i]))
            {
                return;
            }
        }

        if (hasRequiredPiece)
        {
            OnPlacementCompleted();
        }
    }

    protected virtual void OnPlacementCompleted()
    {
        if (Controller != null && Controller.State == PuzzleState.InProgress && CompletePuzzle())
        {
            GameServices.Audio?.Play(SoundId.PlacementClear);
        }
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

    private void ApplyPlacementPointRotation(PlacementPuzzlePiece piece)
    {
        if (piece == null)
        {
            return;
        }

        PlacementPuzzleSlot targetSlot = FindSlot(piece.PlacementId);
        if (targetSlot == null)
        {
            for (int i = 0; i < slots.Length; i++)
            {
                if (IsCompatible(piece, slots[i]))
                {
                    targetSlot = slots[i];
                    break;
                }
            }
        }

        if (targetSlot != null && targetSlot.SnapTarget != null)
        {
            piece.RectTransform.rotation = targetSlot.SnapTarget.rotation;
        }
    }

    private void ApplyInitialLayout()
    {
        for (int i = 0; i < pieces.Length; i++)
        {
            PlacementPuzzlePiece piece = pieces[i];
            if (piece == null)
            {
                continue;
            }

            piece.RestoreToInitialPoint(FindInitialPoint(piece));
        }

        if (initialPoints == null || initialPoints.Length == 0)
        {
            RegisterInitialPlacements();
        }
    }

    private void RegisterInitialPlacements()
    {
        for (int i = 0; i < pieces.Length; i++)
        {
            PlacementPuzzlePiece piece = pieces[i];
            if (piece == null)
            {
                continue;
            }

            Vector2 screenPoint = RectTransformUtility.WorldToScreenPoint(null, piece.RectTransform.position);
            for (int j = 0; j < slots.Length; j++)
            {
                PlacementPuzzleSlot slot = slots[j];
                RectTransform dropArea = slot != null ? slot.transform as RectTransform : null;
                if (!IsCompatible(piece, slot) || slot.CurrentPiece != null || dropArea == null)
                {
                    continue;
                }

                if (!RectTransformUtility.RectangleContainsScreenPoint(dropArea, screenPoint, null))
                {
                    continue;
                }

                pieceSlots[piece] = slot;
                piece.SetCurrentSlot(slot);
                slot.SetCurrentPiece(piece);
                piece.SnapTo(slot);
                OnPieceSnapped(piece, slot);
                Controller?.SavePlacementProgress(piece.PlacementId, slot.AcceptedPlacementId);
                break;
            }
        }
    }

    private PlacementPuzzleInitialPoint FindInitialPoint(PlacementPuzzlePiece piece)
    {
        for (int i = 0; i < initialPoints.Length; i++)
        {
            if (initialPoints[i] != null && initialPoints[i].Matches(piece))
            {
                return initialPoints[i];
            }
        }

        return null;
    }

    private void RestoreSavedPlacements()
    {
        for (int i = 0; i < pieces.Length; i++)
        {
            PlacementPuzzlePiece piece = pieces[i];
            if (piece == null || !Controller.TryGetPlacementProgress(piece.PlacementId, out string savedSlotId))
            {
                continue;
            }

            PlacementPuzzleSlot savedSlot = FindSlot(savedSlotId);
            if (!IsCompatible(piece, savedSlot) || savedSlot.CurrentPiece != null)
            {
                continue;
            }

            pieceSlots[piece] = savedSlot;
            piece.SetCurrentSlot(savedSlot);
            savedSlot.SetCurrentPiece(piece);
            piece.SnapTo(savedSlot);
            OnPieceSnapped(piece, savedSlot);
        }
    }

    private void RebuildReferences()
    {
        BindItemUseController();
        dragRoot = dragRoot != null ? dragRoot : transform as RectTransform;
        if (pieces == null || pieces.Length == 0)
        {
            pieces = GetComponentsInChildren<PlacementPuzzlePiece>(true);
        }

        if (slots == null || slots.Length == 0)
        {
            slots = GetComponentsInChildren<PlacementPuzzleSlot>(true);
        }

        if (initialPoints == null || initialPoints.Length == 0)
        {
            initialPoints = GetComponentsInChildren<PlacementPuzzleInitialPoint>(true);
        }

    }

    private void BindItemUseController()
    {
        PuzzleItemUseController controller = GetComponent<PuzzleItemUseController>();
        if (itemUseController == controller)
        {
            return;
        }

        if (itemUseController != null)
        {
            itemUseController.SelectedItemChanged -= HandleSelectedItemChanged;
        }

        itemUseController = controller;
        if (itemUseController != null)
        {
            itemUseController.SelectedItemChanged += HandleSelectedItemChanged;
            HandleSelectedItemChanged(itemUseController.SelectedItem);
        }
    }

    private void HandleSelectedItemChanged(ItemDefinition item)
    {
        if (item != null && item.BlockPuzzleObjectDrag)
        {
            CancelActiveDrag();
        }
    }

    private void PrioritizeUnplacedPieces()
    {
        if (dragRoot == null || dragRoot == transform)
        {
            return;
        }

        // Pieces return to dragRoot while unplaced, while snapped pieces live in slot groups.
        // Rendering dragRoot last keeps both the visuals and UI raycasts of movable pieces on top.
        dragRoot.SetAsLastSibling();
    }

    private void ValidateConfiguration()
    {
        for (int i = 0; i < pieces.Length; i++)
        {
            if (pieces[i] == null || (string.IsNullOrWhiteSpace(pieces[i].PlacementId) && string.IsNullOrWhiteSpace(pieces[i].PlacementGroupId)))
            {
                Debug.LogWarning("Placement puzzle contains a piece without a placement id or group id.", this);
            }
            else if (pieces[i].RequiredForCompletion && !HasCompatibleSlot(pieces[i]))
            {
                Debug.LogWarning($"No slot accepts piece '{pieces[i].name}'.", this);
            }
        }
    }

    protected virtual bool IsCompatible(PlacementPuzzlePiece piece, PlacementPuzzleSlot slot)
    {
        if (piece == null || slot == null)
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(piece.PlacementGroupId) && !string.IsNullOrWhiteSpace(slot.AcceptedGroupId))
        {
            return string.Equals(piece.PlacementGroupId, slot.AcceptedGroupId, System.StringComparison.Ordinal);
        }

        return string.Equals(slot.AcceptedPlacementId, piece.PlacementId, System.StringComparison.Ordinal);
    }

    private bool HasCompatibleSlot(PlacementPuzzlePiece piece)
    {
        for (int i = 0; i < slots.Length; i++)
        {
            if (IsCompatible(piece, slots[i]))
            {
                return true;
            }
        }

        return false;
    }

    private PlacementPuzzleSlot FindSlotAtPosition(PointerEventData eventData)
    {
        if (eventData == null)
        {
            return null;
        }

        for (int i = 0; i < slots.Length; i++)
        {
            PlacementPuzzleSlot slot = slots[i];
            RectTransform dropArea = slot != null ? slot.transform as RectTransform : null;
            if (dropArea != null && RectTransformUtility.RectangleContainsScreenPoint(
                dropArea,
                eventData.position,
                eventData.pressEventCamera))
            {
                return slot;
            }
        }

        return null;
    }
}
