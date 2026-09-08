using UnityEngine;

public interface IPointerInteractable : IInteractionTarget
{
    bool CanPointerInteract(GameObject actor);
    void PointerInteract(GameObject actor);
}
