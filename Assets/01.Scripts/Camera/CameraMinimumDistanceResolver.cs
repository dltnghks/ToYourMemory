using System;
using Unity.Cinemachine;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(CinemachineCamera))]
public sealed class CameraMinimumDistanceResolver : CinemachineExtension
{
    private const float ClearanceSkin = 0.005f;
    private const float ReleaseMargin = 0.05f;

    [SerializeField] private ThirdPersonCameraController controller;

    private RaycastHit[] hits = new RaycastHit[32];
    private Collider[] overlaps = new Collider[16];
    private bool hasPreviousPosition;
    private bool isRecovering;
    private bool hasSearchPose;
    private Vector3 previousPosition;
    private float selectedYaw;
    private float selectedElevation;
    private float selectedDistance;
    private float selectedPreferredDistance;
    private float clearTime;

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

        if (deltaTime < 0f || !vcam.PreviousStateIsValid)
        {
            ResetRecovery();
        }

        Vector3 origin = controller.OrbitTarget.position;
        Vector3 nativePosition = state.GetFinalPosition();
        controller.GetPreferredCameraPose(out Vector3 preferredPosition, out Vector3 focus);
        Vector3 preferredOffset = preferredPosition - origin;
        float preferredDistance = preferredOffset.magnitude;
        if (preferredDistance < 0.01f)
        {
            ResetRecovery();
            return;
        }

        float minimumDistance = Mathf.Min(controller.MinimumCollisionDistance, preferredDistance);
        float nativeDistance = Vector3.Distance(origin, nativePosition);
        float releaseDistance = Mathf.Min(preferredDistance, minimumDistance + ReleaseMargin);
        bool nativeIsClear = nativeDistance + 0.001f >= (isRecovering ? releaseDistance : minimumDistance) &&
            IsPositionClear(origin, nativePosition);
        if (isRecovering && nativeIsClear)
        {
            clearTime += Mathf.Max(0f, deltaTime);
            if (clearTime >= controller.CollisionRecoveryDelay)
            {
                isRecovering = false;
                hasSearchPose = false;
            }
        }
        else if (!nativeIsClear)
        {
            isRecovering = true;
            clearTime = 0f;
        }

        Vector3 resolvedPosition = nativePosition;
        if (isRecovering)
        {
            Vector3 preferredDirection = preferredOffset / preferredDistance;
            if (!TryFindPosition(origin, preferredDirection, preferredDistance, minimumDistance,
                nativePosition, out resolvedPosition))
            {
                // Keep Cinemachine's collision-safe close position when no comfortable pose fits.
                resolvedPosition = nativePosition;
                hasSearchPose = false;
            }
        }

        Vector3 finalPosition = SmoothPosition(origin, resolvedPosition, nativePosition, deltaTime);
        state.PositionCorrection += finalPosition - nativePosition;
        if ((finalPosition - nativePosition).sqrMagnitude > 0.000001f)
        {
            Vector3 direction = focus - finalPosition;
            if (direction.sqrMagnitude > 0.000001f)
            {
                Quaternion orientation = Quaternion.LookRotation(direction, state.ReferenceUp);
                state.OrientationCorrection = Quaternion.Inverse(state.RawOrientation) * orientation;
            }
        }

        previousPosition = finalPosition;
        hasPreviousPosition = true;
    }

    private bool TryFindPosition(Vector3 origin, Vector3 preferredDirection, float preferredDistance,
        float minimumDistance, Vector3 nativePosition, out Vector3 position)
    {
        Vector3 pathStart = hasPreviousPosition ? previousPosition : nativePosition;
        bool checkPath = IsCameraVolumeClear(pathStart);
        if (!checkPath && hasPreviousPosition)
        {
            pathStart = nativePosition;
            checkPath = IsCameraVolumeClear(pathStart);
        }

        if (hasSearchPose)
        {
            float distance = Mathf.Clamp(selectedDistance + preferredDistance - selectedPreferredDistance,
                minimumDistance, preferredDistance);
            Vector3 previousCandidate = GetCandidate(origin, preferredDirection, distance,
                selectedYaw, selectedElevation);
            if (IsCandidateClear(origin, previousCandidate, pathStart, checkPath))
            {
                selectedDistance = distance;
                selectedPreferredDistance = preferredDistance;
                position = previousCandidate;
                return true;
            }
        }

        position = nativePosition;
        float bestScore = float.PositiveInfinity;
        float step = Mathf.Max(5f, controller.CollisionSearchStep);
        int yawSteps = Mathf.CeilToInt(controller.CollisionSearchYaw / step);
        int elevationSteps = Mathf.CeilToInt(controller.CollisionSearchElevation / step);
        for (int distanceIndex = 0; distanceIndex < 3; distanceIndex++)
        {
            float distance = Mathf.Lerp(preferredDistance, minimumDistance, distanceIndex * 0.5f);
            for (int elevationIndex = 0; elevationIndex <= elevationSteps; elevationIndex++)
            {
                float elevation = Mathf.Min(elevationIndex * step, controller.CollisionSearchElevation);
                for (int yawIndex = -yawSteps; yawIndex <= yawSteps; yawIndex++)
                {
                    float yaw = Mathf.Clamp(yawIndex * step, -controller.CollisionSearchYaw, controller.CollisionSearchYaw);
                    Vector3 candidate = GetCandidate(origin, preferredDirection, distance, yaw, elevation);
                    float score = Mathf.Abs(yaw) / 90f + elevation / 60f +
                        (preferredDistance - distance) / preferredDistance * 0.5f;
                    if (hasPreviousPosition)
                    {
                        score += Vector3.Distance(previousPosition, candidate) / preferredDistance * 0.25f;
                    }

                    if (score >= bestScore || !IsCandidateClear(origin, candidate, pathStart, checkPath))
                    {
                        continue;
                    }

                    bestScore = score;
                    position = candidate;
                    selectedYaw = yaw;
                    selectedElevation = elevation;
                    selectedDistance = distance;
                    selectedPreferredDistance = preferredDistance;
                }
            }
        }

        hasSearchPose = !float.IsPositiveInfinity(bestScore);
        return hasSearchPose;
    }

    private static Vector3 GetCandidate(Vector3 origin, Vector3 preferredDirection, float distance,
        float yaw, float elevation)
    {
        Vector3 horizontal = Vector3.ProjectOnPlane(preferredDirection, Vector3.up);
        if (horizontal.sqrMagnitude < 0.000001f)
        {
            horizontal = Vector3.back;
        }

        float baseElevation = Mathf.Asin(Mathf.Clamp(preferredDirection.y, -1f, 1f)) * Mathf.Rad2Deg;
        float angle = Mathf.Clamp(baseElevation + elevation, -80f, 80f) * Mathf.Deg2Rad;
        horizontal = Quaternion.AngleAxis(yaw, Vector3.up) * horizontal.normalized;
        Vector3 direction = horizontal * Mathf.Cos(angle) + Vector3.up * Mathf.Sin(angle);
        return origin + direction * distance;
    }

    private Vector3 SmoothPosition(Vector3 origin, Vector3 desiredPosition, Vector3 nativePosition, float deltaTime)
    {
        if (!hasPreviousPosition || deltaTime < 0f)
        {
            return desiredPosition;
        }

        Vector3 startPosition = GetSafeStartPosition(nativePosition, desiredPosition);
        Vector3 previousOffset = startPosition - origin;
        Vector3 desiredOffset = desiredPosition - origin;
        float previousDistance = previousOffset.magnitude;
        float desiredDistance = desiredOffset.magnitude;
        // The comfortable minimum selects the goal; it must not bypass interpolation.
        float blend = 1f - Mathf.Exp(-controller.CollisionRepositionSpeed * Mathf.Max(0f, deltaTime));
        Vector3 linearStep = Vector3.Lerp(startPosition, desiredPosition, blend);
        if (previousDistance > 0.0001f && desiredDistance > 0.0001f)
        {
            Vector3 direction = Vector3.Slerp(previousOffset / previousDistance, desiredOffset / desiredDistance, blend);
            float distance = Mathf.Lerp(previousDistance, desiredDistance, blend);
            Vector3 arcStep = origin + direction.normalized * distance;
            if (IsCameraVolumeClear(arcStep) && IsPathClear(startPosition, arcStep))
            {
                return arcStep;
            }
        }

        // A blocked arc can still have a safe straight or sliding step. Never jump to the goal.
        return MoveAlongSurface(startPosition, linearStep);
    }

    private Vector3 GetSafeStartPosition(Vector3 nativePosition, Vector3 desiredPosition)
    {
        if (IsCameraVolumeClear(previousPosition))
        {
            return previousPosition;
        }

        // A newly enabled or moving obstacle can cover the last camera pose.
        // Exit its volume at the collision boundary before smoothing toward the new goal.
        Vector3 anchor = IsCameraVolumeClear(nativePosition) ? nativePosition : desiredPosition;
        if (!IsCameraVolumeClear(anchor))
        {
            return nativePosition;
        }

        Vector3 boundary = ClipMovement(anchor, previousPosition, out _);
        return IsCameraVolumeClear(boundary) ? boundary : anchor;
    }

    private Vector3 MoveAlongSurface(Vector3 start, Vector3 desiredPosition)
    {
        Vector3 clipped = ClipMovement(start, desiredPosition, out RaycastHit hit);
        if (hit.collider != null)
        {
            Vector3 slide = Vector3.ProjectOnPlane(desiredPosition - clipped, hit.normal);
            Vector3 slid = ClipMovement(clipped, clipped + slide, out _);
            if (IsCameraVolumeClear(slid) && IsPathClear(start, slid))
            {
                return slid;
            }
        }

        return IsCameraVolumeClear(clipped) ? clipped : start;
    }

    private Vector3 ClipMovement(Vector3 start, Vector3 end, out RaycastHit hit)
    {
        if (!TryGetBlockingHit(start, end, out hit))
        {
            return end;
        }

        Vector3 offset = end - start;
        float distance = offset.magnitude;
        float allowedDistance = Mathf.Clamp(hit.distance - ClearanceSkin, 0f, distance);
        return distance > 0.0001f ? start + offset / distance * allowedDistance : start;
    }

    private bool IsCandidateClear(Vector3 origin, Vector3 position, Vector3 pathStart, bool checkPath)
    {
        return IsPositionClear(origin, position) && (!checkPath || IsPathClear(pathStart, position));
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

    private bool IsPositionClear(Vector3 origin, Vector3 position)
    {
        if (!IsCameraVolumeClear(position))
        {
            return false;
        }

        Vector3 offset = position - origin;
        float distance = offset.magnitude;
        if (distance < 0.01f)
        {
            return false;
        }

        // The target may be close to the floor, so use a sight ray instead of a camera-sized sphere here.
        int count;
        while ((count = Physics.RaycastNonAlloc(origin, offset / distance, hits, distance,
            controller.CollisionLayers, QueryTriggerInteraction.Ignore)) == hits.Length)
        {
            Array.Resize(ref hits, hits.Length * 2);
        }

        for (int i = 0; i < count; i++)
        {
            if (!IsIgnored(hits[i].collider))
            {
                return false;
            }
        }

        return true;
    }

    private bool IsPathClear(Vector3 start, Vector3 end)
    {
        return !TryGetBlockingHit(start, end, out _);
    }

    private bool TryGetBlockingHit(Vector3 start, Vector3 end, out RaycastHit blockingHit)
    {
        blockingHit = default;
        Vector3 offset = end - start;
        float distance = offset.magnitude;
        if (distance < 0.001f)
        {
            return false;
        }

        float radius = Mathf.Max(0.01f, controller.CollisionRadius - ClearanceSkin);
        int count;
        while ((count = Physics.SphereCastNonAlloc(start, radius, offset / distance, hits, distance,
            controller.CollisionLayers, QueryTriggerInteraction.Ignore)) == hits.Length)
        {
            Array.Resize(ref hits, hits.Length * 2);
        }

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

    private bool IsIgnored(Collider collider)
    {
        return collider == null || collider.CompareTag("Player") ||
            (controller.PlayerRoot != null && collider.transform.IsChildOf(controller.PlayerRoot));
    }

    private void ResetRecovery()
    {
        hasPreviousPosition = false;
        isRecovering = false;
        hasSearchPose = false;
        clearTime = 0f;
    }
}
