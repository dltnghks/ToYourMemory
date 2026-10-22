 using UnityEngine;
#if ENABLE_INPUT_SYSTEM 
using UnityEngine.InputSystem;
#endif

/* Note: animations are called via the controller for both the character and capsule using animator null checks
 */

namespace StarterAssets
{
    [RequireComponent(typeof(CharacterController))]
    [RequireComponent(typeof(PlayerStateController))]
#if ENABLE_INPUT_SYSTEM 
    [RequireComponent(typeof(PlayerInput))]
#endif
    public class ThirdPersonController : MonoBehaviour
    {
        [Header("Player")]
        [Tooltip("Move speed of the character in m/s")]
        public float MoveSpeed = 5.0f;

        [Tooltip("Sprint speed of the character in m/s")]
        public float SprintSpeed = 5.0f;

        [Tooltip("How fast the character turns to face movement direction")]
        [Range(0.0f, 0.3f)]
        public float RotationSmoothTime = 0.12f;

        [Tooltip("Acceleration and deceleration")]
        public float SpeedChangeRate = 10.0f;

        [SerializeField] private SoundId landingSoundId = SoundId.PlayerLand;
        [SerializeField] private SoundId footstepSoundId = SoundId.PlayerFootstep;
        [Range(0, 1)] public float FootstepAudioVolume = 1f;

        [Space(10)]
        [Tooltip("The height the player can jump")]
        public float JumpHeight = 2.5f;

        [Tooltip("The character uses its own gravity value. The engine default is -9.81f")]
        public float Gravity = -15.0f;

        [Space(10)]
        [Tooltip("Time required to pass before being able to jump again. Set to 0f to instantly jump again")]
        public float JumpTimeout = 0.50f;

        [Tooltip("Time required to pass before entering the fall state. Useful for walking down stairs")]
        public float FallTimeout = 0.15f;

        [Header("Player Grounded")]
        [Tooltip("If the character is grounded or not. Not part of the CharacterController built in grounded check")]
        public bool Grounded = true;

        [Tooltip("Useful for rough ground")]
        public float GroundedOffset = -0.14f;

        [Tooltip("The radius of the grounded check. Should match the radius of the CharacterController")]
        public float GroundedRadius = 0.28f;

        [Tooltip("What layers the character uses as ground")]
        public LayerMask GroundLayers;

        [Header("Cinemachine")]
        [Tooltip("The follow target set in the Cinemachine Virtual Camera that the camera will follow")]
        public GameObject CinemachineCameraTarget;

        [Tooltip("How far in degrees can you move the camera up")]
        public float TopClamp = 70.0f;

        [Tooltip("How far in degrees can you move the camera down")]
        public float BottomClamp = -30.0f;

        [Tooltip("Additional degress to override the camera. Useful for fine tuning camera position when locked")]
        public float CameraAngleOverride = 0.0f;

        [Tooltip("For locking the camera position on all axis")]
        public bool LockCameraPosition = false;

        public Vector2  LookSensitivity = new Vector2(7.5f, 5.0f);

        [Header("ToYourMemory Movement")]
        [SerializeField] private PlayerMovementProfile movementProfile;
        [Tooltip("External multiplier applied to the resolved movement speed. Used by push and chapter effects.")]
        public float SpeedMultiplier { get; private set; } = 1.0f;
        public bool LockMoveRotation { get; private set; }
        public PlayerMovementProfile MovementProfile => movementProfile;
        public float CurrentMoveSpeed => ResolvedMoveSpeed * SpeedMultiplier;
        public float CurrentJumpHeight => ResolvedJumpHeight;
        public float CurrentGravity => ResolvedGravity;

        private bool hasMoveAxisConstraint;
        private Vector3 moveAxisConstraint;
        private float moveAxisInputThreshold;
        private ThirdPersonCameraController thirdPersonCameraController;
        private bool hasMovementReference;
        private float movementReferenceYaw;

        public PlayerMoveState CurrentMoveState => stateController != null ? stateController.CurrentState : PlayerMoveState.Idle;

        // cinemachine
        private float _cinemachineTargetYaw;
        private float _cinemachineTargetPitch;

        // Camera starting position and rotation
private Vector3 _cameraStartingPosition;
private Quaternion _cameraStartingRotation;

// Variable to indicate if we are resetting the camera 
public bool IsRespawning { get; set; } = false;


        // player
        private float _speed;
        private float _animationBlend;
        private float _targetRotation = 0.0f;
        private float _rotationVelocity;
        private float _verticalVelocity;
        private float _terminalVelocity = 53.0f;

        // timeout deltatime
        private float _jumpTimeoutDelta;
        private float _fallTimeoutDelta;
        private float _jumpBufferDelta;
        private float _coyoteTimeDelta;

        // animation IDs
        private int _animIDSpeed;
        private int _animIDGrounded;
        private int _animIDJump;
        private int _animIDFreeFall;
        private int _animIDMotionSpeed;

#if ENABLE_INPUT_SYSTEM 
        private PlayerInput _playerInput;
#endif
        private Animator _animator;
        private CharacterController _controller;
        private float groundedStepOffset;
        private StarterAssetsInputs _input;
        private PlayerStateController stateController;
        private GameObject _mainCamera;

        private const float _threshold = 0.01f;

        private bool _hasAnimator;
        private LoloAnimationController footstepLoloController;
        private MailoAnimationController footstepMailoController;

        private float ResolvedMoveSpeed => movementProfile != null ? movementProfile.MoveSpeed : MoveSpeed;
        private float ResolvedSpeedChangeRate => movementProfile != null ? movementProfile.SpeedChangeRate : SpeedChangeRate;
        private float ResolvedRotationSmoothTime => movementProfile != null ? movementProfile.RotationSmoothTime : RotationSmoothTime;
        private float ResolvedJumpHeight => movementProfile != null ? movementProfile.JumpHeight : JumpHeight;
        private float ResolvedGravity => movementProfile != null ? movementProfile.Gravity : Gravity;
        private float ResolvedJumpTimeout => movementProfile != null ? movementProfile.JumpTimeout : JumpTimeout;
        private float ResolvedFallTimeout => movementProfile != null ? movementProfile.FallTimeout : FallTimeout;
        private float ResolvedCoyoteTime => movementProfile != null ? movementProfile.CoyoteTime : 0.0f;
        private float ResolvedJumpBufferTime => movementProfile != null ? movementProfile.JumpBufferTime : 0.0f;
        private float ResolvedTerminalVelocity => movementProfile != null ? movementProfile.TerminalVelocity : _terminalVelocity;
        private float ResolvedGroundedOffset => movementProfile != null ? movementProfile.GroundedOffset : GroundedOffset;
        private float ResolvedGroundedRadius => movementProfile != null ? movementProfile.GroundedRadius : GroundedRadius;
        private LayerMask ResolvedGroundLayers => movementProfile != null ? movementProfile.GroundLayers : GroundLayers;

        private bool IsCurrentDeviceMouse
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                return _playerInput.currentControlScheme == "KeyboardMouse";
#else
				return false;
#endif
            }
        }


        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            groundedStepOffset = _controller.stepOffset;
            thirdPersonCameraController = GetComponent<ThirdPersonCameraController>();
            _input = GetComponent<StarterAssetsInputs>();

            // get a reference to our main camera
            if (_mainCamera == null)
            {
                _mainCamera = GameObject.FindGameObjectWithTag("MainCamera");
            }
        }

        private void Start()
{
    _cinemachineTargetYaw = CinemachineCameraTarget.transform.rotation.eulerAngles.y;

    _hasAnimator = TryGetComponent(out _animator);
    _controller = GetComponent<CharacterController>();
    _input = GetComponent<StarterAssetsInputs>();
    stateController = GetComponent<PlayerStateController>();
#if ENABLE_INPUT_SYSTEM 
    _playerInput = GetComponent<PlayerInput>();
#else
	Debug.LogError("Starter Assets package is missing dependencies. Please use Tools/Starter Assets/Reinstall Dependencies to fix it");
#endif
    
    AssignAnimationIDs();

    // Save the starting camera position and rotation
    _cameraStartingPosition = CinemachineCameraTarget.transform.position;
    _cameraStartingRotation = CinemachineCameraTarget.transform.rotation;

    // reset our timeouts on start
    _jumpTimeoutDelta = ResolvedJumpTimeout;
    _fallTimeoutDelta = ResolvedFallTimeout;
}

        private void Update()
        {
            _hasAnimator = TryGetComponent(out _animator);

            GroundedCheck();
            UpdateJumpAssistance();
            JumpAndGravity();
            Move();
        }

        private void LateUpdate()
        {
            GameManager gameManager = GameServices.Manager;
            if (gameManager != null && gameManager.CurrentState == GameState.Cutscene)
            {
                return;
            }

            CameraRotation();
        }

        private void AssignAnimationIDs()
        {
            _animIDSpeed = Animator.StringToHash("Speed");
            _animIDGrounded = Animator.StringToHash("Grounded");
            _animIDJump = Animator.StringToHash("Jump");
            _animIDFreeFall = Animator.StringToHash("FreeFall");
            _animIDMotionSpeed = Animator.StringToHash("MotionSpeed");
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

            // update animator if using character
            if (_hasAnimator)
            {
                _animator.SetBool(_animIDGrounded, Grounded);
            }
            else if (!wasGrounded && Grounded && _verticalVelocity < -0.5f &&
                !IsRespawning && Time.deltaTime > 0f &&
                (GameServices.Manager == null || GameServices.Manager.CurrentState == GameState.Playing))
            {
                PlayPlayerSfx(landingSoundId);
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

        private void CameraRotation()
{
    // if respawning, reset to starting position and rotation
    if (IsRespawning)
    {
        _cinemachineTargetYaw = 0f; // Reset yaw to zero (or configure as needed)
        _cinemachineTargetPitch = 0f;

        // Reset Cinemachine Camera Target to its starting state
        CinemachineCameraTarget.transform.position = _cameraStartingPosition;
        CinemachineCameraTarget.transform.rotation = _cameraStartingRotation;

        IsRespawning = false; // Reset the respawning flag
        return;
    }

    // if there is an input and camera position is not fixed
    if (_input.look.sqrMagnitude >= _threshold && !LockCameraPosition)
    {
        float deltaTimeMultiplier = IsCurrentDeviceMouse ? 1.0f : Time.deltaTime;
        SettingsManager settings = GameServices.Settings;
        if (IsCurrentDeviceMouse && settings != null)
        {
            deltaTimeMultiplier *= Mathf.Lerp(0.1f, 1f, settings.Current.Control.MouseSensitivity);
        }

        _cinemachineTargetYaw += _input.look.x * deltaTimeMultiplier * LookSensitivity.x;
        _cinemachineTargetPitch += _input.look.y * deltaTimeMultiplier * LookSensitivity.y;
    }

    _cinemachineTargetYaw = ClampAngle(_cinemachineTargetYaw, float.MinValue, float.MaxValue);
    _cinemachineTargetPitch = ClampAngle(_cinemachineTargetPitch, BottomClamp, TopClamp);

    CinemachineCameraTarget.transform.rotation = Quaternion.Euler(
        _cinemachineTargetPitch + CameraAngleOverride,
        _cinemachineTargetYaw,
        0.0f
    );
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
                _animationBlend = 0.0f;

                if (stateController != null)
                {
                    stateController.SetBaseState(Grounded, false);
                }

                if (_hasAnimator)
                {
                    _animator.SetFloat(_animIDSpeed, 0.0f);
                    _animator.SetFloat(_animIDMotionSpeed, 0.0f);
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

            _animationBlend = Mathf.Lerp(_animationBlend, targetSpeed, Time.deltaTime * ResolvedSpeedChangeRate);
            if (_animationBlend < 0.01f) _animationBlend = 0f;

            // move the player
            MoveCharacter(targetDirection.normalized * (_speed * Time.deltaTime) +
                             new Vector3(0.0f, _verticalVelocity, 0.0f) * Time.deltaTime);

            if (stateController != null)
            {
                stateController.SetBaseState(Grounded, hasMoveInput);
            }

            // update animator if using character
            if (_hasAnimator)
            {
                _animator.SetFloat(_animIDSpeed, _animationBlend);
                _animator.SetFloat(_animIDMotionSpeed, inputMagnitude);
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
            bool movementInputBlocked = IsMovementInputBlocked();
            if (Grounded)
            {
                // reset the fall timeout timer
                _fallTimeoutDelta = ResolvedFallTimeout;

                // update animator if using character
                if (_hasAnimator)
                {
                    _animator.SetBool(_animIDJump, false);
                    _animator.SetBool(_animIDFreeFall, false);
                }

                // stop our velocity dropping infinitely when grounded
                if (_verticalVelocity < 0.0f)
                {
                    _verticalVelocity = -2f;
                }

            }
            else
            {
                // fall timeout
                if (_fallTimeoutDelta >= 0.0f)
                {
                    _fallTimeoutDelta -= Time.deltaTime;
                }
                else
                {
                    // update animator if using character
                    if (_hasAnimator)
                    {
                        _animator.SetBool(_animIDFreeFall, true);
                    }
                }

            }

            TryStartJump(movementInputBlocked);

            float terminalVelocity = Mathf.Max(0.01f, Mathf.Abs(ResolvedTerminalVelocity));
            _verticalVelocity = Mathf.Max(
                _verticalVelocity + ResolvedGravity * Time.deltaTime,
                -terminalVelocity);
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
            _jumpBufferDelta = 0.0f;
            _coyoteTimeDelta = 0.0f;

            GameServices.Audio?.PlayAt(SoundId.PlayerJump, transform.position);

            if (_hasAnimator)
            {
                _animator.SetBool(_animIDJump, true);
            }
        }

        private static float ClampAngle(float lfAngle, float lfMin, float lfMax)
        {
            if (lfAngle < -360f) lfAngle += 360f;
            if (lfAngle > 360f) lfAngle -= 360f;
            return Mathf.Clamp(lfAngle, lfMin, lfMax);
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

        public void OnFootstep(AnimationEvent animationEvent)
        {
            if (footstepLoloController == null)
            {
                footstepLoloController = GetComponentInChildren<LoloAnimationController>();
            }
            if (footstepMailoController == null)
            {
                footstepMailoController = GetComponentInChildren<MailoAnimationController>();
            }
            if ((footstepLoloController != null && footstepLoloController.isActiveAndEnabled) ||
                (footstepMailoController != null && footstepMailoController.isActiveAndEnabled))
            {
                return;
            }

            if (animationEvent.animatorClipInfo.weight > 0.5f)
            {
                PlayPlayerSfx(footstepSoundId);
            }
        }

        public void OnLand(AnimationEvent animationEvent)
        {
            if (animationEvent.animatorClipInfo.weight > 0.5f)
            {
                PlayPlayerSfx(landingSoundId);
            }
        }

        private void PlayPlayerSfx(SoundId soundId)
        {
            AudioManager audioManager = GameServices.Audio;
            if (soundId == SoundId.None || audioManager == null)
            {
                return;
            }

            Vector3 position = transform.TransformPoint(_controller.center);
            audioManager.PlayAt(soundId, position, FootstepAudioVolume);
        }

        public void ResetCameraRotation(float targetYaw)
{
    if (LockCameraPosition)
    {
        return;
    }

    // Reset the yaw and pitch to default values (targetYaw for Y rotation, and 0 for pitch)
    _cinemachineTargetYaw = targetYaw;
    _cinemachineTargetPitch = 0f;

    // Reset the camera target's rotation explicitly
    CinemachineCameraTarget.transform.rotation = Quaternion.Euler(_cinemachineTargetPitch, _cinemachineTargetYaw, 0f);

    Debug.Log($"Camera Yaw reset to {targetYaw} degrees.");
}
    }

    
}
