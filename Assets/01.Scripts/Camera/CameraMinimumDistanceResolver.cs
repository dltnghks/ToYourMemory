using System;
using Unity.Cinemachine;
using UnityEngine;

// Keep the existing component identity while resolving collisions along the selected orbit direction.
[DisallowMultipleComponent]
[RequireComponent(typeof(CinemachineCamera))]
public sealed class CameraMinimumDistanceResolver : CinemachineExtension
{
    private const float ClearanceSkin = 0.005f;

    [SerializeField] private ThirdPersonCameraController controller;

    private RaycastHit[] hits = new RaycastHit[32];
    private Collider[] overlaps = new Collider[16];
    private bool hasPreviousDistance;
    private float previousDistance;
    private float previousTargetDistance;
    private float returnVelocity;
    private float clearTime;
    private CameraFocusPresentation focusPresentation;

    protected override void Awake()
    {
        base.Awake();
        focusPresentation = GetComponent<CameraFocusPresentation>();
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        ResetRecovery();
    }

    private void OnDisable()
    {
        ResetRecovery();
    }

    public override void OnTargetObjectWarped(CinemachineVirtualCameraBase vcam, Transform target, Vector3 positionDelta)
    {
        ResetRecovery();
    }

    protected override void PostPipelineStageCallback(CinemachineVirtualCameraBase vcam,
        CinemachineCore.Stage stage, ref CameraState state, float deltaTime)
    {
        if (stage != CinemachineCore.Stage.Finalize || !Application.isPlaying ||
            controller == null || !controller.isActiveAndEnabled || !controller.IsInitialized)
        {
            return;
        }

        // Extension registration order can differ after prefab instantiation. The focused shot
        // has its own collision check and must not be pulled back toward the player's orbit.
        if (focusPresentation != null && focusPresentation.Weight > 0f)
        {
            ResetRecovery();
            return;
        }

        if (deltaTime < 0f || !vcam.PreviousStateIsValid)
        {
            ResetRecovery();
        }

        Vector3 nativePosition = state.GetFinalPosition();
        controller.GetPreferredCameraPose(out Vector3 preferredPosition, out Vector3 focus);
        Vector3 direction = -controller.OrbitTarget.forward;
        float preferredDistance = Vector3.Distance(preferredPosition, focus);
        if (preferredDistance < 0.01f)
        {
            ResetRecovery();
            return;
        }

        float nativeDistance = Mathf.Clamp(Vector3.Dot(nativePosition - focus, direction), 0f, preferredDistance);
        // Preserve Cinemachine's tracking offset and orientation; smooth only the camera's distance.
        Vector3 collisionFocus = ResolveCollisionFocus(nativePosition - direction * nativeDistance);
        float castDistance = Mathf.Max(preferredDistance, hasPreviousDistance ? previousDistance : 0f) +
            controller.CollisionAnticipationDistance;
        float safeDistance = castDistance;
        float targetDistance = nativeDistance;
        bool isObstructed = false;
        if (TryGetBlockingHit(collisionFocus, direction, castDistance, out RaycastHit hit))
        {
            safeDistance = Mathf.Max(0f, hit.distance - ClearanceSkin);
            float anticipatedDistance = Mathf.Max(0f, safeDistance - controller.CollisionAnticipationDistance);
            targetDistance = Mathf.Min(targetDistance, anticipatedDistance);
            isObstructed = anticipatedDistance < nativeDistance - 0.001f;
        }

        bool obstructionIsClosing = isObstructed &&
            (!hasPreviousDistance || targetDistance < previousTargetDistance - 0.001f);
        clearTime = obstructionIsClosing ? 0f : clearTime + Mathf.Max(0f, deltaTime);
        float distance = SmoothDistance(targetDistance, deltaTime);
        // Wall clearance takes priority when an obstacle moves faster than the smoothing can follow.
        distance = Mathf.Clamp(distance, 0f, safeDistance);
        Vector3 finalPosition = collisionFocus + direction * distance;
        if (!IsCameraVolumeClear(finalPosition))
        {
            finalPosition = nativePosition;
            distance = nativeDistance;
            returnVelocity = 0f;
        }

        state.PositionCorrection += finalPosition - nativePosition;
        previousDistance = distance;
        previousTargetDistance = targetDistance;
        hasPreviousDistance = true;
    }

    private float SmoothDistance(float targetDistance, float deltaTime)
    {
        if (!hasPreviousDistance || deltaTime < 0f)
        {
            returnVelocity = 0f;
            return targetDistance;
        }

        if (targetDistance < previousDistance)
        {
            returnVelocity = 0f;
            float blend = 1f - Mathf.Exp(-controller.CollisionRepositionSpeed * Mathf.Max(0f, deltaTime));
            return Mathf.Lerp(previousDistance, targetDistance, blend);
        }

        if (clearTime < controller.CollisionRecoveryDelay)
        {
            returnVelocity = 0f;
            return previousDistance;
        }

        if (controller.CollisionReturnDamping <= 0f)
        {
            returnVelocity = 0f;
            return targetDistance;
        }

        return Mathf.SmoothDamp(previousDistance, targetDistance, ref returnVelocity,
            controller.CollisionReturnDamping, Mathf.Infinity, Mathf.Max(0f, deltaTime));
    }

    private Vector3 ResolveCollisionFocus(Vector3 focus)
    {
        // Protect the shoulder offset as well as the camera boom with the same collision filter.
        Vector3 origin = controller.OrbitTarget.position;
        Vector3 offset = focus - origin;
        float distance = offset.magnitude;
        if (distance > 0.001f &&
            TryGetBlockingHit(origin, offset / distance, distance, out RaycastHit hit))
        {
            return origin + offset / distance * Mathf.Max(0f, hit.distance - ClearanceSkin);
        }

        return focus;
    }

    private bool TryGetBlockingHit(Vector3 origin, Vector3 direction, float distance, out RaycastHit blockingHit)
    {
        int count;
        while ((count = Physics.SphereCastNonAlloc(origin, controller.CollisionRadius, direction, hits,
            distance, controller.CollisionLayers, QueryTriggerInteraction.Ignore)) == hits.Length)
        {
            Array.Resize(ref hits, hits.Length * 2);
        }

        blockingHit = default;
        float nearestDistance = float.PositiveInfinity;
        for (int i = 0; i < count; i++)
        {
            if (!IsIgnored(hits[i].collider) && hits[i].distance < nearestDistance)
            {
                nearestDistance = hits[i].distance;
                blockingHit = hits[i];
            }
        }

        return blockingHit.collider != null;
    }

    private bool IsCameraVolumeClear(Vector3 position)
    {
        float radius = Mathf.Max(0.01f, controller.CollisionRadius - ClearanceSkin);
        int count;
        while ((count = Physics.OverlapSphereNonAlloc(position, radius, overlaps,
            controller.CollisionLayers, QueryTriggerInteraction.Ignore)) == overlaps.Length)
        {
            Array.Resize(ref overlaps, overlaps.Length * 2);
        }

        for (int i = 0; i < count; i++)
        {
            if (!IsIgnored(overlaps[i]))
            {
                return false;
            }
        }

        return true;
    }

    private bool IsIgnored(Collider collider)
    {
        if (collider == null || collider.CompareTag("Player") ||
            (controller.PlayerRoot != null && collider.transform.IsChildOf(controller.PlayerRoot)))
        {
            return true;
        }

        CameraOccluder occluder = collider.GetComponentInParent<CameraOccluder>();
        return occluder != null && occluder.isActiveAndEnabled && !occluder.BlocksCamera;
    }

    private void ResetRecovery()
    {
        hasPreviousDistance = false;
        previousDistance = 0f;
        previousTargetDistance = 0f;
        returnVelocity = 0f;
        clearTime = float.PositiveInfinity;
    }
}
