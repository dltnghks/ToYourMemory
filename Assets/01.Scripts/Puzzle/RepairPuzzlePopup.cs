using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class RepairPuzzlePopup : PlacementPuzzlePopup
{
    [Header("Repair Puzzle")]
    [SerializeField] private RepairCutTarget[] cutTargets;

    private bool isCutting;

    public bool IsCutting => isCutting;

    protected override void Awake()
    {
        base.Awake();
        RebuildCutTargets();
    }

    protected override void OnPuzzleInitialized(PuzzleController controller)
    {
        base.OnPuzzleInitialized(controller);
        RebuildCutTargets();
        if (controller != null && (controller.State == PuzzleState.Completed || controller.State == PuzzleState.Rewarded))
        {
            isCutting = false;
            for (int i = 0; i < cutTargets.Length; i++)
            {
                cutTargets[i]?.ShowCompleted();
            }
            return;
        }

        isCutting = AreAllFabricsPlaced();
        ResetCutTargets();
        if (isCutting)
        {
            DisableFabricRaycasts();
            for (int i = 0; i < cutTargets.Length; i++)
            {
                cutTargets[i]?.SetCuttingVisuals(true);
            }
        }
    }

    protected override void OnPlacementCompleted()
    {
        isCutting = true;
        DisableFabricRaycasts();
        RebuildCutTargets();
        for (int i = 0; i < cutTargets.Length; i++)
        {
            cutTargets[i]?.SetCuttingVisuals(true);
        }
    }

    protected override void OnPieceSnapped(PlacementPuzzlePiece piece, PlacementPuzzleSlot slot)
    {
        slot?.GetComponent<RepairCutTarget>()?.StretchPlacedFabric();
    }

    internal bool TryBeginCut(RepairCutTarget target, PointerEventData eventData)
    {
        if (!isCutting || target == null || Controller == null || Controller.State != PuzzleState.InProgress)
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
        for (int i = 0; i < cutTargets.Length; i++)
        {
            if (cutTargets[i] == null || !cutTargets[i].IsComplete)
            {
                return;
            }
        }

        isCutting = false;
        CompletePuzzle();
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

    private bool AreAllFabricsPlaced()
    {
        if (pieces == null || pieces.Length == 0)
        {
            return false;
        }

        for (int i = 0; i < pieces.Length; i++)
        {
            if (pieces[i] != null && pieces[i].RequiredForCompletion && pieces[i].CurrentSlot == null)
            {
                return false;
            }
        }

        return true;
    }

    private void DisableFabricRaycasts()
    {
        PlacementPuzzlePiece[] fabrics = GetComponentsInChildren<PlacementPuzzlePiece>(true);
        for (int i = 0; i < fabrics.Length; i++)
        {
            Image image = fabrics[i].GetComponent<Image>();
            if (image != null)
            {
                image.raycastTarget = false;
            }

            CanvasGroup canvasGroup = fabrics[i].GetComponent<CanvasGroup>();
            if (canvasGroup != null)
            {
                canvasGroup.blocksRaycasts = false;
            }
        }
    }
}
