using UnityEngine;

[CreateAssetMenu(menuName = "ToYourMemory/Interaction/Player Character Interaction Settings", fileName = "PlayerCharacterInteractionSettings")]
public sealed class PlayerCharacterInteractionSettings : ScriptableObject
{
    [Header("Detection")]
    [Tooltip("Maximum distance, in world units, that Lolo can interact with an object in front of the character.")]
    [SerializeField] private float interactionRange = 2.5f;
    [Tooltip("Vertical offset from the player's base position where the forward interaction cast starts.")]
    [SerializeField] private float detectionHeight = 0.9f;
    [Tooltip("Radius of the forward sphere cast. Higher values make interaction aiming more forgiving.")]
    [SerializeField] private float castRadius = 0.28f;
    [Tooltip("Physics layers that can be detected as player-character interactable targets.")]
    [SerializeField] private LayerMask interactableLayers = ~0;
    [Tooltip("When enabled, player-character interaction only runs while GameManager is in the Playing state.")]
    [SerializeField] private bool requirePlayingState = true;

    [Header("Debug")]
    [Tooltip("Draws the forward interaction cast in the Scene view when the player object is selected.")]
    [SerializeField] private bool drawDebugGizmos = true;

    [Header("Input")]
    [Tooltip("When enabled, this controller reads mouse click input by itself. Leave disabled when input is routed by another controller.")]
    [SerializeField] private bool processInputInternally;

    public float InteractionRange => interactionRange;
    public float DetectionHeight => detectionHeight;
    public float CastRadius => castRadius;
    public LayerMask InteractableLayers => interactableLayers;
    public bool RequirePlayingState => requirePlayingState;
    public bool DrawDebugGizmos => drawDebugGizmos;
    public bool ProcessInputInternally => processInputInternally;
}
