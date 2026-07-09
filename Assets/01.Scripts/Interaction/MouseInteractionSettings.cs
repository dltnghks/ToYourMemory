using UnityEngine;

[CreateAssetMenu(menuName = "ToYourMemory/Interaction/Mouse Interaction Settings", fileName = "MouseInteractionSettings")]
public sealed class MouseInteractionSettings : ScriptableObject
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
    [Tooltip("Maximum distance, in world units, between Lolo and the target object required to execute mouse interaction.")]
    [SerializeField] private float playerInteractionRange = 2.5f;

    [Header("Feedback")]
    [Tooltip("Draws the latest mouse hit point in the Scene view when the controller object is selected.")]
    [SerializeField] private bool drawDebugGizmos = true;
    [Tooltip("When enabled, a mouse-hovered interactable can still be highlighted and shown even when Lolo is too far to use it.")]
    [SerializeField] private bool showOutOfRangeTarget = true;
    [Tooltip("Shows the too-far message when the mouse hovers an interactable that Lolo is too far away from.")]
    [SerializeField] private bool showTooFarMessageOnHover = true;
    [Tooltip("Minimum seconds between repeated too-far hover messages for the same target.")]
    [SerializeField] private float tooFarMessageCooldown = 1.25f;
    [Tooltip("Message published when the player clicks a mouse interactable that Lolo is too far away from.")]
    [SerializeField] private string tooFarMessage = "\uC870\uAE08 \uB354 \uAC00\uAE4C\uC774 \uB2E4\uAC00\uAC00\uC57C \uD560 \uAC83 \uAC19\uC544.";

    public float MaxDistance => maxDistance;
    public LayerMask InteractableLayers => interactableLayers;
    public bool RequirePlayingState => requirePlayingState;
    public bool IgnoreWhenPointerOverUi => ignoreWhenPointerOverUi;
    public float PlayerInteractionRange => playerInteractionRange;
    public bool DrawDebugGizmos => drawDebugGizmos;
    public bool ShowOutOfRangeTarget => showOutOfRangeTarget;
    public bool ShowTooFarMessageOnHover => showTooFarMessageOnHover;
    public float TooFarMessageCooldown => tooFarMessageCooldown;
    public string TooFarMessage => tooFarMessage;
}
