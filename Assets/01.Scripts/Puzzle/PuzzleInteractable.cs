using UnityEngine;

[DisallowMultipleComponent]
public sealed class PuzzleInteractable : FlowInteractableBase, IPointerInteractable
{
    [SerializeField] private PuzzleController puzzleController;
    [SerializeField] private string interactionPrompt = "\uD37C\uC990 \uD480\uAE30";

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

    public bool CanPointerInteract(GameObject actor)
    {
        return puzzleController != null && puzzleController.CanOpenPuzzle(actor);
    }

    public void PointerInteract(GameObject actor)
    {
        if (puzzleController != null && PassesFlowCheck(actor, FlowInteractionType.OpenPuzzle)
            && puzzleController.OpenPuzzle(actor))
        {
            PublishFlowInteraction(actor, FlowInteractionType.OpenPuzzle);
        }
    }
}
