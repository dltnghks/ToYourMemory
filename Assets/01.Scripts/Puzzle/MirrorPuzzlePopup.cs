using UnityEngine;

[DisallowMultipleComponent]
public sealed class MirrorPuzzlePopup : PuzzlePopupBase
{
    [Header("Mirror Cleaning")]
    [SerializeField] private MirrorStainTarget[] stains;

    public bool HasStainRemaining
    {
        get
        {
            if (stains == null)
            {
                return false;
            }

            for (int i = 0; i < stains.Length; i++)
            {
                if (stains[i] != null && stains[i].gameObject.activeSelf)
                {
                    return true;
                }
            }

            return false;
        }
    }

    protected override void Awake()
    {
        base.Awake();
        RebuildReferences();
        BindStains();
    }

    protected override void OnPuzzleInitialized(PuzzleController controller)
    {
        base.OnPuzzleInitialized(controller);

        if (controller != null && (controller.State == PuzzleState.Completed || controller.State == PuzzleState.Rewarded))
        {
            HideAllStains();
        }
    }

    private void OnDestroy()
    {
        if (stains == null)
        {
            return;
        }

        for (int i = 0; i < stains.Length; i++)
        {
            if (stains[i] != null)
            {
                stains[i].Cleaned -= HandleStainCleaned;
            }
        }
    }

    private void RebuildReferences()
    {
        if (stains == null || stains.Length == 0)
        {
            stains = GetComponentsInChildren<MirrorStainTarget>(true);
        }
    }

    private void BindStains()
    {
        if (stains == null)
        {
            return;
        }

        for (int i = 0; i < stains.Length; i++)
        {
            if (stains[i] != null)
            {
                stains[i].Cleaned -= HandleStainCleaned;
                stains[i].Cleaned += HandleStainCleaned;
            }
        }
    }

    private void HandleStainCleaned(MirrorStainTarget _)
    {
        if (!HasStainRemaining)
        {
            CompletePuzzle();
        }
    }

    private void HideAllStains()
    {
        if (stains == null)
        {
            return;
        }

        for (int i = 0; i < stains.Length; i++)
        {
            if (stains[i] != null)
            {
                stains[i].gameObject.SetActive(false);
            }
        }
    }
}
