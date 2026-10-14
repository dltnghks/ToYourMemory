using UnityEngine;

[DisallowMultipleComponent]
public sealed class SaveableWorldTransform : MonoBehaviour
{
    [SerializeField]
    private string objectId;
    [SerializeField]
    private Transform reference;
    private Rigidbody body;
    private Vector3 lastPosition;
    private Quaternion lastRotation;
    private bool frozen;
    private bool wasKinematic;
    public string ObjectId => objectId;
    public bool IsStable => !gameObject.activeInHierarchy || body == null || body.isKinematic || (body.linearVelocity.sqrMagnitude < 0.0025f && body.angularVelocity.sqrMagnitude < 0.0025f);
    private void Awake()
    {
        body = GetComponent<Rigidbody>();
        lastPosition = transform.position;
        lastRotation = transform.rotation;
    }

    private void LateUpdate()
    {
        if (frozen || !IsStable || (transform.position - lastPosition).sqrMagnitude < 0.0001f && Quaternion.Angle(transform.rotation, lastRotation) < 0.1f)
        {
            return;
        }

        lastPosition = transform.position;
        lastRotation = transform.rotation;
        EventBus.Publish(new SessionProgressChangedEvent());
    }

    public GameSaveData.WorldPose CaptureState()
    {
        return new GameSaveData.WorldPose{objectId = objectId, localPosition = reference != null ? reference.InverseTransformPoint(transform.position) : transform.position, localRotation = reference != null ? Quaternion.Inverse(reference.rotation) * transform.rotation : transform.rotation};
    }

    public void ApplyState(GameSaveData.WorldPose pose)
    {
        Vector3 position = reference != null ? reference.TransformPoint(pose.localPosition) : pose.localPosition;
        Quaternion rotation = reference != null ? reference.rotation * pose.localRotation : pose.localRotation;
        transform.SetPositionAndRotation(position, rotation);
        if (body != null)
        {
            body.position = position;
            body.rotation = rotation;
        }

        lastPosition = position;
        lastRotation = rotation;
    }

    public void SetFrozen(bool value)
    {
        body = body != null ? body : GetComponent<Rigidbody>();
        if (frozen == value)
        {
            return;
        }

        frozen = value;
        if (body == null)
        {
            return;
        }

        if (value)
        {
            wasKinematic = body.isKinematic;
            if (!wasKinematic)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }

            body.isKinematic = true;
        }
        else
        {
            body.isKinematic = wasKinematic;
            if (!wasKinematic)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
                body.Sleep();
            }
        }
    }
}
