using UnityEngine;

public enum ForwardInteractionMode
{
    Push,
    Pull
}

public interface IForwardInteractable : IInteractionTarget
{
    bool CanForwardInteract(GameObject actor);
    Rigidbody ForwardInteractionRigidbody { get; }
    void BeginForwardInteraction(GameObject actor, ForwardInteractionMode mode);
    void MoveDuringForwardInteraction(Vector3 direction, float speed, ForwardInteractionMode mode);
    void EndForwardInteraction(GameObject actor);
}
