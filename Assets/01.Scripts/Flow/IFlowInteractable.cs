using UnityEngine;

public interface IFlowInteractable
{
    FlowObjectDefinition FlowObjectDefinition { get; }

    void PublishFlowInteraction(GameObject actor, FlowInteractionType interactionType);
}
