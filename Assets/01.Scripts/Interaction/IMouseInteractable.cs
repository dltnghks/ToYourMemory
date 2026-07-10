using UnityEngine;

public interface IMouseInteractable : IInteractionTarget
{
    bool CanMouseInteract(GameObject actor);
    void MouseInteract(GameObject actor);
}
