using UnityEngine;

[CreateAssetMenu(fileName = "PlayerMovementProfile", menuName = "ToYourMemory/Player/Movement Profile")]
public sealed class PlayerMovementProfile : ScriptableObject
{
    [Header("Movement")]
    [SerializeField] private float moveSpeed = 0.5f;
    [SerializeField] private float speedChangeRate = 10.0f;
    [SerializeField] private float rotationSmoothTime = 0.12f;

    [Header("Jump")]
    [SerializeField] private float jumpHeight = 0.2f;
    [SerializeField] private float gravity = -15.0f;
    [SerializeField] private float jumpTimeout = 0.3f;
    [SerializeField] private float fallTimeout = 0.15f;
    [SerializeField] private float terminalVelocity = 53.0f;

    [Header("Jump Assistance")]
    [SerializeField] private float coyoteTime = 0.1f;
    [SerializeField] private float jumpBufferTime = 0.1f;

    [Header("Grounded")]
    [SerializeField] private float groundedOffset = -0.14f;
    [SerializeField] private float groundedRadius = 0.28f;
    [SerializeField] private LayerMask groundLayers = 1;
    [Tooltip("Maximum climbable step height in world meters for the shared movement motor.")]
    [SerializeField, Min(0f)] private float maxStepHeight = 0.06f;
    [Tooltip("Foot support radius as a fraction of the smaller of Grounded Radius and the character capsule radius.")]
    [SerializeField, Range(0.1f, 1f)] private float footSupportRadiusRatio = 0.55f;

    [Header("Slope Sliding")]
    [SerializeField, Min(0f)] private float slideGravityMultiplier = 1f;
    [SerializeField, Min(0.01f)] private float maxSlideSpeed = 2f;

    public float MoveSpeed => moveSpeed;
    public float SpeedChangeRate => speedChangeRate;
    public float RotationSmoothTime => rotationSmoothTime;
    public float JumpHeight => jumpHeight;
    public float Gravity => gravity;
    public float JumpTimeout => jumpTimeout;
    public float FallTimeout => fallTimeout;
    public float TerminalVelocity => terminalVelocity;
    public float CoyoteTime => coyoteTime;
    public float JumpBufferTime => jumpBufferTime;
    public float GroundedOffset => groundedOffset;
    public float GroundedRadius => groundedRadius;
    public LayerMask GroundLayers => groundLayers;
    public float MaxStepHeight => maxStepHeight;
    public float FootSupportRadiusRatio => footSupportRadiusRatio;
    public float SlideGravityMultiplier => slideGravityMultiplier;
    public float MaxSlideSpeed => maxSlideSpeed;
}
