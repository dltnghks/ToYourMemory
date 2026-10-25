using StarterAssets;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[RequireComponent(typeof(CharacterController))]
[RequireComponent(typeof(ThirdPersonController))]
[RequireComponent(typeof(PlayerStateController))]
[RequireComponent(typeof(StarterAssetsInputs))]
public sealed class ForwardInteractionController : MonoBehaviour
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly RaycastHit[] ForwardProbeHits = new RaycastHit[32];
    private static readonly Collider[] ForwardOverlapHits = new Collider[32];

    [SerializeField] private ForwardInteractionSettings settings;

    [Header("Debug State")]
    [SerializeField] private bool debugGrabInputPressed;
    [SerializeField] private Vector2 debugMoveInput;
    [SerializeField] private bool debugHasRecentContact;
    [SerializeField] private bool debugHasMovableTarget;
    [SerializeField] private ForwardInteractionMode debugGrabMode;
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
    private IForwardInteractable contactedMovable;
    private Rigidbody contactedRigidbody;
    private Collider contactedCollider;
    private Vector3 lastMoveDirection;
    private Vector3 lastContactPoint;
    private Vector3 lockedGrabDirection;
    private bool grabStarted;
    private bool hasLockedGrabDirection;
    private ForwardInteractionMode currentGrabMode;
    private string lastLoggedBlockReason;
    private bool forwardInteractionHeld;

    public bool IsGrabbing { get; private set; }
    public bool IsMovingObject { get; private set; }
    public bool IsPushing => IsGrabbing && currentGrabMode == ForwardInteractionMode.Push;
    public bool IsPulling => IsGrabbing && currentGrabMode == ForwardInteractionMode.Pull;
    internal float GrabMoveSpeedLimit => GrabMoveSpeed;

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
        currentGrabMode = ForwardInteractionMode.Push;
    }

    private void Update()
    {
        UpdateDebugTint(IsGrabbing || HasActiveContact);
    }

    internal void PrepareMovement(float deltaTime)
    {
        bool grabInputPressed = IsForwardInteractionPressed();
        bool hasMoveInput = HasMoveInput();
        bool wasGrabbing = IsGrabbing;

        if (!grabInputPressed || !CanPlayerGrab())
        {
            ClearMovableTarget();
        }
        else if (!grabStarted)
        {
            bool hasForwardTarget = RefreshForwardMovableTarget();
            if (!hasForwardTarget && !HasActiveContact)
            {
                ClearMovableTarget();
            }
        }

        bool hasRecentContact = HasActiveContact || grabStarted;
        bool hasMovableTarget = contactedMovable != null && contactedRigidbody != null &&
            contactedMovable.CanForwardInteract(gameObject) && IsTargetInGrabReach();
        IsGrabbing = grabInputPressed && CanPlayerGrab() && hasRecentContact && hasMovableTarget;
        grabHoldTimer = IsGrabbing ? grabHoldTimer + deltaTime : 0f;

        if (IsGrabbing && !wasGrabbing)
        {
            LockGrabDirectionToTarget();
        }
        else if (!IsGrabbing)
        {
            ClearMovableTarget();
        }

        ConfigureGrabMovement();
        if (!IsGrabbing || !hasMoveInput || !TryGetGrabMoveDirection(out lastMoveDirection))
        {
            IsMovingObject = false;
        }
        UpdateGrabMoveState();
        UpdatePlayerStateOverride();
        UpdateDebugState(grabInputPressed, hasRecentContact, hasMovableTarget);
        LogDebugStateIfNeeded();
    }

    internal Vector3 MoveGrabbedObject(Vector3 displacement, float deltaTime)
    {
        bool hasDirection = TryGetGrabMoveDirection(out Vector3 direction);
        UpdatePlayerStateOverride();
        if (!hasDirection || displacement.sqrMagnitude <= 0.00000001f)
        {
            contactedMovable.MoveDuringForwardInteraction(Vector3.zero, 0f, currentGrabMode);
            IsMovingObject = false;
            return Vector3.zero;
        }

        float requestedDistance = Mathf.Max(0f, Vector3.Dot(displacement, direction));
        float allowedDistance = movementController.GetAllowedGrabDistance(direction, requestedDistance, contactedRigidbody);
        float objectDistance = contactedMovable.MoveDuringForwardInteraction(direction, allowedDistance / deltaTime, currentGrabMode);
        lastMoveDirection = direction;
        return direction * objectDistance;
    }

    internal void CompleteGrabMovement(Vector3 requestedDisplacement, Vector3 actualDisplacement, float deltaTime)
    {
        float objectDistance = requestedDisplacement.magnitude;
        Vector3 direction = objectDistance > 0f ? requestedDisplacement / objectDistance : Vector3.zero;
        float actorDistance = Mathf.Clamp(Vector3.Dot(actualDisplacement, direction), 0f, objectDistance);
        if (objectDistance > actorDistance + 0.0001f)
        {
            contactedMovable.MoveDuringForwardInteraction(-direction, (objectDistance - actorDistance) / deltaTime, currentGrabMode);
        }

        IsMovingObject = actorDistance > 0.0001f;
        if (!CanPlayerGrab() || !IsTargetInGrabReach())
        {
            IsGrabbing = false;
            ClearMovableTarget();
            UpdatePlayerStateOverride();
        }
    }

    private bool CanPlayerGrab()
    {
        return movementController != null && movementController.isActiveAndEnabled &&
            movementController.Grounded && !movementController.IsSliding &&
            !movementController.IsJumping && !movementController.IsMovementBlocked;
    }

    private bool IsTargetInGrabReach()
    {
        if (contactedCollider == null || !contactedCollider.enabled ||
            !contactedCollider.gameObject.activeInHierarchy ||
            !contactedMovable.IsForwardInteractionCollider(contactedCollider))
        {
            return false;
        }

        Vector3 origin = GetForwardProbeOrigin();
        Vector3 closest = contactedCollider.ClosestPoint(origin);
        float tolerance = characterController != null ? Mathf.Max(0.001f, characterController.skinWidth) : 0.01f;
        if ((closest - origin).sqrMagnitude > Mathf.Pow(ForwardProbeDistance + ForwardProbeRadius + tolerance, 2f))
        {
            return false;
        }
        if (characterController != null && characterController.bounds.min.y >= contactedCollider.bounds.max.y - tolerance)
        {
            return false;
        }

        Vector3 toTarget = closest - transform.position;
        toTarget.y = 0f;
        if (toTarget.sqrMagnitude <= 0.0001f)
        {
            toTarget = contactedCollider.bounds.center - transform.position;
            toTarget.y = 0f;
        }
        return toTarget.sqrMagnitude > 0.0001f &&
            Vector3.Dot(GetForwardDirection(), toTarget.normalized) >= Mathf.Cos(ForwardProbeAngle * 0.5f * Mathf.Deg2Rad);
    }

    private void OnDisable()
    {
        forwardInteractionHeld = false;
        IsGrabbing = false;
        IsMovingObject = false;
        grabHoldTimer = 0f;
        lastContactTime = float.NegativeInfinity;
        ClearGrabDirectionLock();
        ClearMovableTarget();

        if (movementController != null)
        {
            movementController.ClearGrabMovementConstraint();
        }

        if (stateController != null)
        {
            stateController.ClearActionState(this);
        }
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

#if ENABLE_INPUT_SYSTEM
    public void OnForwardInteract(InputValue value)
    {
        forwardInteractionHeld = value.isPressed;
    }
#endif

    private bool IsForwardInteractionPressed()
    {
        return forwardInteractionHeld;
    }

    private bool RefreshForwardMovableTarget()
    {
        Vector3 origin = GetForwardProbeOrigin();
        Vector3 direction = GetForwardDirection();
        int hitCount = Physics.SphereCastNonAlloc(origin, ForwardProbeRadius, direction, ForwardProbeHits, ForwardProbeDistance, MovableLayers, QueryTriggerInteraction.Ignore);
        if (hitCount <= 0)
        {
            return RefreshNearbyForwardMovableTarget(origin, direction);
        }

        int bestHitIndex = -1;
        float bestDistance = float.PositiveInfinity;
        for (int i = 0; i < hitCount; i++)
        {
            Collider hitCollider = ForwardProbeHits[i].collider;
            if (hitCollider == null || IsSelfCollider(hitCollider) || !TryGetMovable(hitCollider, out IForwardInteractable movable))
            {
                continue;
            }

            if (!movable.CanForwardInteract(gameObject) || movable.ForwardInteractionRigidbody == null)
            {
                continue;
            }

            float hitDistance = ForwardProbeHits[i].distance;
            if (hitDistance < bestDistance)
            {
                bestDistance = hitDistance;
                bestHitIndex = i;
            }
        }

        if (bestHitIndex < 0)
        {
            debugBlockReason = "No forward IForwardInteractable target";
            return RefreshNearbyForwardMovableTarget(origin, direction);
        }

        RaycastHit bestHit = ForwardProbeHits[bestHitIndex];
        return TrySetMovableTarget(bestHit.collider, bestHit.point);
    }

    private bool RefreshNearbyForwardMovableTarget(Vector3 origin, Vector3 forward)
    {
        float radius = ForwardProbeDistance + ForwardProbeRadius;
        int hitCount = Physics.OverlapSphereNonAlloc(origin, radius, ForwardOverlapHits, MovableLayers, QueryTriggerInteraction.Ignore);
        if (hitCount <= 0)
        {
            debugBlockReason = "No forward IForwardInteractable target";
            return false;
        }

        Collider bestCollider = null;
        Vector3 bestPoint = Vector3.zero;
        float bestScore = float.NegativeInfinity;
        float minimumForwardDot = Mathf.Cos(ForwardProbeAngle * 0.5f * Mathf.Deg2Rad);

        for (int i = 0; i < hitCount; i++)
        {
            Collider hitCollider = ForwardOverlapHits[i];
            if (hitCollider == null || IsSelfCollider(hitCollider) || !TryGetMovable(hitCollider, out IForwardInteractable movable))
            {
                continue;
            }

            if (!movable.CanForwardInteract(gameObject) || movable.ForwardInteractionRigidbody == null)
            {
                continue;
            }

            Vector3 closestPoint = hitCollider.ClosestPoint(origin);
            Vector3 toCandidate = closestPoint - transform.position;
            toCandidate.y = 0f;
            if (toCandidate.sqrMagnitude <= 0.0001f)
            {
                toCandidate = hitCollider.bounds.center - transform.position;
                toCandidate.y = 0f;
            }

            if (toCandidate.sqrMagnitude <= 0.0001f)
            {
                continue;
            }

            float forwardDot = Vector3.Dot(forward, toCandidate.normalized);
            if (forwardDot < minimumForwardDot)
            {
                continue;
            }

            float distance = toCandidate.magnitude;
            float score = forwardDot * 2f - distance;
            if (score > bestScore)
            {
                bestScore = score;
                bestCollider = hitCollider;
                bestPoint = closestPoint;
            }
        }

        if (bestCollider == null)
        {
            debugBlockReason = "No forward IForwardInteractable target";
            return false;
        }

        return TrySetMovableTarget(bestCollider, bestPoint);
    }

    private bool TrySetMovableTarget(Collider hitCollider, Vector3 contactPoint)
    {
        if (hitCollider == null || !IsLayerMovable(hitCollider.gameObject.layer))
        {
            return false;
        }

        if (!TryGetMovable(hitCollider, out IForwardInteractable movable))
        {
            debugBlockReason = $"No IForwardInteractable on {hitCollider.name}";
            return false;
        }

        if (!movable.CanForwardInteract(gameObject) || movable.ForwardInteractionRigidbody == null)
        {
            debugBlockReason = $"IForwardInteractable cannot grab: {hitCollider.name}";
            return false;
        }

        if (contactedMovable != movable)
        {
            EndForwardInteraction();
            ClearDebugTint();
        }

        lastContactTime = Time.time;
        lastContactPoint = contactPoint;
        contactedMovable = movable;
        contactedRigidbody = movable.ForwardInteractionRigidbody;
        contactedCollider = hitCollider;
        lastMoveDirection = GetMoveDirectionForMode(currentGrabMode);
        debugBlockReason = string.Empty;
        return true;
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

    private Vector3 GetMoveDirectionForMode(ForwardInteractionMode mode)
    {
        return GetGrabAxisDirection();
    }

    private void UpdateGrabMoveState()
    {
        if (!IsGrabbing)
        {
            EndForwardInteraction();
            return;
        }

        if (contactedMovable == null || !contactedMovable.CanForwardInteract(gameObject))
        {
            EndForwardInteraction();
            return;
        }

        lastMoveDirection = GetMoveDirectionForMode(currentGrabMode);

        if (!grabStarted)
        {
            contactedMovable.BeginForwardInteraction(gameObject, currentGrabMode);
            grabStarted = true;

            if (LogGrabEvents)
            {
                GameDebugger.Log($"Grab start ({currentGrabMode}): {debugContactTarget}", this);
            }
        }

    }

    private void ConfigureGrabMovement()
    {
        if (movementController == null)
        {
            return;
        }

        if (!IsGrabbing)
        {
            movementController.ClearGrabMovementConstraint();
            return;
        }

        movementController.ApplyGrabMovementConstraint(
            GrabbedMoveSpeedMultiplier,
            GetGrabAxisDirection(),
            MoveAxisInputThreshold);
    }

    private void LockGrabDirectionToTarget()
    {
        Vector3 targetDirection = GetRawGrabAxisDirection();
        lockedGrabDirection = SnapDirectionToCameraCardinal(targetDirection);
        hasLockedGrabDirection = lockedGrabDirection.sqrMagnitude > 0.0001f;

        if (hasLockedGrabDirection && movementController != null)
        {
            movementController.FaceDirectionImmediate(lockedGrabDirection);
        }
    }

    private void ClearGrabDirectionLock()
    {
        lockedGrabDirection = Vector3.zero;
        hasLockedGrabDirection = false;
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

        stateController.RequestActionState(currentGrabMode == ForwardInteractionMode.Pull ? PlayerMoveState.Pull : PlayerMoveState.Push, this);
    }

    private void EndForwardInteraction()
    {
        IsMovingObject = false;
        if (!grabStarted || contactedMovable == null)
        {
            grabStarted = false;
            return;
        }

        contactedMovable.EndForwardInteraction(gameObject);
        grabStarted = false;

        if (LogGrabEvents)
        {
            GameDebugger.Log($"Grab end: {debugContactTarget}", this);
        }
    }

    private void ClearMovableTarget()
    {
        EndForwardInteraction();
        contactedMovable = null;
        contactedRigidbody = null;
        contactedCollider = null;
        ClearGrabDirectionLock();
        ClearDebugTint();

        if (movementController != null)
        {
            movementController.ClearGrabMovementConstraint();
        }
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
            debugBlockReason = string.Empty;
        }
        else if (RequireMoveInputToMove && debugMoveInput == Vector2.zero)
        {
            debugBlockReason = "Move input is zero";
        }
        else if (!hasRecentContact)
        {
            debugBlockReason = "No forward IForwardInteractable target";
        }
        else if (!hasMovableTarget)
        {
            debugBlockReason = "No valid movable target";
        }
        else if (HasMoveInput() && !IsMoveInputAlongGrabAxis())
        {
            debugBlockReason = "Move input is not aligned with grab axis";
        }
        else
        {
            debugBlockReason = string.Empty;
        }
    }

    private void LogDebugStateIfNeeded()
    {
        if (!LogGrabEvents || string.IsNullOrEmpty(debugBlockReason) || debugBlockReason == lastLoggedBlockReason)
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

    private bool TryGetMovable(Collider source, out IForwardInteractable movable)
    {
        MonoBehaviour[] behaviours = source.GetComponentsInParent<MonoBehaviour>();
        for (int i = 0; i < behaviours.Length; i++)
        {
            if (behaviours[i] is IForwardInteractable candidate)
            {
                if (!candidate.IsForwardInteractionCollider(source))
                {
                    movable = null;
                    return false;
                }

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

    private bool IsSelfCollider(Collider source)
    {
        return source != null && source.transform.IsChildOf(transform);
    }

    private bool HasMoveInput()
    {
        return input != null && input.move.sqrMagnitude > 0.0001f;
    }

    private bool TryGetGrabMoveDirection(out Vector3 moveDirection)
    {
        moveDirection = Vector3.zero;
        Vector3 grabAxis = GetGrabAxisDirection();
        Vector3 inputDirection = GetWorldMoveInputDirection();
        if (inputDirection.sqrMagnitude <= 0.0001f)
        {
            return !RequireMoveInputToMove;
        }

        float alignment = Vector3.Dot(inputDirection, grabAxis);
        if (Mathf.Abs(alignment) < MoveAxisInputThreshold)
        {
            return false;
        }

        moveDirection = alignment < 0.0f ? -grabAxis : grabAxis;
        currentGrabMode = alignment < 0.0f ? ForwardInteractionMode.Pull : ForwardInteractionMode.Push;
        return true;
    }

    private bool IsMoveInputAlongGrabAxis()
    {
        return TryGetGrabMoveDirection(out _);
    }

    private Vector3 GetWorldMoveInputDirection()
    {
        return movementController != null ? movementController.GetWorldMoveInputDirection() : Vector3.zero;
    }

    private Vector3 GetGrabAxisDirection()
    {
        if (hasLockedGrabDirection)
        {
            return lockedGrabDirection;
        }

        return GetRawGrabAxisDirection();
    }

    private Vector3 GetRawGrabAxisDirection()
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

    private Vector3 SnapDirectionToCameraCardinal(Vector3 direction)
    {
        direction.y = 0f;
        if (direction.sqrMagnitude <= 0.0001f)
        {
            return GetForwardDirection();
        }

        direction.Normalize();
        float yaw = movementController != null ? movementController.GetMovementReferenceYaw() : transform.eulerAngles.y;
        Vector3 cameraForward = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
        Vector3 cameraRight = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
        cameraForward.y = 0f;
        cameraRight.y = 0f;
        cameraForward.Normalize();
        cameraRight.Normalize();

        Vector3 bestDirection = cameraForward;
        float bestDot = Vector3.Dot(direction, cameraForward);
        EvaluateCardinal(-cameraForward, direction, ref bestDirection, ref bestDot);
        EvaluateCardinal(cameraRight, direction, ref bestDirection, ref bestDot);
        EvaluateCardinal(-cameraRight, direction, ref bestDirection, ref bestDot);
        return bestDirection;
    }

    private static void EvaluateCardinal(Vector3 candidate, Vector3 direction, ref Vector3 bestDirection, ref float bestDot)
    {
        float candidateDot = Vector3.Dot(direction, candidate);
        if (candidateDot <= bestDot)
        {
            return;
        }

        bestDot = candidateDot;
        bestDirection = candidate;
    }

    private float GrabInputHoldSeconds => settings != null ? settings.GrabInputHoldSeconds : 0.2f;
    private float GrabbedMoveSpeedMultiplier => settings != null ? settings.GrabbedMoveSpeedMultiplier : 0.5f;
    private float GrabMoveSpeed => settings != null ? settings.GrabMoveSpeed : 1.5f;
    private float ContactGraceSeconds => settings != null ? settings.ContactGraceSeconds : 0.2f;
    private LayerMask MovableLayers => settings != null ? settings.MovableLayers : ~0;
    private bool RequireMoveInputToMove => settings == null || settings.RequireMoveInputToMove;
    private float MoveAxisInputThreshold => settings != null ? Mathf.Clamp01(settings.MoveAxisInputThreshold) : 0.25f;
    private float ForwardProbeDistance => settings != null ? settings.ForwardProbeDistance : 0.9f;
    private float ForwardProbeRadius => settings != null ? settings.ForwardProbeRadius : 0.28f;
    private float ForwardProbeHeight => settings != null ? settings.ForwardProbeHeight : 0.9f;
    private float ForwardProbeAngle => settings != null ? Mathf.Clamp(settings.ForwardProbeAngle, 1f, 180f) : 120f;
    private bool DrawDebugGizmos => settings == null || settings.DrawDebugGizmos;
    private bool TintContactTarget => settings != null && settings.TintContactTarget;
    private bool LogGrabEvents => settings == null || settings.LogGrabEvents;
    private float GizmoRadius => settings != null ? settings.GizmoRadius : 0.35f;
    private Color ContactGizmoColor => settings != null ? settings.ContactGizmoColor : Color.yellow;
    private Color MovingGizmoColor => settings != null ? settings.MovingGizmoColor : Color.green;
    private Color ContactTintColor => settings != null ? settings.ContactTintColor : new Color(1f, 0.8f, 0.1f, 1f);
    private Color MovingTintColor => settings != null ? settings.MovingTintColor : new Color(0.1f, 1f, 0.3f, 1f);
}
