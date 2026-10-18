using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public abstract class PuzzlePopupBase : UIPopupBase
{
    [Header("Puzzle Common UI")]
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private Button closeButton;

    [Header("Puzzle Inventory")]
    [SerializeField] private bool showInventory;
    [SerializeField] private Transform inventoryRoot;

    [Header("Puzzle Item Pickup")]
    [Tooltip("Delay in real-time seconds before items can be picked up after solving this puzzle.")]
    [Min(0f)]
    [SerializeField] private float itemPickupDelayAfterCompletion;

    private float itemPickupAvailableTime;

    protected PuzzleController Controller { get; private set; }
    protected TMP_Text TitleText => titleText;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    protected void EnableDevelopmentPickup()
    {
        itemPickupAvailableTime = Time.unscaledTime;
    }
#endif
    public bool IsPuzzleSolved => Controller != null && Controller.IsSolved;
    public bool IsPuzzleCompleted => Controller != null && Controller.State == PuzzleState.Completed;
    public bool IsPuzzleRewarded => Controller != null && Controller.State == PuzzleState.Rewarded;
    public bool IsItemPickupEnabled => Controller != null &&
        (Controller.State == PuzzleState.Solved || Controller.State == PuzzleState.Completed) &&
        Time.unscaledTime >= itemPickupAvailableTime;
    public bool CanClaimReward => IsItemPickupEnabled && PuzzleRewardGrantor.HasRewards(Controller.Definition) &&
        PuzzleRewardGrantor.CanGrantRewards(Controller.Definition, GameServices.Inventory);
    public event Action<PuzzlePopupBase> Hidden;

    internal void SavePickupProgress(string progressId) => Controller?.SaveTargetProgress(progressId);

    protected override void Awake()
    {
        base.Awake();
        RebuildCommonReferences();
        BindCommonButtons();
        ApplyInventoryVisibility();
    }

    public void InitializePuzzle(PuzzleController controller)
    {
        // Preserve a pending delay when the same solved puzzle is reopened.
        if (Controller != controller || !IsPuzzleSolved)
        {
            itemPickupAvailableTime = 0f;
        }

        Controller = controller;
        RefreshCommonState();
        OnPuzzleInitialized(controller);
        foreach (PuzzleItemPickup pickup in GetComponentsInChildren<PuzzleItemPickup>(true))
        {
            pickup.RestoreProgress(this, controller);
        }
    }

    protected override void OnShow()
    {
        base.OnShow();
        RefreshCommonState();
        PlaytestLog.PuzzleOpened(Controller);
    }

    protected override void OnHide()
    {
        PlaytestLog.PuzzleClosed(Controller);
        GetComponent<PuzzleItemUseController>()?.CancelUse();
        base.OnHide();
        Hidden?.Invoke(this);
    }

    protected virtual void OnPuzzleInitialized(PuzzleController controller)
    {
    }

    public virtual bool ClaimReward()
    {
        if (!IsItemPickupEnabled || !Controller.ClaimReward())
        {
            return false;
        }

        RefreshCommonState();
        return true;
    }

    public bool AcquireItem(ItemDefinition item, int quantity = 1)
    {
        InventoryManager inventory = GameServices.Inventory;
        return inventory != null && inventory.AddItem(item, quantity, Controller);
    }

    public bool CompleteFromItemPickup()
    {
        if (Controller == null || Controller.State != PuzzleState.Solved)
        {
            return false;
        }

        bool completed = Controller.CompletePuzzle();
        if (completed)
        {
            RefreshCommonState();
        }

        return completed;
    }

    public void CloseAfterItemPickup()
    {
        // Completed puzzles follow the automatic close timing on their definition.
        if (Controller != null && Controller.Definition != null && Controller.Definition.AutoClosePopupOnComplete &&
            (IsPuzzleCompleted || IsPuzzleRewarded))
        {
            return;
        }

        Close();
    }

    protected bool CompletePuzzle()
    {
        if (Controller != null && !IsPuzzleSolved)
        {
            itemPickupAvailableTime = Time.unscaledTime + Mathf.Max(0f, itemPickupDelayAfterCompletion);
        }

        if (Controller != null && Controller.SolvePuzzle())
        {
            GameServices.Audio?.Play(SoundId.BoxOpen);
            RefreshCommonState();
            return true;
        }

        return false;
    }

    protected void RefreshCommonState()
    {
        RebuildCommonReferences();

        if (titleText != null)
        {
            titleText.text = Controller != null ? Controller.DisplayName : string.Empty;
        }

        ApplyInventoryVisibility();
    }

    private void BindCommonButtons()
    {
        if (closeButton != null)
        {
            closeButton.onClick.RemoveListener(Close);
            closeButton.onClick.AddListener(Close);
        }
    }

    private void RebuildCommonReferences()
    {
        titleText = titleText != null ? titleText : FindChildComponent<TMP_Text>("TitleText");
        closeButton = closeButton != null ? closeButton : FindChildComponent<Button>("CloseButton");
        inventoryRoot = inventoryRoot != null ? inventoryRoot : FindChildTransform("InventoryRoot");
    }

    private void ApplyInventoryVisibility()
    {
        if (inventoryRoot != null)
        {
            inventoryRoot.gameObject.SetActive(showInventory);
        }
    }

    private T FindChildComponent<T>(string childName) where T : Component
    {
        Transform[] children = GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < children.Length; i++)
        {
            Transform child = children[i];
            if (child.name == childName && child.TryGetComponent(out T component))
            {
                return component;
            }
        }

        return null;
    }

    private Transform FindChildTransform(string childName)
    {
        Transform[] children = GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < children.Length; i++)
        {
            if (children[i].name == childName)
            {
                return children[i];
            }
        }

        return null;
    }
}
