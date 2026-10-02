using UnityEngine;
using UnityEngine.Serialization;

[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(RendererInteractionHighlight))]
public sealed class MovableObject : MonoBehaviour, IForwardInteractable
{
    [SerializeField] private bool canGrab = true;
    [SerializeField] private string interactionPrompt = "Move";
    [FormerlySerializedAs("pushSpeed")]
    [SerializeField] private float grabMoveSpeed = 1.5f;
    [SerializeField] private float stopDamping = 20f;

    private Rigidbody grabRigidbody;
    private GameObject currentActor;
    private ForwardInteractionMode currentMode;
    private Vector3 pendingDirection;
    private Vector3 grabOffsetFromActor;
    private float pendingSpeed;
    private bool hasMoveRequest;
    private bool hasGrabOffset;

    public string InteractionPrompt => interactionPrompt;
    public Transform InteractionTransform => transform;
    public Rigidbody ForwardInteractionRigidbody => grabRigidbody;

    private bool CanMove => canGrab && grabRigidbody != null && !grabRigidbody.isKinematic;

    private void Awake()
    {
        grabRigidbody = GetComponent<Rigidbody>();
        if (GetComponent<RendererInteractionHighlight>() == null)
        {
            gameObject.AddComponent<RendererInteractionHighlight>();
        }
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

        Vector3 direction = pendingDirection.normalized;
        float moveDistance = GetMoveDistance(direction);

        if (moveDistance > 0.0001f)
        {
            grabRigidbody.MovePosition(grabRigidbody.position + direction * moveDistance);
        }

        DampHorizontalVelocity();
        ClearMoveRequest();
    }

    public bool CanForwardInteract(GameObject actor)
    {
        return CanMove && (currentActor == null || currentActor == actor);
    }

    public void BeginForwardInteraction(GameObject actor, ForwardInteractionMode mode)
    {
        currentActor = actor;
        currentMode = mode;
        CaptureGrabOffset();
    }

    public void MoveDuringForwardInteraction(Vector3 direction, float speed, ForwardInteractionMode mode)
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
        pendingSpeed = Mathf.Max(0f, speed);
        pendingDirection = horizontalDirection.normalized;
        hasMoveRequest = true;
    }

    public void EndForwardInteraction(GameObject actor)
    {
        if (currentActor == actor)
        {
            currentActor = null;
        }

        hasGrabOffset = false;
        ClearMoveRequest();
    }

    private float GetMoveDistance(Vector3 direction)
    {
        float intendedDistance = pendingSpeed > 0f ? pendingSpeed * Time.fixedDeltaTime : 0f;
        float attachmentDistance = GetAttachmentMoveDistance(direction);
        return Mathf.Max(attachmentDistance, intendedDistance);
    }

    private float GetAttachmentMoveDistance(Vector3 direction)
    {
        if (currentActor == null)
        {
            return 0f;
        }

        if (!hasGrabOffset)
        {
            CaptureGrabOffset();
            return 0f;
        }

        Vector3 attachedPosition = currentActor.transform.position + grabOffsetFromActor;
        Vector3 attachmentDelta = attachedPosition - grabRigidbody.position;
        attachmentDelta.y = 0f;

        float projectedDistance = Vector3.Dot(attachmentDelta, direction);
        if (projectedDistance <= 0f)
        {
            return 0f;
        }

        float maxDistance = pendingSpeed > 0f ? pendingSpeed * Time.fixedDeltaTime : grabMoveSpeed * Time.fixedDeltaTime;
        return maxDistance > 0f ? Mathf.Min(projectedDistance, maxDistance) : projectedDistance;
    }

    private void CaptureGrabOffset()
    {
        if (currentActor == null)
        {
            hasGrabOffset = false;
            return;
        }

        grabOffsetFromActor = grabRigidbody.position - currentActor.transform.position;
        grabOffsetFromActor.y = 0f;
        hasGrabOffset = true;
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
        pendingSpeed = 0f;
        hasMoveRequest = false;
    }
}
