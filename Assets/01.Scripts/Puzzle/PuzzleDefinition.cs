using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "ToYourMemory/Puzzle/Puzzle Definition", fileName = "PuzzleDefinition")]
public class PuzzleDefinition : ScriptableObject
{
    [Header("Identity")]
    [SerializeField] private string puzzleId;
    [SerializeField] private string displayName = "New Puzzle";

    [Header("Flow")]
    [SerializeField] private PuzzleState initialState = PuzzleState.Available;
    [SerializeField] private PuzzlePopupBase popupPrefab;
    [SerializeField] private bool consumeRequirementsOnStart;
    [Tooltip("Choose whether solving the puzzle completes it immediately or waits for an item pickup.")]
    [SerializeField] private PuzzleCompletionTiming completionTiming;
    [Tooltip("Automatically close the puzzle popup after this puzzle is completed.")]
    [SerializeField] private bool autoClosePopupOnComplete = false;
    [Tooltip("Real-time seconds to wait before automatically closing the completed puzzle popup. Zero closes immediately.")]
    [Min(0f)]
    [SerializeField] private float autoClosePopupDelay = 0f;
    [SerializeField] private bool disableControllerAfterReward = true;

    [Header("Requirements")]
    [SerializeField] private List<InventoryRequirement> startRequirements = new List<InventoryRequirement>();
    [SerializeField] private string missingRequirementsMessage = "You do not have the required item.";

    [Header("Rewards")]
    [Tooltip("Automatically grant the configured rewards when the puzzle is completed. Disable for click-to-collect rewards.")]
    [SerializeField] private bool autoGrantRewardsOnComplete = true;
    [Tooltip("When Auto Close is enabled, show acquired item popups after this puzzle popup has closed. Items and gameplay events still update immediately.")]
    [SerializeField] private bool showItemPopupAfterAutoClose = true;
    [SerializeField] private List<PuzzleReward> rewards = new List<PuzzleReward>();
    [SerializeField] private string rewardBlockedMessage = "You cannot receive the reward.";

    public string PuzzleId => string.IsNullOrWhiteSpace(puzzleId) ? name : puzzleId;
    public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? name : displayName;
    public PuzzleState InitialState => initialState;
    public PuzzlePopupBase PopupPrefab => popupPrefab;
    public bool ConsumeRequirementsOnStart => consumeRequirementsOnStart;
    public PuzzleCompletionTiming CompletionTiming => completionTiming;
    public bool AutoClosePopupOnComplete => autoClosePopupOnComplete;
    public float AutoClosePopupDelay => Mathf.Max(0f, autoClosePopupDelay);
    public bool DisableControllerAfterReward => disableControllerAfterReward;
    public IReadOnlyList<InventoryRequirement> StartRequirements => startRequirements;
    public string MissingRequirementsMessage => missingRequirementsMessage;
    public bool AutoGrantRewardsOnComplete => autoGrantRewardsOnComplete;
    public bool ShowItemPopupAfterAutoClose => autoClosePopupOnComplete && showItemPopupAfterAutoClose;
    public IReadOnlyList<PuzzleReward> Rewards => rewards;
    public string RewardBlockedMessage => rewardBlockedMessage;
}


