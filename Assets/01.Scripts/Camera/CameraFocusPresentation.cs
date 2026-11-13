using System;
using Unity.Cinemachine;
using UnityEngine;

// Apply after the gameplay collision resolver without changing the player's orbit or zoom.
[DisallowMultipleComponent]
[RequireComponent(typeof(CinemachineCamera))]
public sealed class CameraFocusPresentation : CinemachineExtension
{
    private RaycastHit[] hits = new RaycastHit[32];

    public float Weight { get; set; }
    public Transform FocusTarget { get; set; }
    public Transform IgnoreRoot { get; set; }
    public Vector3 UpDirection { get; set; } = Vector3.up;
    public Vector3 Position { get; set; }
    public float FieldOfView { get; set; } = 45f;

    protected override void PostPipelineStageCallback(CinemachineVirtualCameraBase vcam,
        CinemachineCore.Stage stage, ref CameraState state, float deltaTime)
    {
        if (stage != CinemachineCore.Stage.Finalize || FocusTarget == null || Weight <= 0f)
        {
            return;
        }

        Vector3 direction = FocusTarget.position - Position;
        if (direction.sqrMagnitude < 0.0001f)
        {
            return;
        }

        float blend = Mathf.Clamp01(Weight);
        Vector3 position = Vector3.Lerp(state.GetFinalPosition(), Position, blend);
        position = ResolveObstruction(position);
        Quaternion rotation = Quaternion.Slerp(state.GetFinalOrientation(), Quaternion.LookRotation(direction, UpDirection), blend);
        state.PositionCorrection += position - state.GetFinalPosition();
        state.RawOrientation = rotation;
        state.OrientationCorrection = Quaternion.identity;
        state.Lens.FieldOfView = Mathf.Lerp(state.Lens.FieldOfView, FieldOfView, blend);
    }

    private Vector3 ResolveObstruction(Vector3 position)
    {
        Vector3 offset = position - FocusTarget.position;
        float distance = offset.magnitude;
        if (distance <= 0.01f)
        {
            return position;
        }
        Vector3 direction = offset / distance;
        int count;
        while ((count = Physics.SphereCastNonAlloc(FocusTarget.position, 0.04f, direction, hits,
            distance, 1, QueryTriggerInteraction.Ignore)) == hits.Length)
        {
            Array.Resize(ref hits, hits.Length * 2);
        }
        float safeDistance = distance;
        for (int i = 0; i < count; i++)
        {
            Collider collider = hits[i].collider;
            if (collider == null || collider.CompareTag("Player") ||
                (IgnoreRoot != null && collider.transform.IsChildOf(IgnoreRoot)))
            {
                continue;
            }
            CameraOccluder occluder = collider.GetComponentInParent<CameraOccluder>();
            if (occluder == null || !occluder.isActiveAndEnabled || occluder.BlocksCamera)
            {
                safeDistance = Mathf.Min(safeDistance, Mathf.Max(0f, hits[i].distance - 0.01f));
            }
        }
        return FocusTarget.position + direction * safeDistance;
    }
}
