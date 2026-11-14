using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(RendererInteractionHighlight))]
public sealed class PuzzleInteractable : FlowInteractableBase, IPointerInteractable
{
    [SerializeField] private PuzzleController puzzleController;
    [SerializeField] private string interactionPrompt = "\uD37C\uC990 \uD480\uAE30";
    [SerializeField] private ChapterId completedTravelChapter;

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

        if (UsesCompletedTravel())
        {
            return GameServices.SceneFlow.CanTravelToChapter(completedTravelChapter);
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
        if (UsesCompletedTravel())
        {
            GameServices.SceneFlow.TryTravelToChapter(completedTravelChapter);
            return;
        }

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

    private bool UsesCompletedTravel()
    {
        SceneFlowManager sceneFlow = GameServices.SceneFlow;
        return completedTravelChapter != ChapterId.None && puzzleController != null && puzzleController.IsSolved &&
            sceneFlow != null && sceneFlow.IsChapterCompleted(sceneFlow.CurrentChapterId);
    }
}
