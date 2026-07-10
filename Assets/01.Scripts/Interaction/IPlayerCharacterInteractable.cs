using UnityEngine;

public interface IPlayerCharacterInteractable : IInteractionTarget
{
    bool CanPlayerInteract(GameObject actor);
    void PlayerInteract(GameObject actor);
}
