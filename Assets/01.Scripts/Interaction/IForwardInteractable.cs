using UnityEngine;

public enum ForwardInteractionMode
{
    Push,
    Pull
}

public interface IForwardInteractable : IInteractionTarget
{
    bool CanForwardInteract(GameObject actor);
    bool IsForwardInteractionCollider(Collider source);
    Rigidbody ForwardInteractionRigidbody { get; }
    void BeginForwardInteraction(GameObject actor, ForwardInteractionMode mode);
    float MoveDuringForwardInteraction(Vector3 direction, float speed, ForwardInteractionMode mode);
    void EndForwardInteraction(GameObject actor);
}
