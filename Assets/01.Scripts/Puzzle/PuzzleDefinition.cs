using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "ToYourMemory/Puzzle/Puzzle Definition", fileName = "PuzzleDefinition")]
public sealed class PuzzleDefinition : ScriptableObject
{
    [Header("Identity")]
    [SerializeField] private string puzzleId;
    [SerializeField] private string displayName = "New Puzzle";
    [SerializeField] private LocalizedText localizedDisplayName;

    [Header("Flow")]
    [SerializeField] private PuzzleState initialState = PuzzleState.Available;
    [SerializeField] private PuzzlePopupBase popupPrefab;
    [SerializeField] private bool consumeRequirementsOnStart;
    [SerializeField] private bool disableControllerAfterReward = true;
    [SerializeField] private EventSequenceAsset completionSequence;
    [SerializeField] private List<PuzzleStateTransitionDefinition> stateTransitions = new List<PuzzleStateTransitionDefinition>();

    [Header("Requirements")]
    [SerializeField] private List<InventoryRequirement> startRequirements = new List<InventoryRequirement>();
    [SerializeField] private string missingRequirementsMessage = "You do not have the required item.";
    [SerializeField] private LocalizedText localizedMissingRequirementsMessage = new LocalizedText("puzzle.requirements.missing", "You do not have the required item.");

    [Header("Rewards")]
    [SerializeField] private List<PuzzleReward> rewards = new List<PuzzleReward>();
    [SerializeField] private string rewardBlockedMessage = "You cannot receive the reward.";
    [SerializeField] private LocalizedText localizedRewardBlockedMessage = new LocalizedText("puzzle.reward.blocked", "You cannot receive the reward.");

    public string PuzzleId => string.IsNullOrWhiteSpace(puzzleId) ? name : puzzleId;
    public string DisplayName => LocalizationManager.ResolveText(DisplayNameText, string.IsNullOrWhiteSpace(displayName) ? name : displayName);
    public LocalizedText DisplayNameText => localizedDisplayName.IsEmpty
        ? new LocalizedText(GetDefaultKey("name"), string.IsNullOrWhiteSpace(displayName) ? name : displayName)
        : localizedDisplayName;
    public PuzzleState InitialState => initialState;
    public PuzzlePopupBase PopupPrefab => popupPrefab;
    public bool ConsumeRequirementsOnStart => consumeRequirementsOnStart;
    public bool DisableControllerAfterReward => disableControllerAfterReward;
    public EventSequenceAsset CompletionSequence => completionSequence;
    public IReadOnlyList<PuzzleStateTransitionDefinition> StateTransitions => stateTransitions;

    public EventSequenceAsset FindTransitionSequence(PuzzleState fromState, PuzzleState toState)
    {
        PuzzleStateTransitionDefinition transition = stateTransitions.Find(item => item != null && item.FromState == fromState && item.ToState == toState);
        return transition != null ? transition.Sequence : null;
    }
    public IReadOnlyList<InventoryRequirement> StartRequirements => startRequirements;
    public LocalizedText MissingRequirementsMessage => localizedMissingRequirementsMessage.IsEmpty
        ? new LocalizedText("puzzle.requirements.missing", missingRequirementsMessage)
        : localizedMissingRequirementsMessage;
    public IReadOnlyList<PuzzleReward> Rewards => rewards;
    public LocalizedText RewardBlockedMessage => localizedRewardBlockedMessage.IsEmpty
        ? new LocalizedText("puzzle.reward.blocked", rewardBlockedMessage)
        : localizedRewardBlockedMessage;

    private string GetDefaultKey(string suffix)
    {
        return $"puzzle.{PuzzleId}.{suffix}";
    }
}


