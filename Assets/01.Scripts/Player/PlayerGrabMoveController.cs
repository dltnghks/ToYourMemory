using StarterAssets;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[RequireComponent(typeof(CharacterController))]
[RequireComponent(typeof(ThirdPersonController))]
[RequireComponent(typeof(PlayerStateController))]
[RequireComponent(typeof(StarterAssetsInputs))]
public sealed class PlayerGrabMoveController : MonoBehaviour
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    [SerializeField] private PlayerGrabMoveSettings settings;

    [Header("Debug State")]
    [SerializeField] private bool debugGrabInputPressed;
    [SerializeField] private Vector2 debugMoveInput;
    [SerializeField] private bool debugHasRecentContact;
    [SerializeField] private bool debugHasMovableTarget;
    [SerializeField] private GrabMoveMode debugGrabMode;
    [SerializeField] private string debugContactTarget;
    [SerializeField] private string debugBlockReason;
    [SerializeField] private float debugGrabHoldTimer;

    private MaterialPropertyBlock debugPropertyBlock;
    private readonly Renderer[] emptyRenderers = new Renderer[0];
    private ThirdPersonController movementController;
    private PlayerStateController stateController;
    private StarterAssetsInputs input;
    private CharacterController characterController;
    private Renderer[] tintedRenderers;
    private Rigidbody tintedRigidbody;
    private float grabHoldTimer;
    private float lastContactTime = float.NegativeInfinity;
    private IGrabMovable contactedMovable;
    private Rigidbody contactedRigidbody;
    private Vector3 lastMoveDirection;
    private Vector3 lastContactPoint;
    private bool grabStarted;
    private GrabMoveMode currentGrabMode;
    private string lastLoggedBlockReason;

    public bool IsGrabbing { get; private set; }
    public bool IsPushing => IsGrabbing && currentGrabMode == GrabMoveMode.Push;
    public bool IsPulling => false;

    private bool HasActiveContact => contactedMovable != null && Time.time - lastContactTime <= ContactGraceSeconds;

    private void Awake()
    {
        debugPropertyBlock = new MaterialPropertyBlock();
        movementController = GetComponent<ThirdPersonController>();
        stateController = GetComponent<PlayerStateController>();
        input = GetComponent<StarterAssetsInputs>();
        characterController = GetComponent<CharacterController>();
        tintedRenderers = emptyRenderers;
        tintedRigidbody = null;
        currentGrabMode = GrabMoveMode.Push;
    }

    private void Update()
    {
        bool grabInputPressed = IsGrabInputPressed();
        bool hasMoveInput = HasMoveInput();
        currentGrabMode = GrabMoveMode.Push;

        if (grabInputPressed)
        {
            RefreshForwardMovableTarget();
        }

        bool hasRecentContact = HasActiveContact;
        bool hasMovableTarget = contactedMovable != null && contactedMovable.CanGrab(gameObject) && contactedRigidbody != null;
        bool wantsGrab = grabInputPressed && hasRecentContact && hasMovableTarget;

        grabHoldTimer = wantsGrab ? grabHoldTimer + Time.deltaTime : 0f;
        IsGrabbing = wantsGrab && grabHoldTimer >= GrabInputHoldSeconds;

        movementController.SpeedMultiplier = IsGrabbing ? GrabbedMoveSpeedMultiplier : 1.0f;
        UpdatePlayerStateOverride();

        if (!hasRecentContact)
        {
            ClearMovableTarget();
        }

        UpdateDebugState(grabInputPressed, hasRecentContact, hasMovableTarget);
        LogDebugStateIfNeeded();
        UpdateDebugTint(hasRecentContact && hasMovableTarget);
        UpdateGrabMoveState(hasMoveInput);
    }

    private void OnDisable()
    {
        IsGrabbing = false;
        grabHoldTimer = 0f;
        lastContactTime = float.NegativeInfinity;
        ClearMovableTarget();

        if (movementController != null)
        {
            movementController.SpeedMultiplier = 1.0f;
        }

        if (stateController != null)
        {
            stateController.ClearActionState(this);
        }
    }

    private void OnControllerColliderHit(ControllerColliderHit hit)
    {
        TrySetMovableTarget(hit.collider, hit.point);
    }

    private void OnDrawGizmosSelected()
    {
        if (!DrawDebugGizmos)
        {
            return;
        }

        Vector3 probeOrigin = GetForwardProbeOrigin();
        Vector3 probeDirection = GetForwardDirection();
        Gizmos.color = ContactGizmoColor;
        Gizmos.DrawWireSphere(probeOrigin, ForwardProbeRadius);
        Gizmos.DrawLine(probeOrigin, probeOrigin + probeDirection * ForwardProbeDistance);
        Gizmos.DrawWireSphere(probeOrigin + probeDirection * ForwardProbeDistance, ForwardProbeRadius);

        if (contactedRigidbody == null)
        {
            return;
        }

        bool activeContact = Application.isPlaying && HasActiveContact;
        Gizmos.color = IsGrabbing ? MovingGizmoColor : ContactGizmoColor;
        Gizmos.DrawWireSphere(contactedRigidbody.worldCenterOfMass, GizmoRadius);
        Gizmos.DrawLine(transform.position, contactedRigidbody.worldCenterOfMass);

        if (activeContact)
        {
            Gizmos.DrawSphere(lastContactPoint, GizmoRadius * 0.35f);
            Gizmos.DrawRay(lastContactPoint, lastMoveDirection * GizmoRadius * 2f);
        }
    }

    private bool IsGrabInputPressed()
    {
        if (input != null && input.sprint)
        {
            return true;
        }

#if ENABLE_INPUT_SYSTEM
        return UseKeyboardShiftFallback && Keyboard.current != null && Keyboard.current.leftShiftKey.isPressed;
#else
        return false;
#endif
    }

    private void RefreshForwardMovableTarget()
    {
        Vector3 origin = GetForwardProbeOrigin();
        Vector3 direction = GetForwardDirection();
        if (!Physics.SphereCast(origin, ForwardProbeRadius, direction, out RaycastHit hit, ForwardProbeDistance, MovableLayers, QueryTriggerInteraction.Ignore))
        {
            return;
        }

        TrySetMovableTarget(hit.collider, hit.point);
    }

    private void TrySetMovableTarget(Collider hitCollider, Vector3 contactPoint)
    {
        if (hitCollider == null || !IsLayerMovable(hitCollider.gameObject.layer))
        {
            return;
        }

        if (!TryGetMovable(hitCollider, out IGrabMovable movable))
        {
            debugBlockReason = $"No IGrabMovable on {hitCollider.name}";
            return;
        }

        if (!movable.CanGrab(gameObject) || movable.GrabRigidbody == null)
        {
            debugBlockReason = $"IGrabMovable cannot grab: {hitCollider.name}";
            return;
        }

        if (contactedMovable != movable)
        {
            EndGrab();
            ClearDebugTint();
        }

        lastContactTime = Time.time;
        lastContactPoint = contactPoint;
        contactedMovable = movable;
        contactedRigidbody = movable.GrabRigidbody;
        lastMoveDirection = GetMoveDirectionForMode(currentGrabMode);
        debugBlockReason = string.Empty;
    }

    private Vector3 GetForwardProbeOrigin()
    {
        if (characterController != null)
        {
            Bounds bounds = characterController.bounds;
            return new Vector3(bounds.center.x, transform.position.y + ForwardProbeHeight, bounds.center.z);
        }

        return transform.position + Vector3.up * ForwardProbeHeight;
    }

    private Vector3 GetForwardDirection()
    {
        Vector3 direction = new Vector3(transform.forward.x, 0f, transform.forward.z);
        return direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.forward;
    }

    private Vector3 GetMoveDirectionForMode(GrabMoveMode mode)
    {
        return GetGrabAxisDirection();
    }

    private void UpdateGrabMoveState(bool hasMoveInput)
    {
        if (!IsGrabbing)
        {
            EndGrab();
            return;
        }

        if (contactedMovable == null || !contactedMovable.CanGrab(gameObject))
        {
            EndGrab();
            return;
        }

        lastMoveDirection = GetMoveDirectionForMode(currentGrabMode);

        if (!grabStarted)
        {
            contactedMovable.BeginGrab(gameObject, currentGrabMode);
            grabStarted = true;

            if (LogGrabEvents)
            {
                GameDebugger.Log($"Grab start ({currentGrabMode}): {debugContactTarget}", this);
            }
        }

        if (RequireMoveInputToMove && !hasMoveInput)
        {
            return;
        }

        contactedMovable.MoveGrabbed(lastMoveDirection, GetCurrentPlayerMoveSpeed(), currentGrabMode);
    }

    private void UpdatePlayerStateOverride()
    {
        if (stateController == null)
        {
            return;
        }

        if (!IsGrabbing)
        {
            stateController.ClearActionState(this);
            return;
        }

        stateController.RequestActionState(PlayerMoveState.Push, this);
    }

    private void EndGrab()
    {
        if (!grabStarted || contactedMovable == null)
        {
            grabStarted = false;
            return;
        }

        contactedMovable.EndGrab(gameObject);
        grabStarted = false;

        if (LogGrabEvents)
        {
            GameDebugger.Log($"Grab end: {debugContactTarget}", this);
        }
    }

    private void ClearMovableTarget()
    {
        EndGrab();
        contactedMovable = null;
        contactedRigidbody = null;
        ClearDebugTint();
    }

    private void UpdateDebugState(bool grabInputPressed, bool hasRecentContact, bool hasMovableTarget)
    {
        debugGrabInputPressed = grabInputPressed;
        debugMoveInput = input != null ? input.move : Vector2.zero;
        debugHasRecentContact = hasRecentContact;
        debugHasMovableTarget = hasMovableTarget;
        debugGrabHoldTimer = grabHoldTimer;
        debugGrabMode = currentGrabMode;
        debugContactTarget = contactedRigidbody != null ? contactedRigidbody.name : string.Empty;

        if (!grabInputPressed)
        {
            debugBlockReason = "Grab input is not pressed";
        }
        else if (RequireMoveInputToMove && debugMoveInput == Vector2.zero)
        {
            debugBlockReason = "Move input is zero";
        }
        else if (!hasRecentContact)
        {
            debugBlockReason = "No forward IGrabMovable target";
        }
        else if (!hasMovableTarget)
        {
            debugBlockReason = "No valid movable target";
        }
        else if (!IsGrabbing)
        {
            debugBlockReason = "Waiting for hold threshold";
        }
        else
        {
            debugBlockReason = string.Empty;
        }
    }

    private void LogDebugStateIfNeeded()
    {
        if (!LogGrabEvents || debugBlockReason == lastLoggedBlockReason)
        {
            return;
        }

        lastLoggedBlockReason = debugBlockReason;
        GameDebugger.Log($"Grab debug: {debugBlockReason} | input={debugGrabInputPressed}, move={debugMoveInput}, contact={debugHasRecentContact}, target={debugHasMovableTarget}, mode={debugGrabMode}, hold={debugGrabHoldTimer:0.00}, object={debugContactTarget}", this);
    }

    private void UpdateDebugTint(bool hasDebugTarget)
    {
        if (!TintContactTarget || !hasDebugTarget || contactedRigidbody == null)
        {
            ClearDebugTint();
            return;
        }

        if (contactedRigidbody != tintedRigidbody)
        {
            ClearDebugTint();
            tintedRigidbody = contactedRigidbody;
            tintedRenderers = contactedRigidbody.GetComponentsInChildren<Renderer>();
        }

        Color tintColor = IsGrabbing ? MovingTintColor : ContactTintColor;
        for (int i = 0; i < tintedRenderers.Length; i++)
        {
            Renderer targetRenderer = tintedRenderers[i];
            if (targetRenderer == null)
            {
                continue;
            }

            if (debugPropertyBlock == null)
            {
                debugPropertyBlock = new MaterialPropertyBlock();
            }

            targetRenderer.GetPropertyBlock(debugPropertyBlock);
            debugPropertyBlock.SetColor(BaseColorId, tintColor);
            debugPropertyBlock.SetColor(ColorId, tintColor);
            targetRenderer.SetPropertyBlock(debugPropertyBlock);
        }
    }

    private void ClearDebugTint()
    {
        if (tintedRenderers == null)
        {
            return;
        }

        for (int i = 0; i < tintedRenderers.Length; i++)
        {
            if (tintedRenderers[i] != null)
            {
                tintedRenderers[i].SetPropertyBlock(null);
            }
        }

        tintedRenderers = emptyRenderers;
        tintedRigidbody = null;
    }

    private bool TryGetMovable(Collider source, out IGrabMovable movable)
    {
        MonoBehaviour[] behaviours = source.GetComponentsInParent<MonoBehaviour>();
        for (int i = 0; i < behaviours.Length; i++)
        {
            if (behaviours[i] is IGrabMovable candidate)
            {
                movable = candidate;
                return true;
            }
        }

        movable = null;
        return false;
    }

    private bool IsLayerMovable(int layer)
    {
        return (MovableLayers.value & (1 << layer)) != 0;
    }

    private bool HasMoveInput()
    {
        return input != null && input.move.sqrMagnitude > 0.0001f;
    }

    private Vector3 GetGrabAxisDirection()
    {
        if (contactedRigidbody != null)
        {
            Vector3 axis = contactedRigidbody.worldCenterOfMass - transform.position;
            axis.y = 0f;
            if (axis.sqrMagnitude > 0.0001f)
            {
                return axis.normalized;
            }
        }

        return GetForwardDirection();
    }

    private float GetCurrentPlayerMoveSpeed()
    {
        if (!HasMoveInput())
        {
            return 0f;
        }

        float targetSpeed = 0f;
        if (movementController != null)
        {
            targetSpeed = movementController.MoveSpeed * Mathf.Max(0f, movementController.SpeedMultiplier);
        }

        float actualSpeed = 0f;
        if (characterController != null)
        {
            Vector3 velocity = characterController.velocity;
            actualSpeed = new Vector3(velocity.x, 0f, velocity.z).magnitude;
        }

        float playerSpeed = targetSpeed > 0f ? targetSpeed : actualSpeed;
        return GrabMoveSpeed > 0f ? Mathf.Min(playerSpeed, GrabMoveSpeed) : playerSpeed;
    }

    private float GrabInputHoldSeconds => settings != null ? settings.GrabInputHoldSeconds : 0.2f;
    private float GrabbedMoveSpeedMultiplier => settings != null ? settings.GrabbedMoveSpeedMultiplier : 0.5f;
    private float GrabMoveSpeed => settings != null ? settings.GrabMoveSpeed : 1.5f;
    private float ContactGraceSeconds => settings != null ? settings.ContactGraceSeconds : 0.2f;
    private LayerMask MovableLayers => settings != null ? settings.MovableLayers : ~0;
    private bool UseKeyboardShiftFallback => settings == null || settings.UseKeyboardShiftFallback;
    private bool RequireMoveInputToMove => settings == null || settings.RequireMoveInputToMove;
    private float ForwardProbeDistance => settings != null ? settings.ForwardProbeDistance : 0.9f;
    private float ForwardProbeRadius => settings != null ? settings.ForwardProbeRadius : 0.28f;
    private float ForwardProbeHeight => settings != null ? settings.ForwardProbeHeight : 0.9f;
    private bool DrawDebugGizmos => settings == null || settings.DrawDebugGizmos;
    private bool TintContactTarget => settings != null && settings.TintContactTarget;
    private bool LogGrabEvents => settings == null || settings.LogGrabEvents;
    private float GizmoRadius => settings != null ? settings.GizmoRadius : 0.35f;
    private Color ContactGizmoColor => settings != null ? settings.ContactGizmoColor : Color.yellow;
    private Color MovingGizmoColor => settings != null ? settings.MovingGizmoColor : Color.green;
    private Color ContactTintColor => settings != null ? settings.ContactTintColor : new Color(1f, 0.8f, 0.1f, 1f);
    private Color MovingTintColor => settings != null ? settings.MovingTintColor : new Color(0.1f, 1f, 0.3f, 1f);
}
