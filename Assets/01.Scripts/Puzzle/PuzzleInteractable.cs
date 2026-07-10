using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(PuzzleController))]
public sealed class PuzzleInteractable : MonoBehaviour, IPlayerCharacterInteractable, IMouseInteractable
{
    [SerializeField] private PuzzleController puzzleController;
    [SerializeField] private string interactionPrompt = "퍼즐 풀기";

    public string InteractionPrompt => interactionPrompt;
    public Transform InteractionTransform => transform;

    private void Awake()
    {
        puzzleController = puzzleController != null ? puzzleController : GetComponent<PuzzleController>();
    }

    public bool CanPlayerInteract(GameObject actor)
    {
        return puzzleController != null && puzzleController.CanOpenPuzzle(actor);
    }

    public void PlayerInteract(GameObject actor)
    {
        if (puzzleController != null)
        {
            puzzleController.OpenPuzzle(actor);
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
            puzzleController.OpenPuzzle(actor);
        }
    }
}
