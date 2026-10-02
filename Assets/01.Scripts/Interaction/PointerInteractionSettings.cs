using UnityEngine;

[CreateAssetMenu(menuName = "ToYourMemory/Interaction/Pointer Interaction Settings", fileName = "PointerInteractionSettings")]
public sealed class PointerInteractionSettings : ScriptableObject
{
    [Header("Detection")]
    [Tooltip("Maximum world distance for mouse raycast interaction.")]
    [SerializeField] private float maxDistance = 100f;
    [Tooltip("Physics layers that can be detected by mouse raycast interaction.")]
    [SerializeField] private LayerMask interactableLayers = ~0;
    [Tooltip("When enabled, mouse interaction only runs while GameManager is in the Playing state.")]
    [SerializeField] private bool requirePlayingState = true;
    [Tooltip("Prevents world interaction when the pointer is over Unity UI.")]
    [SerializeField] private bool ignoreWhenPointerOverUi = true;
    [Tooltip("Maximum distance, in world units, from Lolo to the interaction point for both clicking and nearby highlights.")]
    [Min(0f)]
    [SerializeField] private float playerInteractionRange = 2.5f;

    [Header("Feedback")]
    [Tooltip("Draws the latest mouse hit point in the Scene view when the controller object is selected.")]
    [SerializeField] private bool drawDebugGizmos = true;
    [Tooltip("Highlights available interactions inside Player Interaction Range, regardless of mouse position.")]
    [SerializeField] private bool enableNearbyHighlights = true;
    [Tooltip("Keeps the hover prompt and cursor for distant targets so clicking can show the too-far message. Does not highlight distant targets.")]
    [SerializeField] private bool showOutOfRangeTarget = true;
    [Tooltip("Message published when the player clicks a mouse interactable that Lolo is too far away from.")]
    [SerializeField] private string tooFarMessage = "\uC870\uAE08 \uB354 \uAC00\uAE4C\uC774 \uB2E4\uAC00\uAC00\uC57C \uD560 \uAC83 \uAC19\uC544.";

    public float MaxDistance => maxDistance;
    public LayerMask InteractableLayers => interactableLayers;
    public bool RequirePlayingState => requirePlayingState;
    public bool IgnoreWhenPointerOverUi => ignoreWhenPointerOverUi;
    public float PlayerInteractionRange => Mathf.Max(0f, playerInteractionRange);
    public bool EnableNearbyHighlights => enableNearbyHighlights;
    public bool DrawDebugGizmos => drawDebugGizmos;
    public bool ShowOutOfRangeTarget => showOutOfRangeTarget;
    public string TooFarMessage => tooFarMessage;
}
