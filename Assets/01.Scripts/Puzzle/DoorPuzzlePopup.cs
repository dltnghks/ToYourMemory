using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class DoorPuzzlePopup : PuzzlePopupBase
{
    [Header("Door Knob")]
    [SerializeField] private Image doorknobImage;
    [SerializeField] private DoorKnobInstallTarget installTarget;
    [SerializeField] private ItemDefinition doorknobItem;
    [SerializeField] private ItemDefinition driverItem;
    [SerializeField] private DoorKnobPoint[] repairPoints;

    private bool hasDoorknob;
    private int repairedPointCount;

    public bool HasDoorknob => hasDoorknob;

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

        if (controller != null && (controller.State == PuzzleState.Completed || controller.State == PuzzleState.Rewarded))
        {
            hasDoorknob = true;
            repairedPointCount = repairPoints.Length;
            SetDoorknobRotation(0f);
            SetDoorknobVisible(true);
            installTarget?.SetInteractable(false);
            SetRepairPointsInteractable(false);
            return;
        }

        repairedPointCount = 0;
        ResetRepairPoints();
        SetDoorknobVisible(hasDoorknob);
        installTarget?.SetInteractable(!hasDoorknob);
        SetRepairPointsInteractable(hasDoorknob && controller != null && controller.State == PuzzleState.Available);
    }

    protected override void OnShow()
    {
        base.OnShow();
        SetDoorknobVisible(hasDoorknob);
        installTarget?.SetInteractable(!hasDoorknob && Controller != null && Controller.State == PuzzleState.Available);
        SetRepairPointsInteractable(hasDoorknob && Controller != null && Controller.State == PuzzleState.Available);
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
        GameServices.Audio?.Play(SoundId.ToolUse);
        repairedPointCount++;
        if (repairedPointCount >= repairPoints.Length)
        {
            SetDoorknobRotation(0f);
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

    private void SetDoorknobRotation(float zRotation)
    {
        if (doorknobImage != null)
        {
            doorknobImage.rectTransform.localEulerAngles = new Vector3(0f, 0f, zRotation);
        }
    }

    private void SetRepairPointsInteractable(bool interactable)
    {
        for (int i = 0; i < repairPoints.Length; i++)
        {
            repairPoints[i]?.SetInteractable(interactable);
        }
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
