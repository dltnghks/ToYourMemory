using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class DoorPuzzlePopup : PuzzlePopupBase
{
    public const string DoorknobPlacementId = "doorknob";
    public const string DoorknobSlotId = "installed";
    [Header("Door Knob")]
    [SerializeField] private Image doorknobImage;
    [SerializeField] private DoorKnobInstallTarget installTarget;
    [SerializeField] private ItemDefinition doorknobItem;
    [SerializeField] private ItemDefinition driverItem;
    [SerializeField] private DoorKnobPoint[] repairPoints;

    private bool hasDoorknob;
    private int repairedPointCount;
    private Quaternion initialDoorknobRotation;
    private bool hasInitialDoorknobRotation;

    public bool HasDoorknob => hasDoorknob;
    internal ItemDefinition DoorknobItem => doorknobItem;

    protected override void Awake()
    {
        base.Awake();
        RebuildReferences();
        ResetRepairPoints();
        SetDoorknobVisible(false);
    }

    protected override void OnPuzzleInitialized(PuzzleController controller)
    {
        base.OnPuzzleInitialized(controller);
        RebuildReferences();
        ResetRepairPoints();
        hasDoorknob = controller != null && (controller.IsSolved ||
            controller.TryGetPlacementProgress(DoorknobPlacementId, out string slotId) && slotId == DoorknobSlotId);
        for (int i = 0; i < repairPoints.Length; i++)
        {
            DoorKnobPoint point = repairPoints[i];
            if (point != null && hasDoorknob && (controller.IsSolved || controller.IsScrewTightened(point.ProgressId)))
            {
                point.MarkRepaired();
                repairedPointCount++;
            }
        }
        bool repaired = controller != null && (controller.IsSolved ||
            hasDoorknob && repairPoints.Length > 0 && repairedPointCount == repairPoints.Length);
        SetDoorknobRotation(repaired);
        SetDoorknobVisible(hasDoorknob);
        RefreshInteraction();
    }

    protected override void OnShow()
    {
        base.OnShow();
        SetDoorknobVisible(hasDoorknob);
        RefreshInteraction();
    }

    internal bool CanInstallDoorknob(ItemDefinition item)
    {
        return item != null &&
            item == doorknobItem &&
            !hasDoorknob &&
            Controller != null &&
            Controller.State == PuzzleState.InProgress;
    }

    internal bool InstallDoorknob(ItemDefinition item)
    {
        if (!CanInstallDoorknob(item))
        {
            return false;
        }

        hasDoorknob = true;
        Controller.SavePlacementProgress(DoorknobPlacementId, DoorknobSlotId);
        SetDoorknobVisible(true);
        installTarget?.SetInteractable(false);
        SetRepairPointsInteractable(true);
        GameServices.Audio?.Play(SoundId.ItemPlaced);
        return true;
    }

    internal bool CanRepairPoint(DoorKnobPoint point, ItemDefinition item)
    {
        return point != null &&
            item != null &&
            item == driverItem &&
            hasDoorknob &&
            Controller != null &&
            Controller.State == PuzzleState.InProgress &&
            !point.IsRepaired;
    }

    internal bool TryRepairPoint(DoorKnobPoint point, ItemDefinition item)
    {
        if (!CanRepairPoint(point, item))
        {
            return false;
        }

        point.MarkRepaired();
        Controller.SaveScrewProgress(point.ProgressId);
        GameServices.Audio?.Play(SoundId.ToolUse);
        repairedPointCount++;
        if (repairedPointCount >= repairPoints.Length)
        {
            SetDoorknobRotation(true);
            SetRepairPointsInteractable(false);
            CompletePuzzle();
        }

        return true;
    }

    private void SetDoorknobVisible(bool visible)
    {
        if (doorknobImage != null)
        {
            doorknobImage.gameObject.SetActive(visible);
            doorknobImage.raycastTarget = false;
        }
    }

    private void SetDoorknobRotation(bool repaired)
    {
        if (doorknobImage != null)
        {
            doorknobImage.rectTransform.localRotation = repaired ? Quaternion.identity : initialDoorknobRotation;
        }
    }

    private void SetRepairPointsInteractable(bool interactable)
    {
        for (int i = 0; i < repairPoints.Length; i++)
        {
            repairPoints[i]?.SetInteractable(interactable);
        }
    }

    private void RefreshInteraction()
    {
        bool active = Controller != null && (Controller.State == PuzzleState.Available || Controller.State == PuzzleState.InProgress);
        installTarget?.SetInteractable(active && !hasDoorknob);
        SetRepairPointsInteractable(active && hasDoorknob);
    }

    private void ResetRepairPoints()
    {
        repairedPointCount = 0;
        for (int i = 0; i < repairPoints.Length; i++)
        {
            repairPoints[i]?.ResetPoint();
        }
    }

    private void RebuildReferences()
    {
        doorknobImage = doorknobImage != null ? doorknobImage : FindChild<Image>("DoorknobImage");
        if (!hasInitialDoorknobRotation && doorknobImage != null)
        {
            initialDoorknobRotation = doorknobImage.rectTransform.localRotation;
            hasInitialDoorknobRotation = true;
        }
        installTarget = installTarget != null ? installTarget : GetComponentInChildren<DoorKnobInstallTarget>(true);
        if (repairPoints == null || repairPoints.Length == 0)
        {
            repairPoints = GetComponentsInChildren<DoorKnobPoint>(true);
        }
    }

    private T FindChild<T>(string childName) where T : Component
    {
        Transform[] children = GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < children.Length; i++)
        {
            if (children[i].name == childName && children[i].TryGetComponent(out T component))
            {
                return component;
            }
        }

        return null;
    }
}
