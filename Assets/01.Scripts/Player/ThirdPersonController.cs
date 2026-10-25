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
        public Vector3 SlideVelocity => slideVelocity;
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
        private Vector3 moveAxisConstraint;
        private float moveAxisInputThreshold;
        private ThirdPersonCameraController thirdPersonCameraController;
        private ForwardInteractionController forwardInteractionController;
        private PlayerMovementPresentation movementPresentation;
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
        private Vector3 slideVelocity;
        private Vector3 slideNormal = Vector3.up;
        private Vector3 slideContactNormal;
        private readonly RaycastHit[] grabMovementHits = new RaycastHit[32];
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
        private float ResolvedFootSupportRadiusRatio => movementProfile != null ? Mathf.Clamp(movementProfile.FootSupportRadiusRatio, 0.1f, 1f) : 0.55f;
        private float ResolvedSlideGravityMultiplier => movementProfile != null ? Mathf.Max(0f, movementProfile.SlideGravityMultiplier) : 1f;
        private float ResolvedMaxSlideSpeed => movementProfile != null ? Mathf.Max(0.01f, movementProfile.MaxSlideSpeed) : 2f;

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            groundedStepOffset = _controller.stepOffset;
            thirdPersonCameraController = GetComponent<ThirdPersonCameraController>();
            forwardInteractionController = GetComponent<ForwardInteractionController>();
            _input = GetComponent<StarterAssetsInputs>();
            stateController = GetComponent<PlayerStateController>();
            usesAnimationLanding = GetComponent<StarterAssetsAnimationController>() != null;
            movementPresentation = GetComponent<PlayerMovementPresentation>();
            if (movementPresentation == null)
            {
                movementPresentation = gameObject.AddComponent<PlayerMovementPresentation>();
            }
            QuarterViewCameraController quarterViewCamera = GetComponent<QuarterViewCameraController>();
            movementPresentation.Initialize(this, thirdPersonCameraController != null ? thirdPersonCameraController.OrbitTarget : null,
                quarterViewCamera != null ? quarterViewCamera.FollowTarget : null);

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
            // Pausing can stop physics ticks while input callbacks still arrive.
            if (Time.timeScale <= 0f || IsMovementInputBlocked())
            {
                _input.ClearJumpInput();
                _jumpBufferDelta = 0f;
            }
        }

        private void FixedUpdate()
        {
            if (!_controller.enabled)
            {
                return;
            }

            float deltaTime = Time.fixedDeltaTime;
            movementPresentation.BeginPhysicsStep();
            GroundedCheck();
            UpdateJumpAssistance(deltaTime);
            JumpAndGravity(deltaTime);

            bool hasInteraction = forwardInteractionController != null && forwardInteractionController.isActiveAndEnabled;
            if (hasInteraction)
            {
                forwardInteractionController.PrepareMovement(deltaTime);
            }

            bool isGrabbing = hasInteraction && forwardInteractionController.IsGrabbing;
            float maximumSpeed = isGrabbing ? forwardInteractionController.GrabMoveSpeedLimit : 0f;
            Vector3 displacement = CalculateHorizontalMovement(deltaTime, maximumSpeed, out bool hasMoveInput) * deltaTime;
            if (isGrabbing)
            {
                displacement = forwardInteractionController.MoveGrabbedObject(displacement, deltaTime);
            }

            Vector3 before = transform.position;
            MoveCharacter(displacement + GetGravityVelocity() * deltaTime);
            Velocity = (transform.position - before) / deltaTime;
            movementPresentation.EndPhysicsStep();
            stateController?.SetBaseState(Grounded, hasMoveInput);
            if (isGrabbing)
            {
                forwardInteractionController.CompleteGrabMovement(displacement, transform.position - before, deltaTime);
            }
        }

        private void GroundedCheck()
        {
            bool wasGrounded = Grounded;
            bool wasSliding = IsSliding;
            GetGroundProbe(out Vector3 probeOrigin, out float probeDistance);
            float minimumGroundNormalY = Mathf.Cos(GetGroundedSlopeLimit() * Mathf.Deg2Rad);
            float supportRadius = GetFootSupportRadius();

            Grounded = false;
            if (_verticalVelocity <= 0f)
            {
                Grounded = HasWalkableSupport(probeOrigin, probeDistance, minimumGroundNormalY);
                for (int ring = 1; ring <= 2 && !Grounded; ring++)
                {
                    float sampleRadius = supportRadius * ring * 0.5f;
                    for (int i = 0; i < 8 && !Grounded; i++)
                    {
                        float angle = i * Mathf.PI * 0.25f;
                        Vector3 offset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * sampleRadius;
                        Grounded = HasWalkableSupport(probeOrigin + offset, probeDistance, minimumGroundNormalY);
                    }
                }
            }

            IsSliding = !Grounded && _verticalVelocity <= 0f &&
                TryGetSlideNormal(probeOrigin, probeDistance, out slideNormal);
            if (Grounded)
            {
                IsJumping = false;
                slideVelocity = Vector3.zero;
            }
            else if (IsSliding && !wasSliding)
            {
                slideVelocity = Vector3.zero;
                _verticalVelocity = 0f;
            }
            else if (!IsSliding && wasSliding)
            {
                _verticalVelocity = Mathf.Min(_verticalVelocity, slideVelocity.y);
                slideVelocity = Vector3.zero;
            }

            if (!usesAnimationLanding && !wasGrounded && Grounded && _verticalVelocity < -0.5f &&
                Time.deltaTime > 0f &&
                (GameServices.Manager == null || GameServices.Manager.CurrentState == GameState.Playing))
            {
                PlayLandingSound();
            }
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

        private bool TryGetSlideNormal(Vector3 probeOrigin, float probeDistance, out Vector3 normal)
        {
            normal = Vector3.up;
            // Tangential motion can have no collision flags while the body still touches the slope.
            if (!IsSliding && (_controller.collisionFlags & (CollisionFlags.Below | CollisionFlags.Sides)) == 0)
            {
                return false;
            }

            // Physical contacts cover narrow edges that the body sweep can miss.
            if (slideContactNormal.y > 0.01f && slideContactNormal.y < 0.999f)
            {
                normal = slideContactNormal;
                return true;
            }

            Vector3 scale = transform.lossyScale;
            float radius = _controller.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
            // The body sweep only finds a slide surface; it never grants foot support.
            if (!Physics.SphereCast(probeOrigin + Vector3.up * radius, radius, Vector3.down,
                out RaycastHit hit, probeDistance, ResolvedGroundLayers, QueryTriggerInteraction.Ignore) ||
                hit.transform.IsChildOf(transform) || hit.normal.y <= 0.01f || hit.normal.y >= 0.999f)
            {
                return false;
            }

            normal = hit.normal;
            return true;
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

        private void OnControllerColliderHit(ControllerColliderHit hit)
        {
            if ((ResolvedGroundLayers.value & (1 << hit.gameObject.layer)) == 0 ||
                hit.transform.IsChildOf(transform) || hit.point.y > _controller.bounds.center.y ||
                hit.normal.y <= 0.01f || hit.normal.y >= 0.999f || hit.normal.y <= slideContactNormal.y)
            {
                return;
            }

            slideContactNormal = hit.normal;
        }

        private void MoveCharacter(Vector3 displacement)
        {
            slideContactNormal = Vector3.zero;
            _controller.stepOffset = Grounded && _verticalVelocity <= 0.0f ? groundedStepOffset : 0.0f;
            CollisionFlags collisions = _controller.Move(displacement);
            if ((collisions & CollisionFlags.Above) != 0 && _verticalVelocity > 0.0f)
            {
                _verticalVelocity = 0.0f;
            }

            GroundedCheck();
            if (Grounded && (collisions & CollisionFlags.Below) != 0 && _verticalVelocity < 0f)
            {
                _verticalVelocity = -2f;
            }
        }

        private void OnDisable()
        {
            hasMovementReference = false;
            _jumpBufferDelta = 0f;
            _coyoteTimeDelta = 0f;
            _input?.ClearJumpInput();
            Velocity = Vector3.zero;
            movementPresentation?.ResetPresentation();
            ClearSlide();
            if (_controller != null)
            {
                _controller.stepOffset = groundedStepOffset;
            }
        }

        private float GetGroundedSlopeLimit()
        {
            return _controller != null ? _controller.slopeLimit : 45.0f;
        }

        private Vector3 CalculateHorizontalMovement(float deltaTime, float maximumSpeed, out bool hasMoveInput)
        {
            // SHIFT is reserved for grab-move interactions in ToYourMemory, so base locomotion uses MoveSpeed.
            float targetSpeed = ResolvedMoveSpeed * Mathf.Max(0f, SpeedMultiplier);
            if (maximumSpeed > 0f)
            {
                targetSpeed = Mathf.Min(targetSpeed, maximumSpeed);
            }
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
                    float rotation = Mathf.SmoothDampAngle(transform.eulerAngles.y, _targetRotation, ref _rotationVelocity,
                        ResolvedRotationSmoothTime, Mathf.Infinity, deltaTime);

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

            UpdateDesiredSpeed(targetSpeed * inputMagnitude, deltaTime);

            RequestedMoveSpeed = targetSpeed;
            InputMagnitude = inputMagnitude;

            return targetDirection.normalized * _speed;
        }

        public float GetAllowedGrabDistance(Vector3 direction, float distance, Rigidbody grabbedBody)
        {
            if (distance <= 0f)
            {
                return 0f;
            }

            Bounds bounds = _controller.bounds;
            float skin = Mathf.Max(0.001f, _controller.skinWidth);
            Vector3 scale = transform.lossyScale;
            float radius = _controller.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
            float halfSegment = Mathf.Max(0f, bounds.extents.y - radius);
            int count = Physics.CapsuleCastNonAlloc(bounds.center + Vector3.up * halfSegment,
                bounds.center - Vector3.up * halfSegment, Mathf.Max(0.001f, radius - skin),
                direction, grabMovementHits, distance + skin, ~0, QueryTriggerInteraction.Ignore);
            if (count >= grabMovementHits.Length)
            {
                return 0f;
            }

            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = grabMovementHits[i];
                Collider obstacle = hit.collider;
                if (obstacle == null || obstacle.transform.IsChildOf(transform) ||
                    obstacle.attachedRigidbody == grabbedBody ||
                    Physics.GetIgnoreLayerCollision(gameObject.layer, obstacle.gameObject.layer) ||
                    Physics.GetIgnoreCollision(_controller, obstacle) || Vector3.Dot(direction, hit.normal) >= -0.01f)
                {
                    continue;
                }
                distance = Mathf.Min(distance, Mathf.Max(0f, hit.distance - skin));
            }
            return distance;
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
            _jumpBufferDelta = 0f;
            _coyoteTimeDelta = 0f;
            _input?.ClearJumpInput();
            Velocity = Vector3.zero;
            movementPresentation?.ResetPresentation();
            IsJumping = false;
            hasMovementReference = false;
            ClearSlide();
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

        private void JumpAndGravity(float deltaTime)
        {
            UpdateJumpCooldown(deltaTime);
            TryStartJump(IsMovementInputBlocked());
            UpdateGravity(deltaTime);
        }

        private void UpdateGravity(float deltaTime)
        {
            if (IsSliding)
            {
                Vector3 gravity = Vector3.up * ResolvedGravity * ResolvedSlideGravityMultiplier;
                slideVelocity = Vector3.ProjectOnPlane(slideVelocity, slideNormal) +
                    Vector3.ProjectOnPlane(gravity, slideNormal) * deltaTime;
                slideVelocity = Vector3.ClampMagnitude(slideVelocity, ResolvedMaxSlideSpeed);
                _verticalVelocity = 0f;
                return;
            }

            if (Grounded && _verticalVelocity < 0f)
            {
                _verticalVelocity = -2f;
            }

            float terminalVelocity = Mathf.Max(0.01f, Mathf.Abs(ResolvedTerminalVelocity));
            _verticalVelocity = Mathf.Max(_verticalVelocity + ResolvedGravity * deltaTime, -terminalVelocity);
        }

        private Vector3 GetGravityVelocity()
        {
            return IsSliding ? slideVelocity : Vector3.up * _verticalVelocity;
        }

        private void ClearSlide()
        {
            IsSliding = false;
            slideVelocity = Vector3.zero;
            slideNormal = Vector3.up;
            slideContactNormal = Vector3.zero;
        }

        private void UpdateJumpCooldown(float deltaTime)
        {
            _jumpTimeoutDelta = Mathf.Max(0f, _jumpTimeoutDelta - deltaTime);
        }

        private void UpdateJumpAssistance(float deltaTime)
        {
            bool jumpPressed = _input != null && _input.ConsumeJumpPress();
            if (IsMovementInputBlocked())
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
            if (movementInputBlocked || _jumpBufferDelta <= 0.0f || _coyoteTimeDelta <= 0.0f || _jumpTimeoutDelta > 0.0f)
            {
                return;
            }

            _verticalVelocity = Mathf.Sqrt(ResolvedJumpHeight * -2.0f * ResolvedGravity);
            _jumpTimeoutDelta = ResolvedJumpTimeout;
            Grounded = false;
            IsJumping = true;
            ClearSlide();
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
            Vector3 footCenter = new Vector3(probeOrigin.x, controller.bounds.min.y, probeOrigin.z);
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
                Gizmos.DrawRay(footCenter, slideVelocity * 0.25f);
            }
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
