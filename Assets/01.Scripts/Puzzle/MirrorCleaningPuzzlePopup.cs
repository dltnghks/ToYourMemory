using UnityEngine;
using UnityEngine.EventSystems;

[DisallowMultipleComponent]
public sealed class MirrorCleaningPuzzlePopup : PuzzlePopupBase, IPointerDownHandler, IDragHandler,
    IPointerUpHandler, IEndDragHandler
{
    public const string CleaningMilestoneId = "mirror.cleaned";

    [SerializeField] private MirrorStainTarget[] stains;
    [SerializeField] private RectTransform wipeArea;
    [SerializeField] private MirrorCompletionHighlight completionHighlight;

    private PuzzleItemUseController itemUse;
    private MirrorStainTarget activeStain;
    private ItemDefinition wipeItem;
    private int pointerId;
    private bool hasWipeInput;

    internal bool CanClean => isActiveAndEnabled && IsOpen && Controller != null && Controller.State == PuzzleState.InProgress;

    protected override void Awake()
    {
        base.Awake();
        itemUse = GetComponent<PuzzleItemUseController>();
        if (itemUse != null)
        {
            itemUse.SelectedItemChanged -= HandleSelectedItemChanged;
            itemUse.SelectedItemChanged += HandleSelectedItemChanged;
        }
        if (wipeArea == null)
        {
            foreach (RectTransform rect in GetComponentsInChildren<RectTransform>(true))
            {
                if (rect.name == "MirrorGlass")
                {
                    wipeArea = rect;
                    break;
                }
            }
        }
        if (wipeArea != null)
        {
            // The authored popup uses a background sprite and keeps the old glass placeholder inactive.
            Transform inputSurface = wipeArea.gameObject.activeSelf ? wipeArea : wipeArea.parent.Find("Background");
            if (inputSurface != null && inputSurface.TryGetComponent(out UnityEngine.UI.Graphic wipeGraphic))
            {
                wipeGraphic.raycastTarget = true;
            }
        }
        if (stains == null || stains.Length == 0)
        {
            stains = GetComponentsInChildren<MirrorStainTarget>(true);
        }

        if (stains == null)
        {
            return;
        }

        foreach (MirrorStainTarget stain in stains)
        {
            if (stain != null)
            {
                stain.Cleaned -= HandleStainCleaned;
                stain.Cleaned += HandleStainCleaned;
            }
        }
    }

    protected override void OnPuzzleInitialized(PuzzleController controller)
    {
        base.OnPuzzleInitialized(controller);
        StopWiping();
        completionHighlight?.ResetPresentation();
        if (controller == null || stains == null)
        {
            return;
        }

        bool completed = controller.IsSolved || controller.State == PuzzleState.Rewarded;
        foreach (MirrorStainTarget stain in stains)
        {
            if (stain != null)
            {
                stain.RestoreCleaning(completed || controller.IsTargetCompleted(stain.ProgressId));
            }
        }
    }

    protected override void OnHide()
    {
        StopWiping();
        completionHighlight?.ResetPresentation();
        base.OnHide();
    }

    private void OnDisable()
    {
        StopWiping();
        completionHighlight?.ResetPresentation();
    }

    private void StopWiping()
    {
        hasWipeInput = false;
        activeStain = null;
        wipeItem = null;
        if (stains != null)
        {
            foreach (MirrorStainTarget stain in stains)
            {
                stain?.StopWiping();
            }
        }
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        BeginWipeInput(eventData, null);
    }

    public void OnDrag(PointerEventData eventData)
    {
        DragWipeInput(eventData, null);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        EndWipeInput(eventData);
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        EndWipeInput(eventData);
    }

    internal void BeginWipeInput(PointerEventData eventData, MirrorStainTarget fallbackStain)
    {
        if (!IsLeftPointer(eventData) || (hasWipeInput && pointerId != eventData.pointerId) || !CanReceiveWipeInput())
        {
            return;
        }

        StopWiping();
        GameObject hit = GetHit(eventData, fallbackStain);
        if (!IsWipeAreaHit(eventData, hit))
        {
            return;
        }

        hasWipeInput = true;
        pointerId = eventData.pointerId;
        wipeItem = itemUse.SelectedItem;
        DragWipeInput(eventData, fallbackStain);
    }

    internal void DragWipeInput(PointerEventData eventData, MirrorStainTarget fallbackStain)
    {
        if (!IsLeftPointer(eventData) || !hasWipeInput || pointerId != eventData.pointerId)
        {
            return;
        }
        if (!CanReceiveWipeInput() || itemUse.SelectedItem != wipeItem)
        {
            StopWiping();
            return;
        }

        GameObject hit = GetHit(eventData, fallbackStain);
        if (!IsWipeAreaHit(eventData, hit))
        {
            activeStain?.StopWiping();
            activeStain = null;
            return;
        }

        MirrorStainTarget nextStain = hit.GetComponentInParent<MirrorStainTarget>();
        if (nextStain != null && nextStain != activeStain)
        {
            activeStain?.StopWiping();
            activeStain = nextStain.BeginWiping(eventData) ? nextStain : null;
        }
        else
        {
            activeStain?.ContinueWiping(eventData);
        }
    }

    internal void EndWipeInput(PointerEventData eventData)
    {
        if (IsLeftPointer(eventData) && hasWipeInput && pointerId == eventData.pointerId)
        {
            StopWiping();
        }
    }

    private bool CanReceiveWipeInput()
    {
        return CanClean && itemUse != null && !itemUse.IsUseAnimationPlaying && itemUse.SelectedItem != null &&
            GameServices.Inventory != null && GameServices.Inventory.HasItem(itemUse.SelectedItem);
    }

    private bool IsWipeAreaHit(PointerEventData eventData, GameObject hit)
    {
        return wipeArea != null && hit != null && hit.GetComponentInParent<MirrorCleaningPuzzlePopup>() == this &&
            hit.GetComponentInParent<UnityEngine.UI.Selectable>() == null &&
            hit.GetComponentInParent<PuzzleInventoryIndexItem>() == null &&
            RectTransformUtility.RectangleContainsScreenPoint(wipeArea, eventData.position, eventData.pressEventCamera);
    }

    private static GameObject GetHit(PointerEventData eventData, MirrorStainTarget fallbackStain)
    {
        return eventData.pointerCurrentRaycast.gameObject != null ? eventData.pointerCurrentRaycast.gameObject :
            fallbackStain != null ? fallbackStain.gameObject : null;
    }

    private static bool IsLeftPointer(PointerEventData eventData)
    {
        return eventData != null && eventData.button == PointerEventData.InputButton.Left;
    }

    private void HandleSelectedItemChanged(ItemDefinition item)
    {
        if (item != wipeItem)
        {
            StopWiping();
        }
    }

    private void OnApplicationFocus(bool focused)
    {
        if (!focused)
        {
            StopWiping();
        }
    }

    private void HandleStainCleaned(MirrorStainTarget cleanedStain)
    {
        if (Controller == null || Controller.State != PuzzleState.InProgress || stains == null)
        {
            return;
        }

        Controller.SaveTargetProgress(cleanedStain.ProgressId);

        foreach (MirrorStainTarget stain in stains)
        {
            if (stain != null && stain.gameObject.activeSelf)
            {
                return;
            }
        }

        GameServices.FlowProgress?.MarkPuzzleMilestoneCompleted(Controller.PuzzleId, CleaningMilestoneId);
        StopWiping();
        itemUse?.CancelUse();
        if (completionHighlight != null)
        {
            float duration = Controller.Definition != null ? Controller.Definition.AutoClosePopupDelay : 2f;
            completionHighlight.Play(duration);
        }
        CompletePuzzle();
    }

    private void OnDestroy()
    {
        StopWiping();
        if (itemUse != null)
        {
            itemUse.SelectedItemChanged -= HandleSelectedItemChanged;
        }
        if (stains == null)
        {
            return;
        }

        foreach (MirrorStainTarget stain in stains)
        {
            if (stain != null)
            {
                stain.Cleaned -= HandleStainCleaned;
            }
        }
    }
}
