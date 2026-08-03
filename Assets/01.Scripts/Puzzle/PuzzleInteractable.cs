using UnityEngine;

[DisallowMultipleComponent]
public sealed class PuzzleInteractable : MonoBehaviour, IPlayerCharacterInteractable, IMouseInteractable, IFlowInteractable
{
    [SerializeField] private PuzzleController puzzleController;
    [SerializeField] private string interactionPrompt = "퍼즐 풀기";
    [SerializeField] private string flowObjectId;

    public string InteractionPrompt => interactionPrompt;
    public Transform InteractionTransform => transform;
    public PuzzleController PuzzleController => puzzleController;
    public string FlowObjectId => flowObjectId;

    private void Awake()
    {
        puzzleController = puzzleController != null ? puzzleController : GetComponent<PuzzleController>();
    }

    public void SetPuzzleController(PuzzleController controller)
    {
        puzzleController = controller;
    }

    public void PublishFlowInteraction(GameObject actor, FlowInteractionType interactionType)
    {
        if (string.IsNullOrWhiteSpace(FlowObjectId))
        {
            return;
        }

        EventBus.Publish(new FlowObjectInteractedEvent(
            FlowObjectId,
            interactionType,
            gameObject,
            actor));
    }

    public bool CanPlayerInteract(GameObject actor)
    {
        return puzzleController != null && puzzleController.CanOpenPuzzle(actor);
    }

    public void PlayerInteract(GameObject actor)
    {
        if (puzzleController != null)
        {
            if (puzzleController.OpenPuzzle(actor))
            {
                PublishFlowInteraction(actor, FlowInteractionType.OpenPuzzle);
            }
        }
    }

    public bool CanMouseInteract(GameObject actor)
    {
        return puzzleController != null && puzzleController.CanOpenPuzzle(actor);
    }

    public void MouseInteract(GameObject actor)
    {
        if (puzzleController != null)
        {
            if (puzzleController.OpenPuzzle(actor))
            {
                PublishFlowInteraction(actor, FlowInteractionType.OpenPuzzle);
            }
        }
    }
}
