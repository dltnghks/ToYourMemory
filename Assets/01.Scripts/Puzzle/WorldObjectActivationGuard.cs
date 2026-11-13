using StarterAssets;
using UnityEngine;
using UnityEngine.SceneManagement;

[DisallowMultipleComponent]
public sealed class WorldObjectActivationGuard : MonoBehaviour
{
    [SerializeField] private GameObject activationTarget;
    [SerializeField] private Bounds occupiedBounds = new Bounds(Vector3.zero, Vector3.one);
    [SerializeField] private Transform[] safePoints = new Transform[0];
    [SerializeField] private LayerMask obstacleLayers = ~0;
    [SerializeField, Min(0.001f)] private float clearance = 0.015f;
    [SerializeField, Min(0.01f)] private float groundProbeHeight = 0.5f;
    [SerializeField, Min(0.01f)] private float maximumGroundDrop = 0.75f;
    [SerializeField, Min(0f)] private float maximumGroundRise = 0.1f;

    private readonly Collider[] overlaps = new Collider[64];
    private readonly RaycastHit[] groundHits = new RaycastHit[64];
    private CharacterController cachedPlayer;

    public bool TryPrepareActivation(CharacterController player = null, GameObject[] disappearingObjects = null)
    {
        if (activationTarget == null || occupiedBounds.size.x <= 0f ||
            occupiedBounds.size.y <= 0f || occupiedBounds.size.z <= 0f)
        {
            return false;
        }

        if (activationTarget.activeSelf)
        {
            return true;
        }

        player = player != null ? player : ResolvePlayer();
        if (player == null || !IsPlayerControlled(player) || !player.gameObject.activeInHierarchy ||
            player.gameObject.scene != gameObject.scene || !OverlapsOccupiedBounds(player, player.transform.position))
        {
            return true;
        }

        // Queries must see same-frame changes to the disappearing objects and movable props.
        Physics.SyncTransforms();
        PhysicsScene physics = gameObject.scene.GetPhysicsScene();
        Vector3 destination = Vector3.zero;
        float nearestDistance = float.PositiveInfinity;
        bool found = false;
        foreach (Transform safePoint in safePoints)
        {
            if (safePoint == null ||
                !TryGetSafePosition(physics, player, safePoint.position, disappearingObjects, out Vector3 candidate))
            {
                continue;
            }

            float distance = (candidate - player.transform.position).sqrMagnitude;
            if (distance < nearestDistance)
            {
                found = true;
                nearestDistance = distance;
                destination = candidate;
            }
        }

        if (!found)
        {
            return false;
        }

        ThirdPersonController movement = player.GetComponent<ThirdPersonController>();
        MovementMotor motor = movement != null ? movement.Motor : null;
        if (motor != null && motor.Controlled)
        {
            motor.Teleport(destination, player.transform.rotation);
        }
        else
        {
            player.enabled = false;
            player.transform.position = destination;
            player.enabled = true;
        }
        if (movement != null)
        {
            movement.ResetVerticalVelocity();
        }

        return true;
    }

    private CharacterController ResolvePlayer()
    {
        if (cachedPlayer != null && IsPlayerControlled(cachedPlayer) && cachedPlayer.gameObject.activeInHierarchy &&
            cachedPlayer.gameObject.scene == gameObject.scene)
        {
            return cachedPlayer;
        }

        cachedPlayer = null;
        foreach (GameObject sceneRoot in gameObject.scene.GetRootGameObjects())
        {
            foreach (CharacterController controller in sceneRoot.GetComponentsInChildren<CharacterController>())
            {
                if (IsPlayerControlled(controller) && controller.gameObject.activeInHierarchy &&
                    (controller.CompareTag("Player") || controller.GetComponent<ForwardInteractionController>() != null))
                {
                    cachedPlayer = controller;
                    return cachedPlayer;
                }
            }
        }

        return cachedPlayer;
    }

    private bool TryGetSafePosition(PhysicsScene physics, CharacterController player, Vector3 point,
        GameObject[] disappearingObjects, out Vector3 position)
    {
        position = point;
        int count = physics.Raycast(point + Vector3.up * groundProbeHeight, Vector3.down, groundHits,
            groundProbeHeight + maximumGroundDrop, obstacleLayers, QueryTriggerInteraction.Ignore);
        if (count >= groundHits.Length)
        {
            return false;
        }

        int nearest = -1;
        for (int i = 0; i < count; i++)
        {
            if (!IsIgnored(groundHits[i].collider, player, disappearingObjects) &&
                (nearest < 0 || groundHits[i].distance < groundHits[nearest].distance))
            {
                nearest = i;
            }
        }

        MovementMotor motor = player.GetComponent<ThirdPersonController>()?.Motor;
        float slopeLimit = motor != null && motor.Controlled ? motor.SlopeLimit : player.slopeLimit;
        if (nearest < 0 || groundHits[nearest].normal.y < Mathf.Cos(slopeLimit * Mathf.Deg2Rad) ||
            groundHits[nearest].point.y > point.y + maximumGroundRise)
        {
            return false;
        }

        GetCapsule(player, player.transform.position, out Vector3 bottom, out Vector3 top, out float radius);
        float feet = Mathf.Min(bottom.y, top.y) - radius;
        position.y = groundHits[nearest].point.y + player.transform.position.y - feet + clearance * 2f;
        if (OverlapsOccupiedBounds(player, position))
        {
            return false;
        }

        GetCapsule(player, position, out bottom, out top, out radius);
        count = physics.OverlapCapsule(bottom, top, radius + clearance, overlaps,
            obstacleLayers, QueryTriggerInteraction.Ignore);
        if (count >= overlaps.Length)
        {
            return false;
        }

        for (int i = 0; i < count; i++)
        {
            if (!IsIgnored(overlaps[i], player, disappearingObjects))
            {
                return false;
            }
        }

        return true;
    }

    private bool IsIgnored(Collider collider, CharacterController player, GameObject[] disappearingObjects)
    {
        if (collider.transform.IsChildOf(player.transform))
        {
            return true;
        }

        if (disappearingObjects != null)
        {
            foreach (GameObject target in disappearingObjects)
            {
                if (target != null && collider.transform.IsChildOf(target.transform))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private bool OverlapsOccupiedBounds(CharacterController player, Vector3 position)
    {
        GetCapsule(player, position, out Vector3 bottom, out Vector3 top, out float radius);
        Vector3 scale = transform.lossyScale;
        Vector3 extents = Vector3.Scale(occupiedBounds.extents,
            new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
        Bounds expanded = new Bounds(Vector3.zero, (extents + Vector3.one * (radius + clearance)) * 2f);
        Vector3 center = transform.TransformPoint(occupiedBounds.center);
        Quaternion inverse = Quaternion.Inverse(transform.rotation);
        bottom = inverse * (bottom - center);
        top = inverse * (top - center);
        if (expanded.Contains(bottom) || expanded.Contains(top))
        {
            return true;
        }

        Vector3 segment = top - bottom;
        return segment.sqrMagnitude > 0.000001f &&
            expanded.IntersectRay(new Ray(bottom, segment.normalized), out float distance) &&
            distance <= segment.magnitude;
    }

    private static void GetCapsule(CharacterController player, Vector3 position,
        out Vector3 bottom, out Vector3 top, out float radius)
    {
        Vector3 scale = player.transform.lossyScale;
        MovementMotor motor = player.GetComponent<ThirdPersonController>()?.Motor;
        bool controlled = motor != null && motor.Controlled;
        radius = (controlled ? motor.CapsuleRadius : player.radius) * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
        float halfSegment = Mathf.Max(0f, (controlled ? motor.CapsuleHeight : player.height) * Mathf.Abs(scale.y) * 0.5f - radius);
        Vector3 center = player.transform.TransformPoint(controlled ? motor.CapsuleCenter : player.center) + position - player.transform.position;
        bottom = center - player.transform.up * halfSegment;
        top = center + player.transform.up * halfSegment;
    }

    private static bool IsPlayerControlled(CharacterController player)
    {
        MovementMotor motor = player.GetComponent<ThirdPersonController>()?.Motor;
        return motor != null && motor.Controlled ? !motor.Suspended : player.enabled;
    }

    private void OnDrawGizmosSelected()
    {
        Matrix4x4 previous = Gizmos.matrix;
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireCube(occupiedBounds.center, occupiedBounds.size);
        Gizmos.matrix = previous;
        Gizmos.color = Color.green;
        foreach (Transform point in safePoints)
        {
            if (point != null)
            {
                Gizmos.DrawWireSphere(point.position, 0.13f);
            }
        }
    }
}
