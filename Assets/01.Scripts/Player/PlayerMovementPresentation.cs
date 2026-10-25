using System.Collections.Generic;
using StarterAssets;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class PlayerMovementPresentation : MonoBehaviour
{
    private ThirdPersonController movement;
    private Transform[] targets = new Transform[0];
    private Vector3[] localPositions = new Vector3[0];
    private Quaternion[] localRotations = new Quaternion[0];
    private bool[] positionOnly = new bool[0];
    private Vector3 previousPosition;
    private Vector3 currentPosition;
    private Quaternion previousRotation;
    private Quaternion currentRotation;

    internal void Initialize(ThirdPersonController controller, Transform thirdPersonTarget, Transform quarterViewTarget)
    {
        RestoreTargets();
        movement = controller;
        List<Transform> roots = new List<Transform>();
        Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] is ParticleSystemRenderer)
            {
                continue;
            }
            AddVisualRoot(renderers[i].transform, roots);
            if (renderers[i] is SkinnedMeshRenderer skinned)
            {
                AddVisualRoot(skinned.rootBone, roots);
            }
        }
        AddVisualRoot(thirdPersonTarget, roots);
        AddVisualRoot(quarterViewTarget, roots);
        targets = roots.ToArray();
        localPositions = new Vector3[targets.Length];
        localRotations = new Quaternion[targets.Length];
        positionOnly = new bool[targets.Length];
        for (int i = 0; i < targets.Length; i++)
        {
            localPositions[i] = targets[i].localPosition;
            localRotations[i] = targets[i].localRotation;
            positionOnly[i] = targets[i] == thirdPersonTarget || targets[i] == quarterViewTarget;
        }
        ResetPresentation();
    }

    internal void BeginPhysicsStep()
    {
        RestoreTargets();
        if (transform.position != currentPosition || transform.rotation != currentRotation)
        {
            ResetPresentation();
        }
        previousPosition = currentPosition;
        previousRotation = currentRotation;
    }

    internal void EndPhysicsStep()
    {
        currentPosition = transform.position;
        currentRotation = transform.rotation;
    }

    public void ResetPresentation()
    {
        RestoreTargets();
        previousPosition = currentPosition = transform.position;
        previousRotation = currentRotation = transform.rotation;
    }

    private void LateUpdate()
    {
        if (movement == null || !movement.isActiveAndEnabled || !Application.isPlaying ||
            transform.position != currentPosition || transform.rotation != currentRotation)
        {
            ResetPresentation();
            return;
        }

        float amount = Mathf.Clamp01((float)((Time.timeAsDouble - Time.fixedTimeAsDouble) / Time.fixedDeltaTime));
        Vector3 position = Vector3.Lerp(previousPosition, currentPosition, amount);
        Quaternion rotation = Quaternion.Slerp(previousRotation, currentRotation, amount);
        for (int i = 0; i < targets.Length; i++)
        {
            if (targets[i] == null)
            {
                continue;
            }
            targets[i].position = position + rotation * Vector3.Scale(localPositions[i], transform.lossyScale);
            if (!positionOnly[i])
            {
                targets[i].rotation = rotation * localRotations[i];
            }
        }
    }

    private void AddVisualRoot(Transform candidate, List<Transform> roots)
    {
        if (candidate == null || candidate == transform || !candidate.IsChildOf(transform))
        {
            return;
        }
        while (candidate.parent != transform)
        {
            candidate = candidate.parent;
        }
        // Rendering interpolation must never move physics bodies or their colliders.
        if (!roots.Contains(candidate) && candidate.GetComponentInChildren<Collider>(true) == null &&
            candidate.GetComponentInChildren<Rigidbody>(true) == null && candidate.GetComponentInChildren<Camera>(true) == null)
        {
            roots.Add(candidate);
        }
    }

    private void RestoreTargets()
    {
        for (int i = 0; i < targets.Length; i++)
        {
            if (targets[i] == null)
            {
                continue;
            }
            targets[i].localPosition = localPositions[i];
            if (!positionOnly[i])
            {
                targets[i].localRotation = localRotations[i];
            }
        }
    }

    private void OnDisable()
    {
        ResetPresentation();
    }
}
