using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class RepairPuzzlePopup : PlacementPuzzlePopup
{
    [Header("Repair Puzzle")]
    [SerializeField] private RepairCutTarget[] cutTargets;
    [SerializeField] private Button resetButton;

    private bool isCutting;

    public bool IsCutting => isCutting;

    protected override void Awake()
    {
        base.Awake();
        EventBus.Subscribe<PuzzleStateChangedEvent>(HandlePuzzleStateChanged);
        RebuildCutTargets();
        EnsureResetButton();
        BindResetButton();
    }

    private void OnDestroy()
    {
        EventBus.Unsubscribe<PuzzleStateChangedEvent>(HandlePuzzleStateChanged);
    }

    protected override void OnPuzzleInitialized(PuzzleController controller)
    {
        base.OnPuzzleInitialized(controller);
        RebuildCutTargets();
        RefreshResetButtonState();
        if (controller != null && (controller.State == PuzzleState.Completed || controller.State == PuzzleState.Rewarded))
        {
            isCutting = false;
            for (int i = 0; i < cutTargets.Length; i++)
            {
                cutTargets[i]?.ShowCompleted();
            }
            return;
        }

        ResetCutTargets();
        RestoreCompletedCutTargets();
        RefreshCuttingTargets();
    }

    protected override void OnShow()
    {
        base.OnShow();
        EnsureResetButton();
        BindResetButton();
        RefreshResetButtonState();
        RefreshCuttingTargets();
    }

    protected override void OnPlacementCompleted()
    {
        RefreshCuttingTargets();
    }

    protected override bool IsCompatible(PlacementPuzzlePiece piece, PlacementPuzzleSlot slot)
    {
        return piece != null && slot != null;
    }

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
        }

        SetFabricRaycasts(piece, true);
        SetFabricVisible(piece, true);
        RefreshCuttingTargets();
    }

    public override void ResetPuzzle()
    {
        GameDebugger.Log("[RepairPuzzlePopup] ResetPuzzle");
        isCutting = false;
        Controller?.ClearCutProgress();
        base.ResetPuzzle();
        ResetCutTargets();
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
        RefreshCuttingTargets();
        for (int i = 0; i < cutTargets.Length; i++)
        {
            if (cutTargets[i] == null || !cutTargets[i].IsComplete)
            {
                return;
            }
        }

        isCutting = false;
        CompletePuzzle();
        RefreshResetButtonState();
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
        target.ResetCut();
        RefreshCuttingTargets();
    }

    private void RebuildCutTargets()
    {
        if (cutTargets == null || cutTargets.Length == 0)
        {
            cutTargets = GetComponentsInChildren<RepairCutTarget>(true);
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
