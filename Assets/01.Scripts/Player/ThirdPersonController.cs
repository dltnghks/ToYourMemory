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
        private Vector3 moveAxisConstraint;
        private float moveAxisInputThreshold;
        private ThirdPersonCameraController thirdPersonCameraController;
        private bool hasMovementReference;
        private float movementReferenceYaw;
        private float _speed;
        private float _targetRotation;
        private float _rotationVelocity;
        private float _verticalVelocity;
        private float _jumpTimeoutDelta;
        private float _jumpBufferDelta;
        private float _coyoteTimeDelta;
        private CharacterController _controller;
        private float groundedStepOffset;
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
        private float ResolvedGroundedOffset => movementProfile != null ? movementProfile.GroundedOffset : -0.14f;
        private LayerMask ResolvedGroundLayers => movementProfile != null ? movementProfile.GroundLayers : 1;

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            groundedStepOffset = _controller.stepOffset;
            thirdPersonCameraController = GetComponent<ThirdPersonCameraController>();
            _input = GetComponent<StarterAssetsInputs>();
            stateController = GetComponent<PlayerStateController>();
            usesAnimationLanding = GetComponent<StarterAssetsAnimationController>() != null;

            // get a reference to our main camera
            if (_mainCamera == null)
            {
                _mainCamera = GameObject.FindGameObjectWithTag("MainCamera");
            }
        }

        private void Start()
        {
            _jumpTimeoutDelta = ResolvedJumpTimeout;
        }

        private void Update()
        {
            GroundedCheck();
            UpdateJumpAssistance();
            JumpAndGravity();
            Move();
        }

        private void GroundedCheck()
        {
            bool wasGrounded = Grounded;
            GetGroundProbe(out Vector3 probeOrigin, out float probeDistance);
            float minimumGroundNormalY = Mathf.Cos(GetGroundedSlopeLimit() * Mathf.Deg2Rad);

            Grounded = _verticalVelocity <= 0.0f &&
                HasWalkableSupport(probeOrigin, probeDistance, minimumGroundNormalY);

            // A capsule may rest on a rim while its centre ray misses the top.
            // Require physical support AND an upward-facing surface within the foot footprint.
            if (!Grounded && _verticalVelocity <= 0.0f &&
                (_controller.collisionFlags & CollisionFlags.Below) != 0)
            {
                float radius = _controller.radius * Mathf.Max(
                    Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.z));
                // Small curved contacts can lie between ray samples. Sweep a slightly inset foot sphere.
                float supportRadius = radius * 0.95f;
                Grounded = Physics.SphereCast(probeOrigin + Vector3.up * radius, supportRadius,
                    Vector3.down, out RaycastHit support, probeDistance + radius - supportRadius,
                    ResolvedGroundLayers, QueryTriggerInteraction.Ignore) &&
                    !support.transform.IsChildOf(transform) && support.normal.y >= minimumGroundNormalY;
                // Interior samples can reach narrow slopes when the centre misses and rim rays start inside the surface.
                for (int ring = 1; ring <= 2 && !Grounded; ring++)
                {
                    float probeRadius = radius * ring * 0.5f;
                    for (int i = 0; i < 8 && !Grounded; i++)
                    {
                        float angle = i * Mathf.PI * 0.25f;
                        Vector3 offset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * probeRadius;
                        Grounded = HasWalkableSupport(probeOrigin + offset, probeDistance, minimumGroundNormalY);
                    }
                }
            }

            if (Grounded)
            {
                IsJumping = false;
            }
            if (!usesAnimationLanding && !wasGrounded && Grounded && _verticalVelocity < -0.5f &&
                Time.deltaTime > 0f &&
                (GameServices.Manager == null || GameServices.Manager.CurrentState == GameState.Playing))
            {
                PlayLandingSound();
            }
        }

        private bool HasWalkableSupport(Vector3 origin, float distance, float minimumNormalY)
        {
            return Physics.Raycast(origin, Vector3.down, out RaycastHit hit, distance,
                ResolvedGroundLayers, QueryTriggerInteraction.Ignore) &&
                !hit.transform.IsChildOf(transform) && hit.normal.y >= minimumNormalY;
        }

        private void GetGroundProbe(out Vector3 origin, out float distance)
        {
            CharacterController controller = _controller != null ? _controller : GetComponent<CharacterController>();
            Vector3 scale = transform.lossyScale;
            float verticalScale = Mathf.Abs(scale.y);
            float radius = controller.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
            float lift = Mathf.Max(0.01f, radius * 0.5f);
            // CharacterController keeps its skin gap even on scaled characters.
            // Scale only the extra probe allowance, not the contact skin.
            float tolerance = Mathf.Max(0.001f, controller.skinWidth)
                + Mathf.Min(Mathf.Abs(ResolvedGroundedOffset) * verticalScale, radius * 0.1f);
            Bounds bounds = controller.bounds;
            origin = new Vector3(bounds.center.x, bounds.min.y + lift, bounds.center.z);
            distance = lift + tolerance;
        }

        private void MoveCharacter(Vector3 displacement)
        {
            _controller.stepOffset = Grounded && _verticalVelocity <= 0.0f ? groundedStepOffset : 0.0f;
            CollisionFlags collisions = _controller.Move(displacement);
            if ((collisions & CollisionFlags.Above) != 0 && _verticalVelocity > 0.0f)
            {
                _verticalVelocity = 0.0f;
            }

            // A blocked downward move must not accumulate an invisible falling velocity.
            if ((collisions & CollisionFlags.Below) != 0 && _verticalVelocity < 0.0f)
            {
                _verticalVelocity = -2f;
            }

            GroundedCheck();
        }

        private void OnDisable()
        {
            hasMovementReference = false;
            if (_controller != null)
            {
                _controller.stepOffset = groundedStepOffset;
            }
        }

        private float GetGroundedSlopeLimit()
        {
            return _controller != null ? _controller.slopeLimit : 45.0f;
        }

        private void Move()
        {
            // SHIFT is reserved for grab-move interactions in ToYourMemory, so base locomotion uses MoveSpeed.
            float targetSpeed = ResolvedMoveSpeed * Mathf.Max(0.0f, SpeedMultiplier);
            bool movementInputBlocked = IsMovementInputBlocked();
            Vector2 moveInput = movementInputBlocked ? Vector2.zero : _input.move;
            Vector3 inputDirection = GetWorldMoveInputDirection();
            bool hasMoveInput = inputDirection.sqrMagnitude > 0.0001f;
            float inputMagnitude = _input.analogMovement ? moveInput.magnitude : 1f;
            float targetRotation = _targetRotation;

            if (movementInputBlocked)
            {
                _speed = 0.0f;
                RequestedMoveSpeed = 0f;
                InputMagnitude = 0f;

                if (stateController != null)
                {
                    stateController.SetBaseState(Grounded, false);
                }

                MoveCharacter(new Vector3(0.0f, _verticalVelocity, 0.0f) * Time.deltaTime);
                if (stateController != null)
                {
                    stateController.SetBaseState(Grounded, false);
                }
                return;
            }

            // note: Vector2's != operator uses approximation so is not floating point error prone, and is cheaper than magnitude
            // if there is a move input rotate player when the player is moving
            if (hasMoveInput)
            {
                targetRotation = Mathf.Atan2(inputDirection.x, inputDirection.z) * Mathf.Rad2Deg;

                if (!LockMoveRotation)
                {
                    _targetRotation = targetRotation;
                    float rotation = Mathf.SmoothDampAngle(transform.eulerAngles.y, _targetRotation, ref _rotationVelocity,
                        ResolvedRotationSmoothTime);

                    // Face the shared direction without using collision-adjusted camera rotation.
                    transform.rotation = Quaternion.Euler(0.0f, rotation, 0.0f);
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

            UpdateDesiredSpeed(targetSpeed * inputMagnitude, Time.deltaTime);

            RequestedMoveSpeed = targetSpeed;
            InputMagnitude = inputMagnitude;

            // move the player
            MoveCharacter(targetDirection.normalized * (_speed * Time.deltaTime) +
                             new Vector3(0.0f, _verticalVelocity, 0.0f) * Time.deltaTime);

            if (stateController != null)
            {
                stateController.SetBaseState(Grounded, hasMoveInput);
            }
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
            _verticalVelocity = 0.0f;
            IsJumping = false;
            hasMovementReference = false;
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
        }

        public void ApplyGrabMovementConstraint(float speedMultiplier, Vector3 axis, float inputThreshold)
        {
            SpeedMultiplier = Mathf.Max(0.0f, speedMultiplier);
            LockMoveRotation = true;
            SetMoveAxisConstraint(axis, inputThreshold);
        }

        public void ClearGrabMovementConstraint()
        {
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
            transform.rotation = Quaternion.Euler(0.0f, _targetRotation, 0.0f);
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

        private void JumpAndGravity()
        {
            UpdateJumpCooldown(Time.deltaTime);
            if (Grounded && _verticalVelocity < 0f)
            {
                _verticalVelocity = -2f;
            }

            TryStartJump(IsMovementInputBlocked());
            float terminalVelocity = Mathf.Max(0.01f, Mathf.Abs(ResolvedTerminalVelocity));
            _verticalVelocity = Mathf.Max(_verticalVelocity + ResolvedGravity * Time.deltaTime, -terminalVelocity);
        }

        private void UpdateJumpCooldown(float deltaTime)
        {
            _jumpTimeoutDelta = Mathf.Max(0f, _jumpTimeoutDelta - deltaTime);
        }

        private void UpdateJumpAssistance()
        {
            if (_input != null && _input.jump)
            {
                _jumpBufferDelta = ResolvedJumpBufferTime;
                _input.jump = false;
            }
            else
            {
                _jumpBufferDelta = Mathf.Max(0.0f, _jumpBufferDelta - Time.deltaTime);
            }

            if (Grounded)
            {
                _coyoteTimeDelta = ResolvedCoyoteTime;
            }
            else
            {
                _coyoteTimeDelta = Mathf.Max(0.0f, _coyoteTimeDelta - Time.deltaTime);
            }
        }

        private void TryStartJump(bool movementInputBlocked)
        {
            if (movementInputBlocked || _jumpBufferDelta <= 0.0f || _coyoteTimeDelta <= 0.0f || _jumpTimeoutDelta > 0.0f)
            {
                return;
            }

            _verticalVelocity = Mathf.Sqrt(ResolvedJumpHeight * -2.0f * ResolvedGravity);
            _jumpTimeoutDelta = ResolvedJumpTimeout;
            Grounded = false;
            IsJumping = true;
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
            Color transparentGreen = new Color(0.0f, 1.0f, 0.0f, 0.35f);
            Color transparentRed = new Color(1.0f, 0.0f, 0.0f, 0.35f);

            if (Grounded) Gizmos.color = transparentGreen;
            else Gizmos.color = transparentRed;

            GetGroundProbe(out Vector3 probeOrigin, out float probeDistance);

            Gizmos.DrawLine(probeOrigin, probeOrigin + Vector3.down * probeDistance);
            Gizmos.DrawWireSphere(probeOrigin + Vector3.down * probeDistance, 0.03f);
        }

        private void PlayLandingSound()
        {
            if (landingSoundId != SoundId.None)
            {
                GameServices.Audio?.PlayAt(landingSoundId, transform.TransformPoint(_controller.center), landingVolume);
            }
        }
    }
}
