using System;
using StarterAssets;
using UnityEngine;
using UnityEngine.Serialization;

[RequireComponent(typeof(Rigidbody))]
public sealed class MovableObject : MonoBehaviour, IForwardInteractable
{
    [SerializeField] private bool canGrab = true;
    [SerializeField] private string interactionPrompt = "Move";
    [FormerlySerializedAs("pushSpeed")]
    [SerializeField] private float grabMoveSpeed = 1.5f;
    [SerializeField] private float stopDamping = 20f;
    [SerializeField] private SoundId slideSoundId = SoundId.ObjectSlide;

    [Header("Grab Interaction")]
    [Tooltip("Colliders that can start a grab. Leave empty to accept all child colliders. Other colliders still provide physical collision.")]
    [SerializeField] private Collider[] interactionColliders = Array.Empty<Collider>();
    [Tooltip("Prevents grabbing when the character's center is at or above the top of the interaction colliders.")]
    [SerializeField] private bool blockInteractionFromAbove;

    private Rigidbody grabRigidbody;
    private MovementMotor movementMotor;
    private Collider[] grabColliders;
    private GameObject currentActor;
    private ForwardInteractionMode currentMode;
    private Vector3 pendingDirection;
    private Vector3 grabOffsetFromActor;
    private float pendingSpeed;
    private bool hasMoveRequest;
    private bool hasGrabOffset;
    private Vector3 lastPhysicsPosition;
    private IDisposable slidePlayback;
    private MovementDustVfx movementDust;
    private MovementDustVfx actorMovementDust;

    public string InteractionPrompt => interactionPrompt;
    public Transform InteractionTransform => transform;
    public Rigidbody ForwardInteractionRigidbody => grabRigidbody;

    private bool CanMove => canGrab && grabRigidbody != null &&
        (!grabRigidbody.isKinematic || (movementMotor != null && movementMotor.Controlled && !movementMotor.Suspended));

    private void Awake()
    {
        grabRigidbody = GetComponent<Rigidbody>();
        movementMotor = GetComponent<MovementMotor>();
        if (movementMotor == null)
        {
            movementMotor = gameObject.AddComponent<MovementMotor>();
        }
        movementMotor.InitializeBody();
        grabColliders = interactionColliders != null && interactionColliders.Length > 0
            ? interactionColliders
            : GetComponentsInChildren<Collider>(true);
        lastPhysicsPosition = grabRigidbody.position;
        movementDust = GetComponent<MovementDustVfx>();
    }

    private void FixedUpdate()
    {
        Vector3 displacement = grabRigidbody.position - lastPhysicsPosition;
        lastPhysicsPosition = grabRigidbody.position;
        displacement.y = 0f;
        bool isMoving = CanMove && currentActor != null && hasMoveRequest &&
            displacement.sqrMagnitude > 0.00000001f && CanPresentMovement();
        UpdateSlideAudio(isMoving && !AudioListener.pause);
        movementDust?.SetMoving(isMoving);
        actorMovementDust?.SetMoving(isMoving);

        if (!CanMove)
        {
            ClearMoveRequest();
            return;
        }

        if (movementMotor != null && movementMotor.Controlled)
        {
            // A paired player motor advances both bodies once per physics step.
            if (movementMotor.Partner == null)
            {
                Vector3 velocity = Vector3.zero;
                if (hasMoveRequest && Time.fixedDeltaTime > 0f)
                {
                    Vector3 direction = pendingDirection.normalized;
                    velocity = direction * (GetMoveDistance(direction) / Time.fixedDeltaTime);
                }

                movementMotor.Step(velocity, Time.fixedDeltaTime);
            }
            return;
        }

        DampHorizontalVelocity();
    }

    private void Update()
    {
        if (!CanPresentMovement())
        {
            StopSlideAudio();
            movementDust?.StopAndClear();
            actorMovementDust?.StopAndClear();
        }
        else if (AudioListener.pause)
        {
            StopSlideAudio();
        }
    }

    private void OnDisable()
    {
        if (movementMotor != null)
        {
            movementMotor.ClearPartner();
            movementMotor.EndControl();
        }
        StopSlideAudio();
        movementDust?.StopAndClear();
        actorMovementDust?.StopAndClear();
        actorMovementDust = null;
        currentActor = null;
        hasGrabOffset = false;
        ClearMoveRequest();
        if (grabRigidbody != null)
        {
            lastPhysicsPosition = grabRigidbody.position;
        }
    }

    private void OnDestroy()
    {
        StopSlideAudio();
        actorMovementDust?.StopAndClear();
    }

    public bool CanForwardInteract(GameObject actor)
    {
        return CanMove && (currentActor == null || currentActor == actor) && CanInteractAtActorHeight(actor);
    }

    public bool IsForwardInteractionCollider(Collider source)
    {
        if (source == null)
        {
            return false;
        }

        if (interactionColliders == null || interactionColliders.Length == 0)
        {
            return true;
        }

        for (int i = 0; i < interactionColliders.Length; i++)
        {
            if (interactionColliders[i] == source)
            {
                return true;
            }
        }

        return false;
    }

    private bool CanInteractAtActorHeight(GameObject actor)
    {
        if (!blockInteractionFromAbove)
        {
            return true;
        }

        if (actor == null || grabColliders == null)
        {
            return false;
        }

        ThirdPersonController actorMovement = actor.GetComponent<ThirdPersonController>();
        MovementMotor actorMotor = actorMovement != null ? actorMovement.Motor : null;
        CharacterController actorController = actor.GetComponent<CharacterController>();
        float actorHeight = actorMotor != null && actorMotor.Controlled
            ? actorMotor.Bounds.center.y
            : actorController != null && actorController.enabled
                ? actorController.bounds.center.y
                : actor.transform.position.y;

        for (int i = 0; i < grabColliders.Length; i++)
        {
            Collider source = grabColliders[i];
            if (source == null || !source.enabled || !source.gameObject.activeInHierarchy ||
                source.attachedRigidbody != grabRigidbody)
            {
                continue;
            }

            if (actorHeight < source.bounds.max.y)
            {
                return true;
            }
        }

        return false;
    }

    public void BeginForwardInteraction(GameObject actor, ForwardInteractionMode mode)
    {
        actorMovementDust?.SetMoving(false);
        currentActor = actor;
        actorMovementDust = actor != null ? actor.GetComponent<MovementDustVfx>() : null;
        currentMode = mode;
        CaptureGrabOffset();
        movementMotor.MaxControlledSpeed = grabMoveSpeed > 0f ? grabMoveSpeed : float.PositiveInfinity;
        movementMotor.BeginControl();
        ThirdPersonController actorMovement = actor != null ? actor.GetComponent<ThirdPersonController>() : null;
        if (actorMovement != null && actorMovement.Motor != null)
        {
            movementMotor.SetPartner(actorMovement.Motor);
        }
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
            ClearMoveRequest();
            return;
        }

        currentMode = mode;
        pendingSpeed = Mathf.Max(0f, speed);
        if (pendingSpeed > 0f)
        {
            movementMotor.MaxControlledSpeed = pendingSpeed;
        }
        pendingDirection = horizontalDirection.normalized;
        // Keep held input across physics steps until the controller sends a stop or releases the grab.
        hasMoveRequest = true;
    }

    public void EndForwardInteraction(GameObject actor)
    {
        if (currentActor == actor)
        {
            movementMotor.ClearPartner();
            movementMotor.EndControl();
            currentActor = null;
        }

        hasGrabOffset = false;
        ClearMoveRequest();
        StopSlideAudio();
        movementDust?.SetMoving(false);
        actorMovementDust?.SetMoving(false);
        actorMovementDust = null;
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

    private bool CanPresentMovement()
    {
        GameManager manager = GameServices.Manager;
        DialogueManager dialogue = GameServices.Dialogue;
        UIManager ui = GameServices.UI;
        return Time.timeScale > 0f &&
            (manager == null || manager.CurrentState == GameState.Playing) &&
            (dialogue == null || !dialogue.IsPlaying) && (ui == null || !ui.HasOpenPopup);
    }

    private void UpdateSlideAudio(bool isSliding)
    {
        if (!isSliding)
        {
            StopSlideAudio();
            return;
        }

        if (slidePlayback == null && slideSoundId != SoundId.None && GameServices.Audio != null)
        {
            slidePlayback = GameServices.Audio.PlayLoop(slideSoundId, transform);
        }
    }

    private void StopSlideAudio()
    {
        slidePlayback?.Dispose();
        slidePlayback = null;
    }
}
