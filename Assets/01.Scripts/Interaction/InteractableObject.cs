using UnityEngine;

[DisallowMultipleComponent]
public sealed class InteractableObject : MonoBehaviour, IPlayerCharacterInteractable, IMouseInteractable
{
    [SerializeField] private string interactionPrompt = "조사하기";
    [SerializeField] private bool canInteract = true;
    [SerializeField] private bool disableAfterInteract;
    [SerializeField] private GameObject activateOnInteract;
    [SerializeField] private GameObject deactivateOnInteract;

    public string InteractionPrompt => interactionPrompt;
    public Transform InteractionTransform => transform;

    public bool CanPlayerInteract(GameObject actor)
    {
        return canInteract && isActiveAndEnabled;
    }

    public void PlayerInteract(GameObject actor)
    {
        ExecuteInteraction(actor, "Player");
    }

    public bool CanMouseInteract(GameObject actor)
    {
        return canInteract && isActiveAndEnabled;
    }

    public void MouseInteract(GameObject actor)
    {
        ExecuteInteraction(actor, "Mouse");
    }

    private void ExecuteInteraction(GameObject actor, string source)
    {
        if (!canInteract || !isActiveAndEnabled)
        {
            return;
        }

        if (activateOnInteract != null)
        {
            activateOnInteract.SetActive(true);
        }

        if (deactivateOnInteract != null)
        {
            deactivateOnInteract.SetActive(false);
        }

        if (disableAfterInteract)
        {
            canInteract = false;
        }

        GameDebugger.Log($"{source} interact: {name}", this);
    }
}
