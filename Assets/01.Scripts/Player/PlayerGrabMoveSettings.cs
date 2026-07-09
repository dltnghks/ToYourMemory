using UnityEngine;

[CreateAssetMenu(menuName = "ToYourMemory/Player/Player Grab Move Settings", fileName = "PlayerGrabMoveSettings")]
public sealed class PlayerGrabMoveSettings : ScriptableObject
{
    [Header("Grab Move Settings")]
    [Tooltip("Seconds the grab input must be held before the player grabs a movable object.")]
    [SerializeField] private float grabInputHoldSeconds = 0.2f;
    [Tooltip("Movement speed multiplier applied to the player while holding a movable object.")]
    [SerializeField] private float grabbedMoveSpeedMultiplier = 0.5f;
    [Tooltip("Maximum movement speed applied to the grabbed object while grab movement is active.")]
    [SerializeField] private float grabMoveSpeed = 1.5f;
    [Tooltip("Seconds that a detected movable target remains valid after contact or forward probing.")]
    [SerializeField] private float contactGraceSeconds = 0.2f;
    [Tooltip("Physics layers that can be detected as movable objects.")]
    [SerializeField] private LayerMask movableLayers = ~0;
    [Tooltip("Allows Left Shift to act as a grab input even if the Input System sprint value is not set.")]
    [SerializeField] private bool useKeyboardShiftFallback = true;
    [Tooltip("When enabled, the object is only moved while a movement key is pressed. This prevents instant movement on grab.")]
    [SerializeField] private bool requireMoveInputToMove = true;
    [Tooltip("Minimum camera-relative input alignment with the player-object axis required while grabbing. Sideways input below this value is blocked.")]
    [SerializeField] private float moveAxisInputThreshold = 0.25f;
    [Tooltip("Forward sphere-cast distance used to find a movable object in front of the player.")]
    [SerializeField] private float forwardProbeDistance = 0.9f;
    [Tooltip("Radius of the forward sphere cast used to detect movable objects.")]
    [SerializeField] private float forwardProbeRadius = 0.28f;
    [Tooltip("Vertical offset from the player's base position where the grab probe starts.")]
    [SerializeField] private float forwardProbeHeight = 0.9f;
    [Tooltip("Horizontal cone angle used when selecting a nearby movable object if the direct forward sphere cast misses. Objects behind the player are rejected.")]
    [SerializeField] private float forwardProbeAngle = 120f;

    [Header("Debug")]
    [Tooltip("Draws grab probe and target gizmos in the Scene view.")]
    [SerializeField] private bool drawDebugGizmos = true;
    [Tooltip("Temporarily tints the detected movable target for debugging.")]
    [SerializeField] private bool tintContactTarget;
    [Tooltip("Logs grab state changes and block reasons to the console.")]
    [SerializeField] private bool logGrabEvents = true;
    [Tooltip("Radius of debug gizmos drawn around the contacted movable object.")]
    [SerializeField] private float gizmoRadius = 0.35f;
    [Tooltip("Gizmo color for a detected but not actively moved movable target.")]
    [SerializeField] private Color contactGizmoColor = Color.yellow;
    [Tooltip("Gizmo color for an actively pushed target.")]
    [SerializeField] private Color movingGizmoColor = Color.green;
    [Tooltip("Renderer tint color for a detected movable target when debug tinting is enabled.")]
    [SerializeField] private Color contactTintColor = new Color(1f, 0.8f, 0.1f, 1f);
    [Tooltip("Renderer tint color for an actively pushed target when debug tinting is enabled.")]
    [SerializeField] private Color movingTintColor = new Color(0.1f, 1f, 0.3f, 1f);

    public float GrabInputHoldSeconds => grabInputHoldSeconds;
    public float GrabbedMoveSpeedMultiplier => grabbedMoveSpeedMultiplier;
    public float GrabMoveSpeed => grabMoveSpeed;
    public float ContactGraceSeconds => contactGraceSeconds;
    public LayerMask MovableLayers => movableLayers;
    public bool UseKeyboardShiftFallback => useKeyboardShiftFallback;
    public bool RequireMoveInputToMove => requireMoveInputToMove;
    public float MoveAxisInputThreshold => moveAxisInputThreshold;
    public float ForwardProbeDistance => forwardProbeDistance;
    public float ForwardProbeRadius => forwardProbeRadius;
    public float ForwardProbeHeight => forwardProbeHeight;
    public float ForwardProbeAngle => forwardProbeAngle;
    public bool DrawDebugGizmos => drawDebugGizmos;
    public bool TintContactTarget => tintContactTarget;
    public bool LogGrabEvents => logGrabEvents;
    public float GizmoRadius => gizmoRadius;
    public Color ContactGizmoColor => contactGizmoColor;
    public Color MovingGizmoColor => movingGizmoColor;
    public Color ContactTintColor => contactTintColor;
    public Color MovingTintColor => movingTintColor;
}
