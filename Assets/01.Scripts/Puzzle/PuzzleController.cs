using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public class PuzzleController : MonoBehaviour
{
    [SerializeField] private PuzzleDefinition definition;
    [SerializeField] private PuzzlePopupBase popupPrefabOverride;
    [SerializeField] private PuzzleState state = PuzzleState.Available;

    private PuzzlePopupBase activePopup;
    private GameState stateBeforePuzzle = GameState.Playing;
    private bool hasStateBeforePuzzle;

    public PuzzleDefinition Definition => definition;
    public PuzzleState State => state;
    public string PuzzleId => definition != null ? definition.PuzzleId : name;
    public string DisplayName => definition != null ? definition.DisplayName : name;

    protected virtual void Awake()
    {
        if (definition != null)
        {
            state = definition.InitialState;
        }
    }

    public bool CanOpenPuzzle(GameObject actor)
    {
        if (!isActiveAndEnabled || state == PuzzleState.Locked || state == PuzzleState.Rewarded)
        {
            return false;
        }

        return state != PuzzleState.Available || HasStartRequirements();
    }

    public bool OpenPuzzle(GameObject actor)
    {
        if (!CanOpenPuzzle(actor))
        {
            PublishBlocked(MissingRequirementsMessage);
            return false;
        }

        if (state == PuzzleState.Available)
        {
            if (!ConsumeStartRequirements())
            {
                PublishBlocked(MissingRequirementsMessage);
                return false;
            }

            SetPuzzleState(PuzzleState.InProgress);
            EventBus.Publish(new PuzzleStartedEvent(this, PuzzleId));
        }

        UIManager uiManager = GameServices.UI;
        if (uiManager == null || uiManager.PopupRoot == null)
        {
            Debug.LogError("UIManager or popup root is missing.", this);
            RestoreGameStateIfNeeded();
            return false;
        }

        EnterPuzzleState();

        activePopup = EnsurePopup(uiManager.PopupRoot);
        activePopup.InitializePuzzle(this);
        uiManager.OpenPopup(activePopup);
        return true;
    }

    public bool CompletePuzzle()
    {
        if (state == PuzzleState.Rewarded)
        {
            return false;
        }

        if (state != PuzzleState.Completed)
        {
            SetPuzzleState(PuzzleState.Completed);
            EventBus.Publish(new PuzzleCompletedEvent(this, PuzzleId));
        }

        return true;
    }

    public bool ClaimReward()
    {
        if (state != PuzzleState.Completed)
        {
            return false;
        }

        if (!CanGrantRewards())
        {
            PublishBlocked(RewardBlockedMessage);
            return false;
        }

        GrantRewards();
        SetPuzzleState(PuzzleState.Rewarded);
        EventBus.Publish(new PuzzleRewardedEvent(this, PuzzleId));

        if (definition != null && definition.DisableControllerAfterReward)
        {
            enabled = false;
        }

        if (activePopup != null)
        {
            activePopup.Close();
        }
        else
        {
            RestoreGameStateIfNeeded();
        }

        return true;
    }

    public void SetAvailable()
    {
        if (state == PuzzleState.Locked)
        {
            SetPuzzleState(PuzzleState.Available);
        }
    }

    public void SetLocked()
    {
        if (state != PuzzleState.Rewarded)
        {
            SetPuzzleState(PuzzleState.Locked);
        }
    }

    public void NotifyPopupHidden(PuzzlePopupBase popup)
    {
        if (activePopup != popup)
        {
            return;
        }

        activePopup = null;
        if (state == PuzzleState.InProgress)
        {
            SetPuzzleState(PuzzleState.Available);
        }

        RestoreGameStateIfNeeded();
    }

    protected virtual void SetPuzzleState(PuzzleState nextState)
    {
        state = nextState;
    }

    private bool HasStartRequirements()
    {
        IReadOnlyList<InventoryRequirement> requirements = definition != null ? definition.StartRequirements : null;
        if (requirements == null || requirements.Count == 0)
        {
            return true;
        }

        InventoryManager inventory = GameServices.Inventory;
        return inventory != null && inventory.HasRequirements(requirements);
    }

    private bool ConsumeStartRequirements()
    {
        if (definition == null || !definition.ConsumeRequirementsOnStart)
        {
            return true;
        }

        InventoryManager inventory = GameServices.Inventory;
        return inventory != null && inventory.TryConsumeRequirements(definition.StartRequirements);
    }

    private bool CanGrantRewards()
    {
        IReadOnlyList<PuzzleReward> rewards = definition != null ? definition.Rewards : null;
        if (rewards == null || rewards.Count == 0)
        {
            return true;
        }

        InventoryManager inventory = GameServices.Inventory;
        if (inventory == null)
        {
            return false;
        }

        Dictionary<ItemDefinition, int> totals = new Dictionary<ItemDefinition, int>();
        for (int i = 0; i < rewards.Count; i++)
        {
            PuzzleReward reward = rewards[i];
            if (reward == null || reward.Item == null)
            {
                continue;
            }

            totals.TryGetValue(reward.Item, out int current);
            totals[reward.Item] = current + reward.Quantity;
        }

        foreach (KeyValuePair<ItemDefinition, int> pair in totals)
        {
            if (!inventory.CanAddItem(pair.Key, pair.Value))
            {
                return false;
            }
        }

        return true;
    }

    private void GrantRewards()
    {
        IReadOnlyList<PuzzleReward> rewards = definition != null ? definition.Rewards : null;
        if (rewards == null || rewards.Count == 0)
        {
            return;
        }

        InventoryManager inventory = GameServices.Inventory;
        if (inventory == null)
        {
            return;
        }

        for (int i = 0; i < rewards.Count; i++)
        {
            PuzzleReward reward = rewards[i];
            if (reward != null && reward.Item != null)
            {
                inventory.AddItem(reward.Item, reward.Quantity);
            }
        }
    }

    private void EnterPuzzleState()
    {
        GameManager gameManager = GameServices.Manager;
        if (gameManager == null)
        {
            return;
        }

        if (!hasStateBeforePuzzle)
        {
            stateBeforePuzzle = gameManager.CurrentState;
            hasStateBeforePuzzle = true;
        }

        gameManager.SetState(GameState.Puzzle);
    }

    private void RestoreGameStateIfNeeded()
    {
        if (!hasStateBeforePuzzle)
        {
            return;
        }

        GameManager gameManager = GameServices.Manager;
        if (gameManager != null && gameManager.CurrentState == GameState.Puzzle)
        {
            gameManager.SetState(stateBeforePuzzle == GameState.Puzzle ? GameState.Playing : stateBeforePuzzle);
        }

        hasStateBeforePuzzle = false;
        stateBeforePuzzle = GameState.Playing;
    }

    private PuzzlePopupBase ResolvePopupPrefab()
    {
        if (popupPrefabOverride != null)
        {
            return popupPrefabOverride;
        }

        return definition != null ? definition.PopupPrefab : null;
    }

    private PuzzlePopupBase EnsurePopup(RectTransform parent)
    {
        if (activePopup != null)
        {
            return activePopup;
        }

        PuzzlePopupBase prefab = ResolvePopupPrefab();
        if (prefab == null)
        {
            return SimplePuzzlePopup.Create(parent);
        }

        PuzzlePopupBase popup = Instantiate(prefab, parent);
        popup.name = prefab.name;
        return popup;
    }

    private void PublishBlocked(LocalizedText message)
    {
        EventBus.Publish(new InteractionBlockedEvent(message));
    }

    private LocalizedText MissingRequirementsMessage => definition != null
        ? definition.MissingRequirementsMessage
        : new LocalizedText("puzzle.requirements.missing", "You do not have the required item.");

    private LocalizedText RewardBlockedMessage => definition != null
        ? definition.RewardBlockedMessage
        : new LocalizedText("puzzle.reward.blocked", "You cannot receive the reward.");
}
