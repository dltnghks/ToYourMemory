using UnityEngine;

[DisallowMultipleComponent]
public sealed class PuzzleInteractable : FlowInteractableBase, IPlayerCharacterInteractable, IMouseInteractable
{
    [SerializeField] private PuzzleController puzzleController;
    [SerializeField] private string interactionPrompt = "퍼즐 풀기";

    public string InteractionPrompt => interactionPrompt;
    public Transform InteractionTransform => transform;
    public PuzzleController PuzzleController => puzzleController;
    private void Awake()
    {
        puzzleController = puzzleController != null ? puzzleController : GetComponent<PuzzleController>();
    }

    public void SetPuzzleController(PuzzleController controller)
    {
        puzzleController = controller;
    }

    public bool CanPlayerInteract(GameObject actor)
    {
        return puzzleController != null && puzzleController.CanOpenPuzzle(actor);
    }

    public void PlayerInteract(GameObject actor)
    {
        if (puzzleController != null && PassesFlowCheck(actor, FlowInteractionType.OpenPuzzle))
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
        if (puzzleController != null && PassesFlowCheck(actor, FlowInteractionType.OpenPuzzle))
        {
            if (puzzleController.OpenPuzzle(actor))
            {
                PublishFlowInteraction(actor, FlowInteractionType.OpenPuzzle);
            }
        }
    }
}
