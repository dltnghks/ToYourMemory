using UnityEngine;

[DisallowMultipleComponent]
public sealed class MirrorCleaningPuzzlePopup : PuzzlePopupBase
{
    public const string CleaningMilestoneId = "mirror.cleaned";

    [SerializeField] private MirrorStainTarget[] stains;

    protected override void Awake()
    {
        base.Awake();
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
        if (controller == null || stains == null)
        {
            return;
        }

        bool completed = controller.IsSolved || controller.State == PuzzleState.Rewarded;
        foreach (MirrorStainTarget stain in stains)
        {
            if (stain != null)
            {
                stain.gameObject.SetActive(!completed && !controller.IsTargetCompleted(stain.ProgressId));
            }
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
        CompletePuzzle();
    }

    private void OnDestroy()
    {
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
