using System;
using System.Collections.Generic;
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
    private Collider[] grabColliders;
    private GameObject currentActor;
    private ForwardInteractionMode currentMode;
    private Collider[] physicalColliders;
    private readonly RaycastHit[] movementHits = new RaycastHit[32];
    private readonly List<CollisionPair> collisionPairs = new List<CollisionPair>();
    private bool hasMoveRequest;
    private Vector3 lastPhysicsPosition;
    private IDisposable slidePlayback;
    private MovementDustVfx movementDust;
    private MovementDustVfx actorMovementDust;

    public string InteractionPrompt => interactionPrompt;
    public Transform InteractionTransform => transform;
    public Rigidbody ForwardInteractionRigidbody => grabRigidbody;

    private bool CanMove => isActiveAndEnabled && canGrab && grabRigidbody != null && !grabRigidbody.isKinematic;

    private void Awake()
    {
        grabRigidbody = GetComponent<Rigidbody>();
        grabColliders = interactionColliders != null && interactionColliders.Length > 0
            ? interactionColliders
            : GetComponentsInChildren<Collider>(true);
        physicalColliders = GetComponentsInChildren<Collider>(true);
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
        StopSlideAudio();
        movementDust?.StopAndClear();
        actorMovementDust?.StopAndClear();
        actorMovementDust = null;
        currentActor = null;
        RestoreActorCollisions();
        ClearMoveRequest();
        if (grabRigidbody != null)
        {
            lastPhysicsPosition = grabRigidbody.position;
        }
    }

    private void OnDestroy()
    {
        RestoreActorCollisions();
        StopSlideAudio();
        actorMovementDust?.StopAndClear();
    }

    public bool CanForwardInteract(GameObject actor)
    {
        return actor != null && CanMove && (currentActor == null || currentActor == actor) && CanInteractAtActorHeight(actor);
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

        CharacterController actorController = actor.GetComponent<CharacterController>();
        float actorHeight = actorController != null && actorController.enabled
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
        if (!CanForwardInteract(actor))
        {
            return;
        }
        actorMovementDust?.SetMoving(false);
        currentActor = actor;
        actorMovementDust = actor != null ? actor.GetComponent<MovementDustVfx>() : null;
        currentMode = mode;
        IgnoreActorCollisions(actor);
    }

    public float MoveDuringForwardInteraction(Vector3 direction, float speed, ForwardInteractionMode mode)
    {
        if (!CanMove || currentActor == null)
        {
            ClearMoveRequest();
            return 0f;
        }

        Vector3 horizontalDirection = new Vector3(direction.x, 0f, direction.z);
        hasMoveRequest = horizontalDirection.sqrMagnitude > 0.0001f && speed > 0f;
        if (!hasMoveRequest)
        {
            return 0f;
        }

        currentMode = mode;
        float resolvedSpeed = grabMoveSpeed > 0f ? Mathf.Min(speed, grabMoveSpeed) : speed;
        float distance = GetMoveDistance(horizontalDirection.normalized, resolvedSpeed * Time.fixedDeltaTime);
        if (distance <= 0.0001f)
        {
            return 0f;
        }

        Vector3 before = grabRigidbody.position;
        grabRigidbody.MovePosition(before + horizontalDirection.normalized * distance);
        DampHorizontalVelocity();
        return Mathf.Clamp(Vector3.Dot(grabRigidbody.position - before, horizontalDirection.normalized), 0f, distance);
    }

    public void EndForwardInteraction(GameObject actor)
    {
        if (currentActor != actor)
        {
            return;
        }
        currentActor = null;
        RestoreActorCollisions();
        ClearMoveRequest();
        StopSlideAudio();
        movementDust?.SetMoving(false);
        actorMovementDust?.SetMoving(false);
        actorMovementDust = null;
    }

    private float GetMoveDistance(Vector3 direction, float distance)
    {
        const float skin = 0.001f;
        foreach (Collider source in physicalColliders)
        {
            if (source == null || !source.enabled || source.isTrigger ||
                !source.gameObject.activeInHierarchy || source.attachedRigidbody != grabRigidbody)
            {
                continue;
            }

            Bounds bounds = source.bounds;
            Vector3 extents = Vector3.Max(bounds.extents - Vector3.one * skin, Vector3.one * skin);
            int count = Physics.BoxCastNonAlloc(bounds.center, extents, direction, movementHits,
                Quaternion.identity, distance + skin, ~0, QueryTriggerInteraction.Ignore);
            if (count >= movementHits.Length)
            {
                return 0f;
            }
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = movementHits[i];
                Collider obstacle = hit.collider;
                if (obstacle == null || obstacle.attachedRigidbody == grabRigidbody ||
                    obstacle.transform.IsChildOf(currentActor.transform) ||
                    Physics.GetIgnoreLayerCollision(source.gameObject.layer, obstacle.gameObject.layer) ||
                    Physics.GetIgnoreCollision(source, obstacle) || Vector3.Dot(direction, hit.normal) >= -0.01f)
                {
                    continue;
                }
                distance = Mathf.Min(distance, Mathf.Max(0f, hit.distance - skin));
            }
        }
        return distance;
    }

    private void IgnoreActorCollisions(GameObject actor)
    {
        RestoreActorCollisions();
        Collider[] actorColliders = actor.GetComponentsInChildren<Collider>(true);
        foreach (Collider actorCollider in actorColliders)
        {
            foreach (Collider objectCollider in physicalColliders)
            {
                if (actorCollider == null || objectCollider == null || actorCollider.isTrigger ||
                    objectCollider.isTrigger || objectCollider.attachedRigidbody != grabRigidbody)
                {
                    continue;
                }
                collisionPairs.Add(new CollisionPair(actorCollider, objectCollider));
                Physics.IgnoreCollision(actorCollider, objectCollider, true);
            }
        }
    }

    private void RestoreActorCollisions()
    {
        foreach (CollisionPair pair in collisionPairs)
        {
            pair.Restore();
        }
        collisionPairs.Clear();
    }

    private readonly struct CollisionPair
    {
        private readonly Collider actor;
        private readonly Collider target;
        private readonly bool previouslyIgnored;

        public CollisionPair(Collider actor, Collider target)
        {
            this.actor = actor;
            this.target = target;
            previouslyIgnored = Physics.GetIgnoreCollision(actor, target);
        }

        public void Restore()
        {
            if (actor != null && target != null)
            {
                Physics.IgnoreCollision(actor, target, previouslyIgnored);
            }
        }
    }

    private void DampHorizontalVelocity()
    {
        Vector3 velocity = grabRigidbody.linearVelocity;
        Vector3 horizontalVelocity = new Vector3(velocity.x, 0f, velocity.z);
        Vector3 dampedHorizontalVelocity = currentActor != null ? Vector3.zero :
            Vector3.Lerp(horizontalVelocity, Vector3.zero, Time.fixedDeltaTime * stopDamping);
        grabRigidbody.linearVelocity = new Vector3(dampedHorizontalVelocity.x, velocity.y, dampedHorizontalVelocity.z);
        grabRigidbody.angularVelocity = Vector3.zero;
    }

    private void ClearMoveRequest()
    {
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
