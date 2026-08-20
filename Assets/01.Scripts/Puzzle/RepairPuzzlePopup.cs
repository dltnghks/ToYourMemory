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
        isCutting = true;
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

        target.StretchPlacedFabric();
        if (!target.IsComplete)
        {
            target.SetCuttingVisuals(true);
        }

        SetFabricRaycasts(piece, false);
        isCutting = true;
    }

    protected override void OnPieceUnsnapped(PlacementPuzzlePiece piece, PlacementPuzzleSlot slot)
    {
        RepairCutTarget target = slot?.GetComponent<RepairCutTarget>();
        if (target != null)
        {
            target.ResetCut();
        }

        SetFabricRaycasts(piece, true);
        RefreshCuttingTargets();
    }

    public override void ResetPuzzle()
    {
        GameDebugger.Log("[RepairPuzzlePopup] ResetPuzzle");
        isCutting = false;
        base.ResetPuzzle();
        ResetCutTargets();
        RefreshCuttingTargets();
        RefreshResetButtonState();
    }

    internal bool TryBeginCut(RepairCutTarget target, PointerEventData eventData)
    {
        if (!isCutting || target == null || !target.HasPlacedFabric ||
            Controller == null || Controller.State != PuzzleState.InProgress)
        {
            return false;
        }

        PuzzleItemUseController itemController = GetComponent<PuzzleItemUseController>();
        return itemController != null && target.CanStartCut(itemController.SelectedItem);
    }

    internal void EndCut(RepairCutTarget target)
    {
        if (target == null || !target.TryCompletePath())
        {
            return;
        }

        target.CompleteCut();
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

    private void RebuildCutTargets()
    {
        if (cutTargets == null || cutTargets.Length == 0)
        {
            cutTargets = GetComponentsInChildren<RepairCutTarget>(true);
        }
    }

    private void ResetCutTargets()
    {
        for (int i = 0; i < cutTargets.Length; i++)
        {
            cutTargets[i]?.ResetCut();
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
                    SetFabricRaycasts(piece, piece.CurrentSlot == null);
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
}
