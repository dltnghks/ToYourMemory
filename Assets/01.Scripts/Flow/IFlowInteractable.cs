using UnityEngine;

public interface IFlowInteractable
{
    string FlowObjectId { get; }

    void PublishFlowInteraction(GameObject actor, FlowInteractionType interactionType);
}
