using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class RepairPuzzlePopup : PlacementPuzzlePopup, IPuzzleItemUsePointerProvider,
    IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    [Header("Repair Puzzle")]
    [SerializeField] private RepairCutTarget[] cutTargets;
    [SerializeField] private RepairSewTarget[] sewTargets;
    [SerializeField] private Button resetButton;

    private bool isCutting;
    private RepairedSuitFabricData pendingSuitData;
    private ItemDefinition pendingSuitItem;
    private PuzzleItemUseController cutItemUse;
    private RepairCutTarget activeCutInputTarget;
    private ItemDefinition cutInputItem;
    private bool hasCutInput;
    private bool hasStartedCutInput;
    private int cutPointerId;

    public bool IsCutting => isCutting;

    protected override bool ShowCompletedPlacementLayout => false;

    public bool ShouldShowPointerCenter(ItemDefinition item, GameObject pointerTarget, IPuzzleItemUseTarget activeUseTarget)
    {
        if (!isActiveAndEnabled)
        {
            return false;
        }

        for (int i = 0; cutTargets != null && i < cutTargets.Length; i++)
        {
            if (cutTargets[i] != null && cutTargets[i].IsDragging)
            {
                return false;
            }
        }

        RepairSewTarget target = activeUseTarget as RepairSewTarget;
        if (activeUseTarget == null && pointerTarget != null)
        {
            target = pointerTarget.GetComponentInParent<RepairSewTarget>();
        }

        return target != null && target.GetComponentInParent<RepairPuzzlePopup>() == this && target.CanUseItem(item);
    }

    protected override void Awake()
    {
        base.Awake();
        EventBus.Subscribe<PuzzleStateChangedEvent>(HandlePuzzleStateChanged);
        RebuildCutTargets();
        cutItemUse = GetComponent<PuzzleItemUseController>();
        if (cutItemUse != null)
        {
            cutItemUse.SelectedItemChanged += HandleCutToolChanged;
        }
        EnsureResetButton();
        BindResetButton();
    }

    protected override void OnDestroy()
    {
        CancelCutGesture();
        if (cutItemUse != null)
        {
            cutItemUse.SelectedItemChanged -= HandleCutToolChanged;
        }
        EventBus.Unsubscribe<PuzzleStateChangedEvent>(HandlePuzzleStateChanged);
        base.OnDestroy();
    }

    protected override void OnPuzzleInitialized(PuzzleController controller)
    {
        CancelCutGesture();
        pendingSuitData = null;
        pendingSuitItem = null;
        RebuildCutTargets();
        ResetCutTargets();
        ResetSewTargets();
        base.OnPuzzleInitialized(controller);
        if (controller != null && controller.IsSolved)
        {
            isCutting = false;
            for (int i = 0; i < cutTargets.Length; i++)
            {
                cutTargets[i]?.ShowCompleted();
            }
            for (int i = 0; i < sewTargets.Length; i++)
            {
                sewTargets[i]?.CompleteSewing();
            }
        }
        else
        {
            RestoreCompletedCutTargets();
            RestoreCompletedSewTargets();
        }

        RefreshCuttingTargets();
        RefreshResetButtonState();
    }

    protected override void OnShow()
    {
        CancelCutGesture();
        base.OnShow();
        EnsureResetButton();
        BindResetButton();
        RefreshResetButtonState();
        RefreshCuttingTargets();
    }

    protected override void OnHide()
    {
        CancelCutGesture();
        base.OnHide();
    }

    protected override void OnDisable()
    {
        CancelCutGesture();
        base.OnDisable();
    }

    private void OnApplicationFocus(bool focused)
    {
        if (!focused)
        {
            CancelCutGesture();
        }
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        BeginCutInput(eventData, null);
    }

    public void OnDrag(PointerEventData eventData)
    {
        DragCutInput(eventData, null);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        EndCutInput(eventData);
    }

    internal void BeginCutInput(PointerEventData eventData, RepairCutTarget hintedTarget)
    {
        if (!IsLeftPointer(eventData) || (hasCutInput && cutPointerId != eventData.pointerId) ||
            !CanReceiveCutInput())
        {
            return;
        }

        CancelCutGesture();
        GameObject hit = eventData.pointerCurrentRaycast.gameObject;
        Transform origin = hit != null ? hit.transform : hintedTarget != null ? hintedTarget.transform : null;
        if (boardRect == null || origin == null || !origin.IsChildOf(transform) ||
            !RectTransformUtility.RectangleContainsScreenPoint(boardRect, eventData.position, eventData.pressEventCamera) ||
            origin.GetComponentInParent<Selectable>() != null ||
            origin.GetComponentInParent<PuzzleInventoryIndexItem>() != null)
        {
            return;
        }

        PlacementPuzzlePiece fabric = origin.GetComponentInParent<PlacementPuzzlePiece>();
        if (fabric != null && fabric.CurrentSlot == null)
        {
            return;
        }

        hasCutInput = true;
        cutPointerId = eventData.pointerId;
        cutInputItem = cutItemUse.SelectedItem;
        DragCutInput(eventData, hintedTarget);
    }

    internal void DragCutInput(PointerEventData eventData, RepairCutTarget hintedTarget)
    {
        if (!IsLeftPointer(eventData) || !hasCutInput || cutPointerId != eventData.pointerId)
        {
            return;
        }

        if (!CanReceiveCutInput() || cutItemUse.SelectedItem != cutInputItem)
        {
            CancelCutGesture();
            return;
        }

        if (hasStartedCutInput)
        {
            if (activeCutInputTarget != null && activeCutInputTarget.isActiveAndEnabled)
            {
                activeCutInputTarget.ContinueCut(eventData);
            }
            return;
        }

        GameObject hit = eventData.pointerCurrentRaycast.gameObject;
        RepairCutTarget target = hit != null ? hit.GetComponentInParent<RepairCutTarget>() : hintedTarget;
        if (target != null && target.isActiveAndEnabled &&
            target.GetComponentInParent<RepairPuzzlePopup>() == this &&
            target.HasPlacedFabric && !target.IsComplete && target.CanUseCutTool(cutInputItem) &&
            target.TryStartCut(eventData))
        {
            activeCutInputTarget = target;
            hasStartedCutInput = true;
        }
    }

    internal void EndCutInput(PointerEventData eventData)
    {
        if (!IsLeftPointer(eventData) || !hasCutInput || cutPointerId != eventData.pointerId)
        {
            return;
        }

        RepairCutTarget target = activeCutInputTarget;
        ClearCutInput();
        target?.ReleaseCut();
    }

    private bool CanReceiveCutInput()
    {
        return isActiveAndEnabled && isCutting && Controller != null && Controller.State == PuzzleState.InProgress &&
            cutItemUse != null && cutItemUse.IsUsingItem && !cutItemUse.IsUseAnimationPlaying;
    }

    private static bool IsLeftPointer(PointerEventData eventData)
    {
        return eventData != null && eventData.button == PointerEventData.InputButton.Left;
    }

    private void HandleCutToolChanged(ItemDefinition item)
    {
        CancelCutGesture();
    }

    private void CancelCutGesture()
    {
        RepairCutTarget target = activeCutInputTarget;
        ClearCutInput();
        target?.CancelCutInput();
    }

    private void ClearCutInput()
    {
        hasCutInput = false;
        hasStartedCutInput = false;
        activeCutInputTarget = null;
        cutInputItem = null;
    }

    protected override void OnPlacementCompleted()
    {
        RefreshCuttingTargets();
    }

    protected override bool IsCompatible(PlacementPuzzlePiece piece, PlacementPuzzleSlot slot)
    {
        return piece != null && slot != null;
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    protected override void CompleteDevelopmentStages()
    {
        for (int i = 0; i < cutTargets.Length; i++)
        {
            RepairCutTarget target = cutTargets[i];
            if (target != null && !target.IsComplete)
            {
                target.CompleteCut();
                Controller.SaveCutProgress(target.ProgressId);
            }
        }

        RefreshCuttingTargets();
        for (int i = 0; i < sewTargets.Length; i++)
        {
            RepairSewTarget target = sewTargets[i];
            if (target != null && !target.IsComplete)
            {
                TryCompleteSew(target);
            }
        }
    }

    protected override bool IsDevelopmentPlacementMatch(PlacementPuzzlePiece piece, PlacementPuzzleSlot slot)
    {
        RepairPuzzleDefinition definition = Controller != null ? Controller.Definition as RepairPuzzleDefinition : null;
        return definition != null && piece != null && slot != null && piece.FabricType != FabricType.None &&
            piece.FabricType == definition.GetDevelopmentAnswer(slot.AcceptedPlacementId);
    }

    protected override void OnDevelopmentPieceMoved(PlacementPuzzlePiece piece, PlacementPuzzleSlot previousSlot)
    {
        RepairCutTarget target = previousSlot.GetComponent<RepairCutTarget>();
        if (Controller != null && target != null)
        {
            GameServices.PuzzleProgress?.RemoveDevelopmentCutProgress(Controller.PuzzleId, target.ProgressId);
        }
    }
#endif

    protected override void OnPieceSnapped(PlacementPuzzlePiece piece, PlacementPuzzleSlot slot)
    {
        RepairCutTarget target = slot?.GetComponent<RepairCutTarget>();
        if (target == null)
        {
            return;
        }

        target.ShowPlacedFabric(piece);
        SetFabricVisible(piece, false);
        if (!target.IsComplete)
        {
            target.SetCuttingVisuals(true);
        }

        SetFabricRaycasts(piece, false);
        RefreshCuttingTargets();
    }

    protected override void OnPieceUnsnapped(PlacementPuzzlePiece piece, PlacementPuzzleSlot slot)
    {
        RepairCutTarget target = slot?.GetComponent<RepairCutTarget>();
        if (target != null)
        {
            target.HidePlacedFabric();
            target.ResetCut();
            target.GetComponent<RepairSewTarget>()?.ResetSewing();
        }

        SetFabricRaycasts(piece, true);
        SetFabricVisible(piece, true);
        RefreshCuttingTargets();
    }

    public override void ResetPuzzle()
    {
        CancelCutGesture();
        GameDebugger.Log("[RepairPuzzlePopup] ResetPuzzle");
        isCutting = false;
        GetComponent<PuzzleItemUseController>()?.CancelUse();
        Controller?.ClearCutProgress();
        Controller?.ClearSewProgress();
        ResetSewTargets();
        ResetCutTargets();
        base.ResetPuzzle();
        RefreshCuttingTargets();
        RefreshResetButtonState();
    }

    internal bool TryBeginCut(RepairCutTarget target, PointerEventData eventData)
    {
        if (!isCutting)
        {
            GameDebugger.LogWarning(
                "[RepairPuzzlePopup] Cut start rejected. reason=no active cutting target.",
                this);
            return false;
        }

        if (target == null)
        {
            GameDebugger.LogWarning(
                "[RepairPuzzlePopup] Cut start rejected. reason=target is null.",
                this);
            return false;
        }

        if (Controller == null)
        {
            GameDebugger.LogWarning(
                "[RepairPuzzlePopup] Cut start rejected. reason=PuzzleController is null.",
                this);
            return false;
        }

        if (Controller.State != PuzzleState.InProgress)
        {
            GameDebugger.LogWarning(
                $"[RepairPuzzlePopup] Cut start rejected. reason=invalid puzzle state, state={Controller.State}.",
                this);
            return false;
        }

        PuzzleItemUseController itemController = GetComponent<PuzzleItemUseController>();
        if (itemController == null)
        {
            GameDebugger.LogWarning(
                "[RepairPuzzlePopup] Cut start rejected. reason=PuzzleItemUseController is null.",
                this);
            return false;
        }

        return target.CanStartCut(itemController.SelectedItem);
    }

    internal void EndCut(RepairCutTarget target)
    {
        if (target == null)
        {
            return;
        }

        if (!target.TryCompletePath())
        {
            FailCut(target, "pointer released before the required path was complete");
            return;
        }

        target.CompleteCut();
        Controller?.SaveCutProgress(target.ProgressId);
        PlaytestLog.Record(PlaytestEventNames.RepairCut, this, result: PlaytestResults.Completed, targetId: target.ProgressId, value: target.AppliedFabricType.ToString());
        RefreshCuttingTargets();
    }

    internal bool CanSew(RepairSewTarget target)
    {
        return Controller != null && Controller.State == PuzzleState.InProgress &&
            target != null && target.IsReadyToSew && target.CutTarget.HasPlacedFabric;
    }

    internal bool TryCompleteSew(RepairSewTarget target)
    {
        if (!CanSew(target))
        {
            return false;
        }

        bool completesSuit = WillCompleteSuit(target);
        RepairedSuitFabricData suitData = null;
        InventoryManager inventory = GameServices.Inventory;
        ItemDefinition suitItem = FindSuitReward(Controller);
        if (completesSuit)
        {
            if (!TryCaptureSuitData(out suitData))
            {
                Debug.LogError("[RepairPuzzlePopup] Could not capture the completed suit fabrics.", this);
                return false;
            }

            if (suitItem == null || !PuzzleRewardGrantor.CanGrantRewards(Controller.Definition, inventory))
            {
                EventBus.Publish(new InteractionBlockedEvent(Controller.Definition != null
                    ? Controller.Definition.RewardBlockedMessage
                    : "You cannot receive the reward."));
                return false;
            }
        }

        target.CompleteSewing();
        Controller.SaveSewProgress(target.ProgressId);
        PlaytestLog.Record(PlaytestEventNames.RepairSew, this, result: PlaytestResults.Completed, targetId: target.ProgressId, value: target.CutTarget.AppliedFabricType.ToString());
        RefreshCuttingTargets();
        if (!completesSuit)
        {
            return true;
        }

        isCutting = false;
        pendingSuitData = suitData;
        pendingSuitItem = suitItem;
        if (CompletePuzzle())
        {
            if (Controller.State != PuzzleState.Solved)
            {
                StorePendingSuitData();
            }

            if (this != null && isActiveAndEnabled)
            {
                RefreshCommonState();
            }
        }

        if (this != null && isActiveAndEnabled)
        {
            RefreshResetButtonState();
        }

        return true;
    }

    private bool WillCompleteSuit(RepairSewTarget completingTarget)
    {
        if (cutTargets == null || cutTargets.Length == 0 || sewTargets == null || sewTargets.Length != cutTargets.Length)
        {
            return false;
        }

        for (int i = 0; i < sewTargets.Length; i++)
        {
            if (sewTargets[i] == null || (sewTargets[i] != completingTarget && !sewTargets[i].IsComplete))
            {
                return false;
            }
        }

        return true;
    }

    private bool TryCaptureSuitData(out RepairedSuitFabricData suitData)
    {
        Dictionary<string, FabricType> fabrics = new Dictionary<string, FabricType>();
        for (int i = 0; i < cutTargets.Length; i++)
        {
            RepairCutTarget target = cutTargets[i];
            if (target == null || !target.IsComplete || target.AppliedFabricType == FabricType.None ||
                fabrics.ContainsKey(target.ProgressId))
            {
                suitData = null;
                return false;
            }

            fabrics.Add(target.ProgressId, target.AppliedFabricType);
        }

        suitData = new RepairedSuitFabricData(fabrics);
        if (!suitData.TryGetFabric(RepairedSuitFabricData.CardiganId, out _) ||
            !suitData.TryGetFabric(RepairedSuitFabricData.NecktieId, out _) ||
            !suitData.TryGetFabric(RepairedSuitFabricData.PantsId, out _))
        {
            suitData = null;
            return false;
        }

        return true;
    }

    public override bool ClaimReward()
    {
        if (pendingSuitData == null && IsPuzzleSolved)
        {
            TryCaptureSuitData(out pendingSuitData);
            pendingSuitItem = FindSuitReward(Controller);
        }

        bool claimed = base.ClaimReward();
        if (claimed)
        {
            StorePendingSuitData();
        }

        return claimed;
    }

    private void StorePendingSuitData()
    {
        if (pendingSuitItem == null || pendingSuitData == null)
        {
            return;
        }

        InventoryManager inventory = GameServices.Inventory;
        if (inventory != null && inventory.SetItemData(pendingSuitItem, pendingSuitData))
        {
            pendingSuitItem = null;
            pendingSuitData = null;
        }
        else
        {
            Debug.LogError("[RepairPuzzlePopup] Could not store the repaired suit fabrics.", this);
        }
    }


    private static ItemDefinition FindSuitReward(PuzzleController controller)
    {
        IReadOnlyList<PuzzleReward> rewards = controller != null && controller.Definition != null
            ? controller.Definition.Rewards
            : null;
        if (rewards == null)
        {
            return null;
        }

        for (int i = 0; i < rewards.Count; i++)
        {
            ItemDefinition item = rewards[i]?.Item;
            if (item != null && item.ItemId == "attic_repaired_suit")
            {
                return item;
            }
        }

        return null;
    }

    internal void FailCut(RepairCutTarget target, string reason)
    {
        if (target == null || target.IsComplete)
        {
            return;
        }

        GameDebugger.LogWarning(
            $"[RepairPuzzlePopup] Cut failed. target={target.name}, reason={reason}, {target.GetCutProgressDebugInfo()}.",
            this);
        PlaytestLog.Record(PlaytestEventNames.RepairCut, this, result: PlaytestResults.Failed, targetId: target.ProgressId, reason: reason);
        GameServices.Audio?.Play(SoundId.PuzzleFail);
        target.ResetCut();
        RefreshCuttingTargets();
    }

    private void RebuildCutTargets()
    {
        if (cutTargets == null || cutTargets.Length == 0)
        {
            cutTargets = GetComponentsInChildren<RepairCutTarget>(true);
        }

        if (sewTargets == null || sewTargets.Length == 0)
        {
            sewTargets = GetComponentsInChildren<RepairSewTarget>(true);
        }
    }

    private void RestoreCompletedCutTargets()
    {
        if (Controller == null)
        {
            return;
        }

        for (int i = 0; i < cutTargets.Length; i++)
        {
            RepairCutTarget target = cutTargets[i];
            if (target != null && Controller.IsCutCompleted(target.ProgressId))
            {
                target.ShowCompleted();
            }
        }
    }

    private void ResetCutTargets()
    {
        for (int i = 0; i < cutTargets.Length; i++)
        {
            RepairCutTarget target = cutTargets[i];
            if (target == null)
            {
                continue;
            }

            target.ResetCut();
            if (!target.HasPlacedFabric)
            {
                target.HidePlacedFabric();
            }
        }
    }

    private void RestoreCompletedSewTargets()
    {
        if (Controller == null)
        {
            return;
        }

        for (int i = 0; i < sewTargets.Length; i++)
        {
            RepairSewTarget target = sewTargets[i];
            if (target != null && target.IsReadyToSew && Controller.IsSewCompleted(target.ProgressId))
            {
                target.CompleteSewing();
            }
        }
    }

    private void ResetSewTargets()
    {
        for (int i = 0; i < sewTargets.Length; i++)
        {
            sewTargets[i]?.ResetSewing();
        }
    }

    private void RefreshCuttingTargets()
    {
        bool hasCuttingTarget = false;
        if (cutTargets != null)
        {
            for (int i = 0; i < cutTargets.Length; i++)
            {
                RepairCutTarget target = cutTargets[i];
                if (target == null)
                {
                    continue;
                }

                bool canCut = target.HasPlacedFabric && !target.IsComplete;
                if (!canCut)
                {
                    target.HidePlacedFabric();
                }

                target.SetCuttingVisuals(canCut);
                if (canCut)
                {
                    hasCuttingTarget = true;
                    PlacementPuzzlePiece placedFabric = target.GetComponentInChildren<PlacementPuzzlePiece>(true);
                    SetFabricRaycasts(placedFabric, false);
                }
            }
        }

        if (pieces != null)
        {
            for (int i = 0; i < pieces.Length; i++)
            {
                PlacementPuzzlePiece piece = pieces[i];
                if (piece != null)
                {
                    bool isUnplaced = piece.CurrentSlot == null;
                    SetFabricRaycasts(piece, isUnplaced);
                    SetFabricVisible(piece, isUnplaced);
                }
            }
        }

        for (int i = 0; i < sewTargets.Length; i++)
        {
            sewTargets[i]?.RefreshVisuals();
        }

        isCutting = hasCuttingTarget;
    }

    private void EnsureResetButton()
    {
        if (resetButton != null)
        {
            return;
        }

        Button[] buttons = GetComponentsInChildren<Button>(true);
        for (int i = 0; i < buttons.Length; i++)
        {
            if (buttons[i].name == "ResetButton")
            {
                resetButton = buttons[i];
                return;
            }
        }
    }

    private void BindResetButton()
    {
        if (resetButton == null)
        {
            return;
        }

        resetButton.onClick.RemoveListener(ResetPuzzle);
        resetButton.onClick.AddListener(ResetPuzzle);
    }

    private void HandlePuzzleStateChanged(PuzzleStateChangedEvent eventData)
    {
        if (Controller == eventData.Puzzle)
        {
            RefreshCuttingTargets();
            RefreshResetButtonState();
        }
    }

    private void RefreshResetButtonState()
    {
        if (resetButton != null)
        {
            resetButton.interactable = Controller != null && Controller.State == PuzzleState.InProgress;
        }
    }

    private static void SetFabricRaycasts(PlacementPuzzlePiece piece, bool enabled)
    {
        if (piece == null)
        {
            return;
        }

        Image image = piece.GetComponent<Image>();
        if (image != null)
        {
            image.raycastTarget = enabled;
        }

        CanvasGroup canvasGroup = piece.GetComponent<CanvasGroup>();
        if (canvasGroup != null)
        {
            canvasGroup.blocksRaycasts = enabled;
            canvasGroup.interactable = enabled;
        }
    }

    private static void SetFabricVisible(PlacementPuzzlePiece piece, bool visible)
    {
        if (piece == null)
        {
            return;
        }

        CanvasGroup canvasGroup = piece.GetComponent<CanvasGroup>();
        if (canvasGroup != null)
        {
            canvasGroup.alpha = visible ? 1f : 0f;
        }
    }
}
