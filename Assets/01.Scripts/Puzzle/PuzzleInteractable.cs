using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(RendererInteractionHighlight))]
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
        if (GetComponent<RendererInteractionHighlight>() == null)
        {
            gameObject.AddComponent<RendererInteractionHighlight>();
        }
    }

    public void SetPuzzleController(PuzzleController controller)
    {
        puzzleController = controller;
    }

    public bool CanPointerInteract(GameObject actor)
    {
        if (puzzleController == null)
        {
            return false;
        }

        if (puzzleController.CanOpenPuzzle(actor))
        {
            return true;
        }

        FlowSystem flowSystem = GameServices.Flow;
        return flowSystem != null &&
            flowSystem.HasBeforeInteractionResponse(FlowObjectDefinition, FlowInteractionType.OpenPuzzle);
    }

    public void PointerInteract(GameObject actor)
    {
        if (puzzleController == null || !PassesFlowCheck(actor, FlowInteractionType.OpenPuzzle))
        {
            return;
        }

        puzzleController.RequestOpenPuzzle(actor, opened =>
        {
            if (this != null && opened)
            {
                PublishFlowInteraction(actor, FlowInteractionType.OpenPuzzle);
            }
        });
    }
}
