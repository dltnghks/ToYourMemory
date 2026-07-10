using UnityEngine;

public interface IInteractionTarget
{
    string InteractionPrompt { get; }
    Transform InteractionTransform { get; }
}
