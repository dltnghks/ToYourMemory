using UnityEngine;
using UnityEngine.Serialization;

[RequireComponent(typeof(Rigidbody))]
public sealed class PushableObject : MonoBehaviour, IGrabMovable
{
    [SerializeField] private bool canGrab = true;
    [FormerlySerializedAs("pushSpeed")]
    [SerializeField] private float grabMoveSpeed = 1.5f;
    [SerializeField] private float stopDamping = 20f;

    private Rigidbody grabRigidbody;
    private GameObject currentActor;
    private GrabMoveMode currentMode;
    private Vector3 pendingDirection;
    private bool hasMoveRequest;

    public Rigidbody GrabRigidbody => grabRigidbody;

    private bool CanMove => canGrab && grabRigidbody != null && !grabRigidbody.isKinematic;

    private void Awake()
    {
        grabRigidbody = GetComponent<Rigidbody>();
    }

    private void FixedUpdate()
    {
        if (!CanMove)
        {
            ClearMoveRequest();
            return;
        }

        if (!hasMoveRequest)
        {
            DampHorizontalVelocity();
            return;
        }

        Vector3 movement = pendingDirection.normalized * grabMoveSpeed * Time.fixedDeltaTime;
        grabRigidbody.MovePosition(grabRigidbody.position + movement);
        DampHorizontalVelocity();
        ClearMoveRequest();
    }

    public bool CanGrab(GameObject actor)
    {
        return CanMove && (currentActor == null || currentActor == actor);
    }

    public void BeginGrab(GameObject actor, GrabMoveMode mode)
    {
        currentActor = actor;
        currentMode = mode;
    }

    public void MoveGrabbed(Vector3 direction, float speed, GrabMoveMode mode)
    {
        if (!CanMove || currentActor == null)
        {
            return;
        }

        Vector3 horizontalDirection = new Vector3(direction.x, 0f, direction.z);
        if (horizontalDirection.sqrMagnitude <= 0.0001f)
        {
            return;
        }

        currentMode = mode;
        grabMoveSpeed = Mathf.Max(0f, speed);
        pendingDirection = horizontalDirection.normalized;
        hasMoveRequest = true;
    }

    public void EndGrab(GameObject actor)
    {
        if (currentActor == actor)
        {
            currentActor = null;
        }

        ClearMoveRequest();
    }

    private void DampHorizontalVelocity()
    {
        Vector3 velocity = grabRigidbody.linearVelocity;
        Vector3 horizontalVelocity = new Vector3(velocity.x, 0f, velocity.z);
        Vector3 dampedHorizontalVelocity = Vector3.Lerp(horizontalVelocity, Vector3.zero, Time.fixedDeltaTime * stopDamping);
        grabRigidbody.linearVelocity = new Vector3(dampedHorizontalVelocity.x, velocity.y, dampedHorizontalVelocity.z);
        grabRigidbody.angularVelocity = Vector3.zero;
    }

    private void ClearMoveRequest()
    {
        pendingDirection = Vector3.zero;
        hasMoveRequest = false;
    }
}
