using StarterAssets;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[RequireComponent(typeof(CharacterController))]
[RequireComponent(typeof(ThirdPersonController))]
[RequireComponent(typeof(PlayerStateController))]
[RequireComponent(typeof(StarterAssetsInputs))]
public sealed class LoloPushController : MonoBehaviour
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    [Header("Grab Move Settings")]
    [SerializeField] private float grabInputHoldSeconds = 0.2f;
    [SerializeField] private float grabbedMoveSpeedMultiplier = 0.5f;
    [SerializeField] private float grabMoveSpeed = 1.5f;
    [SerializeField] private float contactGraceSeconds = 0.2f;
    [SerializeField] private LayerMask movableLayers = ~0;
    [SerializeField] private bool useKeyboardShiftFallback = true;
    [SerializeField] private bool requireMoveInputToMove;
    [SerializeField] private float pullInputThreshold = -0.35f;
    [SerializeField] private float forwardProbeDistance = 0.9f;
    [SerializeField] private float forwardProbeRadius = 0.28f;
    [SerializeField] private float forwardProbeHeight = 0.9f;

    [Header("Debug")]
    [SerializeField] private bool drawDebugGizmos = true;
    [SerializeField] private bool tintContactTarget;
    [SerializeField] private bool logGrabEvents = true;
    [SerializeField] private float gizmoRadius = 0.35f;
    [SerializeField] private Color contactGizmoColor = Color.yellow;
    [SerializeField] private Color movingGizmoColor = Color.green;
    [SerializeField] private Color contactTintColor = new Color(1f, 0.8f, 0.1f, 1f);
    [SerializeField] private Color movingTintColor = new Color(0.1f, 1f, 0.3f, 1f);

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
    public bool IsPulling => IsGrabbing && currentGrabMode == GrabMoveMode.Pull;

    private bool HasActiveContact => contactedMovable != null && Time.time - lastContactTime <= contactGraceSeconds;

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
        bool hasMoveInput = input.move != Vector2.zero;
        currentGrabMode = ResolveGrabMoveMode();

        if (grabInputPressed)
        {
            RefreshForwardMovableTarget();
        }

        bool hasRecentContact = HasActiveContact;
        bool hasMovableTarget = contactedMovable != null && contactedMovable.CanGrab(gameObject) && contactedRigidbody != null;
        bool wantsGrabMove = grabInputPressed && (!requireMoveInputToMove || hasMoveInput) && hasRecentContact && hasMovableTarget;

        grabHoldTimer = wantsGrabMove ? grabHoldTimer + Time.deltaTime : 0f;
        IsGrabbing = wantsGrabMove && grabHoldTimer >= grabInputHoldSeconds;

        movementController.SpeedMultiplier = IsGrabbing ? grabbedMoveSpeedMultiplier : 1.0f;
        UpdatePlayerStateOverride();

        if (!hasRecentContact)
        {
            ClearMovableTarget();
        }

        UpdateDebugState(grabInputPressed, hasRecentContact, hasMovableTarget);
        LogDebugStateIfNeeded();
        UpdateDebugTint(hasRecentContact && hasMovableTarget);
        UpdateGrabMoveState();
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
        TrySetMovableTarget(hit.collider, hit.point, GetMoveDirectionForMode(currentGrabMode));
    }

    private void OnDrawGizmosSelected()
    {
        if (!drawDebugGizmos)
        {
            return;
        }

        Vector3 probeOrigin = GetForwardProbeOrigin();
        Vector3 probeDirection = GetForwardDirection();
        Gizmos.color = contactGizmoColor;
        Gizmos.DrawWireSphere(probeOrigin, forwardProbeRadius);
        Gizmos.DrawLine(probeOrigin, probeOrigin + probeDirection * forwardProbeDistance);
        Gizmos.DrawWireSphere(probeOrigin + probeDirection * forwardProbeDistance, forwardProbeRadius);

        if (contactedRigidbody == null)
        {
            return;
        }

        bool activeContact = Application.isPlaying && HasActiveContact;
        Gizmos.color = IsGrabbing ? movingGizmoColor : contactGizmoColor;
        Gizmos.DrawWireSphere(contactedRigidbody.worldCenterOfMass, gizmoRadius);
        Gizmos.DrawLine(transform.position, contactedRigidbody.worldCenterOfMass);

        if (activeContact)
        {
            Gizmos.DrawSphere(lastContactPoint, gizmoRadius * 0.35f);
            Gizmos.DrawRay(lastContactPoint, lastMoveDirection * gizmoRadius * 2f);
        }
    }

    private bool IsGrabInputPressed()
    {
        if (input != null && input.sprint)
        {
            return true;
        }

#if ENABLE_INPUT_SYSTEM
        return useKeyboardShiftFallback && Keyboard.current != null && Keyboard.current.leftShiftKey.isPressed;
#else
        return false;
#endif
    }

    private GrabMoveMode ResolveGrabMoveMode()
    {
        if (input != null && input.move.y <= pullInputThreshold)
        {
            return GrabMoveMode.Pull;
        }

        return GrabMoveMode.Push;
    }

    private void RefreshForwardMovableTarget()
    {
        Vector3 origin = GetForwardProbeOrigin();
        Vector3 direction = GetForwardDirection();
        if (!Physics.SphereCast(origin, forwardProbeRadius, direction, out RaycastHit hit, forwardProbeDistance, movableLayers, QueryTriggerInteraction.Ignore))
        {
            return;
        }

        TrySetMovableTarget(hit.collider, hit.point, GetMoveDirectionForMode(currentGrabMode));
    }

    private void TrySetMovableTarget(Collider hitCollider, Vector3 contactPoint, Vector3 moveDirection)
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
        lastMoveDirection = moveDirection;
        lastContactPoint = contactPoint;
        contactedMovable = movable;
        contactedRigidbody = movable.GrabRigidbody;
        debugBlockReason = string.Empty;
    }

    private Vector3 GetForwardProbeOrigin()
    {
        if (characterController != null)
        {
            Bounds bounds = characterController.bounds;
            return new Vector3(bounds.center.x, transform.position.y + forwardProbeHeight, bounds.center.z);
        }

        return transform.position + Vector3.up * forwardProbeHeight;
    }

    private Vector3 GetForwardDirection()
    {
        Vector3 direction = new Vector3(transform.forward.x, 0f, transform.forward.z);
        return direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.forward;
    }

    private Vector3 GetMoveDirectionForMode(GrabMoveMode mode)
    {
        Vector3 forward = GetForwardDirection();
        return mode == GrabMoveMode.Pull ? -forward : forward;
    }

    private void UpdateGrabMoveState()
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

            if (logGrabEvents)
            {
                GameDebugger.Log($"Grab start ({currentGrabMode}): {debugContactTarget}", this);
            }
        }

        contactedMovable.MoveGrabbed(lastMoveDirection, grabMoveSpeed, currentGrabMode);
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

        PlayerMoveState nextState = currentGrabMode == GrabMoveMode.Pull ? PlayerMoveState.Pull : PlayerMoveState.Push;
        stateController.RequestActionState(nextState, this);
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

        if (logGrabEvents)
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
        else if (requireMoveInputToMove && debugMoveInput == Vector2.zero)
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
        if (!logGrabEvents || debugBlockReason == lastLoggedBlockReason)
        {
            return;
        }

        lastLoggedBlockReason = debugBlockReason;
        GameDebugger.Log($"Grab debug: {debugBlockReason} | input={debugGrabInputPressed}, move={debugMoveInput}, contact={debugHasRecentContact}, target={debugHasMovableTarget}, mode={debugGrabMode}, hold={debugGrabHoldTimer:0.00}, object={debugContactTarget}", this);
    }

    private void UpdateDebugTint(bool hasDebugTarget)
    {
        if (!tintContactTarget || !hasDebugTarget || contactedRigidbody == null)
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

        Color tintColor = IsGrabbing ? movingTintColor : contactTintColor;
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
        return (movableLayers.value & (1 << layer)) != 0;
    }
}
