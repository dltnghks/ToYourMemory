using UnityEngine;

public sealed class PuzzleContext
{
    public PuzzleContext(PuzzleController controller, GameObject actor)
    {
        Controller = controller;
        Actor = actor;
        Definition = controller != null ? controller.Definition : null;
    }

    public PuzzleController Controller { get; }
    public GameObject Actor { get; }
    public PuzzleDefinition Definition { get; }
}
