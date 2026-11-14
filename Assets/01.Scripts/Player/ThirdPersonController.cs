using UnityEngine;
#if ENABLE_INPUT_SYSTEM 
using UnityEngine.InputSystem;
#endif

namespace StarterAssets
{
    [RequireComponent(typeof(CharacterController))]
    [RequireComponent(typeof(PlayerStateController))]
    [RequireComponent(typeof(StarterAssetsInputs))]
#if ENABLE_INPUT_SYSTEM 
    [RequireComponent(typeof(PlayerInput))]
#endif
    public class ThirdPersonController : MonoBehaviour
    {
        [Header("Movement")]
        [SerializeField] private PlayerMovementProfile movementProfile;
        [SerializeField] private SoundId landingSoundId = SoundId.PlayerLand;
        [UnityEngine.Serialization.FormerlySerializedAs("FootstepAudioVolume")]
        [SerializeField, Range(0f, 1f)] private float landingVolume = 1f;

        public bool Grounded = true;
        public bool IsJumping { get; private set; }
        public bool IsSliding { get; private set; }
        public Vector3 SlideVelocity => Motor != null ? Motor.SlideVelocity : Vector3.zero;
        public MovementMotor Motor { get; private set; }
        public Vector3 Velocity { get; private set; }
        public float RequestedMoveSpeed { get; private set; }
        public float InputMagnitude { get; private set; }
        public bool IsMovementBlocked => IsMovementInputBlocked();
        public float SpeedMultiplier { get; private set; } = 1f;
        public bool LockMoveRotation { get; private set; }
        public PlayerMovementProfile MovementProfile => movementProfile;
        public float CurrentMoveSpeed => ResolvedMoveSpeed * SpeedMultiplier;
        public float CurrentJumpHeight => ResolvedJumpHeight;
        public float CurrentGravity => ResolvedGravity;
        public float SpeedChangeRate => ResolvedSpeedChangeRate;
        public float FallTimeout => movementProfile != null ? movementProfile.FallTimeout : 0.15f;
        public PlayerMoveState CurrentMoveState => stateController != null ? stateController.CurrentState : PlayerMoveState.Idle;

        private bool hasMoveAxisConstraint;
        private bool hasGrabMovementConstraint;
        private Vector3 moveAxisConstraint;
        private float moveAxisInputThreshold;
        private ThirdPersonCameraController thirdPersonCameraController;
        private PlayerMovementPresentation movementPresentation;
        private bool hasMovementReference;
        private float movementReferenceYaw;
        private float _speed;
        private float _targetRotation;
        private float _rotationVelocity;
        private float _jumpTimeoutDelta;
        private float _jumpBufferDelta;
        private float _coyoteTimeDelta;
        private CharacterController _controller;
        private StarterAssetsInputs _input;
        private PlayerStateController stateController;
        private GameObject _mainCamera;
        private bool usesAnimationLanding;

        private float ResolvedMoveSpeed => movementProfile != null ? movementProfile.MoveSpeed : 5f;
        private float ResolvedSpeedChangeRate => movementProfile != null ? movementProfile.SpeedChangeRate : 10f;
        private float ResolvedRotationSmoothTime => movementProfile != null ? movementProfile.RotationSmoothTime : 0.12f;
        private float ResolvedJumpHeight => movementProfile != null ? movementProfile.JumpHeight : 2.5f;
        private float ResolvedGravity => movementProfile != null ? movementProfile.Gravity : -15f;
        private float ResolvedJumpTimeout => movementProfile != null ? movementProfile.JumpTimeout : 0.5f;
        private float ResolvedCoyoteTime => movementProfile != null ? movementProfile.CoyoteTime : 0f;
        private float ResolvedJumpBufferTime => movementProfile != null ? movementProfile.JumpBufferTime : 0f;
        private float ResolvedTerminalVelocity => movementProfile != null ? movementProfile.TerminalVelocity : 53f;
        private LayerMask ResolvedGroundLayers => movementProfile != null ? movementProfile.GroundLayers : 1;
        private float ResolvedFootSupportRadiusRatio => movementProfile != null ? Mathf.Clamp(movementProfile.FootSupportRadiusRatio, 0.1f, 1f) : 0.55f;
        private float ResolvedSlideGravityMultiplier => movementProfile != null ? Mathf.Max(0f, movementProfile.SlideGravityMultiplier) : 1f;
        private float ResolvedMaxSlideSpeed => movementProfile != null ? Mathf.Max(0.01f, movementProfile.MaxSlideSpeed) : 2f;

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            _input = GetComponent<StarterAssetsInputs>();
            stateController = GetComponent<PlayerStateController>();
            thirdPersonCameraController = GetComponent<ThirdPersonCameraController>();
            usesAnimationLanding = GetComponent<StarterAssetsAnimationController>() != null;
            Motor = GetComponent<MovementMotor>();
            if (Motor == null)
            {
                Motor = gameObject.AddComponent<MovementMotor>();
            }
            Motor.InitializeCharacter(_controller);
            ConfigureMotor();
            Motor.SetSuspended(!isActiveAndEnabled);
            // Rigidbody interpolation now presents both player and prop consistently.
            movementPresentation = GetComponent<PlayerMovementPresentation>();
            if (movementPresentation != null)
            {
                movementPresentation.ResetPresentation();
                movementPresentation.enabled = false;
            }
            _mainCamera = GameObject.FindGameObjectWithTag("MainCamera");
        }

        private void ConfigureMotor()
        {
            if (Motor == null)
            {
                return;
            }
            Motor.Gravity = ResolvedGravity;
            Motor.TerminalVelocity = ResolvedTerminalVelocity;
            Motor.GroundLayers = ResolvedGroundLayers;
            Motor.FootSupportRadius = GetFootSupportRadius();
            Motor.SlideGravityMultiplier = ResolvedSlideGravityMultiplier;
            Motor.MaxSlideSpeed = ResolvedMaxSlideSpeed;
            Motor.MaxStepHeight = movementProfile != null ? movementProfile.MaxStepHeight : 0.06f;
        }

        private void OnEnable()
        {
            Motor?.BeginControl();
            Motor?.SetSuspended(false);
        }

        private void Start()
        {
            _jumpTimeoutDelta = ResolvedJumpTimeout;
        }

        private void Update()
        {
            // Pausing can stop physics ticks while input callbacks still arrive.
            if (Time.timeScale <= 0f || IsMovementInputBlocked() || hasGrabMovementConstraint)
            {
                _input.ClearJumpInput();
                _jumpBufferDelta = 0f;
            }
        }

        private void FixedUpdate()
        {
            if (Motor == null || Motor.Suspended)
            {
                return;
            }
            float deltaTime = Time.fixedDeltaTime;
            bool wasGrounded = Grounded;
            float previousFallSpeed = Motor.VerticalVelocity;
            Motor.RefreshGround();
            Grounded = Motor.Grounded;
            UpdateJumpAssistance(deltaTime);
            UpdateJumpCooldown(deltaTime);
            TryStartJump(IsMovementInputBlocked());
            Vector3 horizontalVelocity = CalculateHorizontalMovement(deltaTime, out bool hasMoveInput);
            Motor.Step(horizontalVelocity, deltaTime);
            Grounded = Motor.Grounded;
            IsJumping = Motor.IsJumping;
            IsSliding = Motor.IsSliding;
            Velocity = Motor.Velocity;
            if (!usesAnimationLanding && !wasGrounded && Grounded && previousFallSpeed < -0.5f &&
                (GameServices.Manager == null || GameServices.Manager.CurrentState == GameState.Playing))
            {
                PlayLandingSound();
            }
            stateController?.SetBaseState(Grounded, hasMoveInput);
        }

        private float GetFootSupportRadius()
        {
            CharacterController controller = _controller != null ? _controller : GetComponent<CharacterController>();
            float radius = movementProfile != null
                ? Mathf.Min(controller.radius, Mathf.Max(0.01f, movementProfile.GroundedRadius))
                : controller.radius;
            Vector3 scale = transform.lossyScale;
            return radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z)) * ResolvedFootSupportRadiusRatio;
        }

        private void GetGroundProbe(out Vector3 origin, out float distance)
        {
            CharacterController controller = _controller != null ? _controller : GetComponent<CharacterController>();
            Bounds bounds = Motor != null ? Motor.Bounds : controller.bounds;
            float lift = 0.03f;
            origin = new Vector3(bounds.center.x, bounds.min.y + lift, bounds.center.z);
            distance = lift + (Motor != null ? Motor.SkinWidth : controller.skinWidth) + 0.015f;
        }

        private void OnDisable()
        {
            hasMovementReference = false;
            _jumpBufferDelta = 0f;
            _coyoteTimeDelta = 0f;
            _speed = 0f;
            _input?.ClearJumpInput();
            Velocity = Vector3.zero;
            IsJumping = false;
            IsSliding = false;
            Motor?.SetSuspended(true);
            movementPresentation?.ResetPresentation();
        }

        private Vector3 CalculateHorizontalMovement(float deltaTime, out bool hasMoveInput)
        {
            // SHIFT is reserved for grab-move interactions in ToYourMemory, so base locomotion uses MoveSpeed.
            float targetSpeed = ResolvedMoveSpeed * Mathf.Max(0f, SpeedMultiplier);
            bool movementInputBlocked = IsMovementInputBlocked();
            Vector2 moveInput = movementInputBlocked ? Vector2.zero : _input.move;
            Vector3 inputDirection = GetWorldMoveInputDirection();
            hasMoveInput = inputDirection.sqrMagnitude > 0.0001f;
            float inputMagnitude = _input.analogMovement ? moveInput.magnitude : 1f;
            float targetRotation = _targetRotation;

            if (movementInputBlocked)
            {
                _speed = 0.0f;
                RequestedMoveSpeed = 0f;
                InputMagnitude = 0f;

                hasMoveInput = false;
                return Vector3.zero;
            }

            // note: Vector2's != operator uses approximation so is not floating point error prone, and is cheaper than magnitude
            // if there is a move input rotate player when the player is moving
            if (hasMoveInput)
            {
                targetRotation = Mathf.Atan2(inputDirection.x, inputDirection.z) * Mathf.Rad2Deg;

                if (!LockMoveRotation)
                {
                    _targetRotation = targetRotation;
                    float rotation = Mathf.SmoothDampAngle(Motor.Rotation.eulerAngles.y, _targetRotation, ref _rotationVelocity,
                        ResolvedRotationSmoothTime, Mathf.Infinity, deltaTime);

                    // Face the shared direction without using collision-adjusted camera rotation.
                    Motor.SetRotation(Quaternion.Euler(0.0f, rotation, 0.0f));
                }
            }

            Vector3 targetDirection = Quaternion.Euler(0.0f, targetRotation, 0.0f) * Vector3.forward;
            if (!hasMoveInput)
            {
                targetSpeed = 0.0f;
            }
            else if (hasMoveAxisConstraint)
            {
                targetDirection = ConstrainDirectionToGrabAxis(targetDirection, out float axisInputAmount);
                if (axisInputAmount <= moveAxisInputThreshold)
                {
                    targetSpeed = 0.0f;
                    inputMagnitude = 0.0f;
                }
                else
                {
                    inputMagnitude *= axisInputAmount;
                }
            }

            UpdateDesiredSpeed(targetSpeed * inputMagnitude, deltaTime);

            RequestedMoveSpeed = targetSpeed;
            InputMagnitude = inputMagnitude;

            return targetDirection.normalized * _speed;
        }

        private void UpdateDesiredSpeed(float targetSpeed, float deltaTime)
        {
            // Collisions constrain displacement, not the player's intended acceleration.
            // Keep immediate stopping when input is released.
            _speed = targetSpeed <= 0.0001f ? 0f :
                Mathf.Lerp(_speed, targetSpeed, 1f - Mathf.Exp(-ResolvedSpeedChangeRate * deltaTime));
        }

        public void ResetVerticalVelocity()
        {
            _jumpBufferDelta = 0f;
            _coyoteTimeDelta = 0f;
            _speed = 0f;
            _input?.ClearJumpInput();
            Velocity = Vector3.zero;
            IsJumping = false;
            IsSliding = false;
            hasMovementReference = false;
            if (Motor != null)
            {
                Motor.ResetMotion();
                Motor.RefreshGround();
                Grounded = Motor.Grounded;
            }
            movementPresentation?.ResetPresentation();
        }

        public Vector3 GetWorldMoveInputDirection()
        {
            if (_input == null || IsMovementInputBlocked())
            {
                hasMovementReference = false;
                return Vector3.zero;
            }

            Vector2 moveInput = _input.move;
            float yaw = GetMovementReferenceYaw();
            if (moveInput.sqrMagnitude <= 0.0001f)
            {
                return Vector3.zero;
            }

            Vector3 inputDirection = new Vector3(moveInput.x, 0f, moveInput.y).normalized;
            return Quaternion.Euler(0f, yaw, 0f) * inputDirection;
        }

        public float GetMovementReferenceYaw()
        {
            bool usesRearCamera = thirdPersonCameraController != null &&
                thirdPersonCameraController.isActiveAndEnabled && thirdPersonCameraController.IsInitialized;
            float sourceYaw = usesRearCamera
                ? thirdPersonCameraController.MovementReferenceYaw
                : (_mainCamera != null ? _mainCamera.transform.eulerAngles.y : transform.eulerAngles.y);
            if (!usesRearCamera)
            {
                hasMovementReference = false;
                return sourceYaw;
            }

            Vector2 moveInput = _input != null && !IsMovementInputBlocked() ? _input.move : Vector2.zero;
            if (moveInput.sqrMagnitude <= 0.0001f && !LockMoveRotation)
            {
                hasMovementReference = false;
                return sourceYaw;
            }

            if (!hasMovementReference || !LockMoveRotation)
            {
                // Follow mouse look during locomotion; grabbing keeps its original input frame.
                movementReferenceYaw = sourceYaw;
                hasMovementReference = true;
            }

            return movementReferenceYaw;
        }

        public void SetMovementProfile(PlayerMovementProfile profile)
        {
            movementProfile = profile;
            ConfigureMotor();
        }

        public void ApplyGrabMovementConstraint(float speedMultiplier, Vector3 axis, float inputThreshold)
        {
            hasGrabMovementConstraint = true;
            _jumpBufferDelta = 0f;
            _input?.ClearJumpInput();
            SpeedMultiplier = Mathf.Max(0.0f, speedMultiplier);
            LockMoveRotation = true;
            SetMoveAxisConstraint(axis, inputThreshold);
        }

        public void ClearGrabMovementConstraint()
        {
            if (hasGrabMovementConstraint)
            {
                _jumpBufferDelta = 0f;
                _input?.ClearJumpInput();
            }
            hasGrabMovementConstraint = false;
            SpeedMultiplier = 1.0f;
            LockMoveRotation = false;
            ClearMoveAxisConstraint();
        }

        private void SetMoveAxisConstraint(Vector3 axis, float inputThreshold)
        {
            axis.y = 0.0f;
            if (axis.sqrMagnitude <= 0.0001f)
            {
                ClearMoveAxisConstraint();
                return;
            }

            moveAxisConstraint = axis.normalized;
            moveAxisInputThreshold = Mathf.Clamp01(inputThreshold);
            hasMoveAxisConstraint = true;
        }

        private void ClearMoveAxisConstraint()
        {
            moveAxisConstraint = Vector3.zero;
            moveAxisInputThreshold = 0.0f;
            hasMoveAxisConstraint = false;
        }

        public void FaceDirectionImmediate(Vector3 direction)
        {
            direction.y = 0.0f;
            if (direction.sqrMagnitude <= 0.0001f)
            {
                return;
            }

            // Preserve the input frame before a grab turns the player toward its target.
            movementReferenceYaw = GetMovementReferenceYaw();
            hasMovementReference = true;
            _targetRotation = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
            _rotationVelocity = 0.0f;
            Motor.SetRotation(Quaternion.Euler(0.0f, _targetRotation, 0.0f));
        }

        private Vector3 ConstrainDirectionToGrabAxis(Vector3 direction, out float axisInputAmount)
        {
            direction.y = 0.0f;
            if (direction.sqrMagnitude <= 0.0001f)
            {
                axisInputAmount = 0.0f;
                return Vector3.zero;
            }

            Vector3 normalizedDirection = direction.normalized;
            float alignment = Vector3.Dot(normalizedDirection, moveAxisConstraint);
            axisInputAmount = Mathf.Abs(alignment);
            return alignment < 0.0f ? -moveAxisConstraint : moveAxisConstraint;
        }

        private void UpdateJumpCooldown(float deltaTime)
        {
            _jumpTimeoutDelta = Mathf.Max(0f, _jumpTimeoutDelta - deltaTime);
        }

        private void UpdateJumpAssistance(float deltaTime)
        {
            bool jumpPressed = _input != null && _input.ConsumeJumpPress();
            if (IsMovementInputBlocked() || hasGrabMovementConstraint)
            {
                _jumpBufferDelta = 0f;
            }
            else if (jumpPressed)
            {
                _jumpBufferDelta = Mathf.Max(ResolvedJumpBufferTime, deltaTime);
            }
            else
            {
                _jumpBufferDelta = Mathf.Max(0.0f, _jumpBufferDelta - deltaTime);
            }

            if (Grounded)
            {
                _coyoteTimeDelta = Mathf.Max(ResolvedCoyoteTime, deltaTime);
            }
            else
            {
                _coyoteTimeDelta = Mathf.Max(0.0f, _coyoteTimeDelta - deltaTime);
            }
        }

        private void TryStartJump(bool movementInputBlocked)
        {
            if (hasGrabMovementConstraint)
            {
                _jumpBufferDelta = 0f;
                return;
            }
            if (movementInputBlocked || _jumpBufferDelta <= 0.0f || _coyoteTimeDelta <= 0.0f || _jumpTimeoutDelta > 0.0f)
            {
                return;
            }

            Motor.Launch(Mathf.Sqrt(ResolvedJumpHeight * -2.0f * ResolvedGravity));
            _jumpTimeoutDelta = ResolvedJumpTimeout;
            Grounded = false;
            IsJumping = true;
            IsSliding = false;
            _jumpBufferDelta = 0.0f;
            _coyoteTimeDelta = 0.0f;

            GameServices.Audio?.PlayAt(SoundId.PlayerJump, transform.position);
        }

        private bool IsMovementInputBlocked()
        {
            GameManager gameManager = GameServices.Manager;
            if (gameManager != null &&
                (gameManager.IsPaused || gameManager.CurrentState == GameState.Cutscene))
            {
                return true;
            }

            return UIManager.Instance != null && UIManager.Instance.HasOpenPopup;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Grounded ? Color.green : (IsSliding ? Color.yellow : Color.red);
            GetGroundProbe(out Vector3 probeOrigin, out float probeDistance);
            CharacterController controller = _controller != null ? _controller : GetComponent<CharacterController>();
            Bounds bounds = Motor != null ? Motor.Bounds : controller.bounds;
            Vector3 footCenter = new Vector3(probeOrigin.x, bounds.min.y, probeOrigin.z);
            float radius = GetFootSupportRadius();

            Gizmos.DrawLine(probeOrigin, probeOrigin + Vector3.down * probeDistance);
            for (int i = 0; i < 16; i++)
            {
                float angle = i * Mathf.PI * 0.125f;
                float nextAngle = (i + 1) * Mathf.PI * 0.125f;
                Vector3 offset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
                Vector3 nextOffset = new Vector3(Mathf.Cos(nextAngle), 0f, Mathf.Sin(nextAngle)) * radius;
                Gizmos.DrawLine(footCenter + offset, footCenter + nextOffset);
                if (i % 2 == 0)
                {
                    Gizmos.DrawLine(probeOrigin + offset, probeOrigin + offset + Vector3.down * probeDistance);
                }
            }

            if (IsSliding)
            {
                Gizmos.DrawRay(footCenter, SlideVelocity * 0.25f);
            }
        }

        private void PlayLandingSound()
        {
            if (landingSoundId != SoundId.None)
            {
                GameServices.Audio?.PlayAt(landingSoundId, Motor.Bounds.center, landingVolume);
            }
        }
    }
}
