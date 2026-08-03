using UnityEngine;

public abstract class FlowInteractableBase : MonoBehaviour, IFlowInteractable
{
    [SerializeField] private FlowObjectDefinition flowObjectDefinition;

    public FlowObjectDefinition FlowObjectDefinition => flowObjectDefinition;

    protected bool PassesFlowCheck(GameObject actor, FlowInteractionType interactionType)
    {
        if (FlowObjectDefinition == null)
        {
            return true;
        }

        FlowSystem flowSystem = GameServices.Flow;
        return flowSystem == null || flowSystem.TryCheckInteraction(
            FlowObjectDefinition, interactionType, gameObject, actor) == FlowCheckResult.Proceed;
    }

    public void PublishFlowInteraction(GameObject actor, FlowInteractionType interactionType)
    {
        if (FlowObjectDefinition == null) return;
        EventBus.Publish(new FlowObjectInteractedEvent(FlowObjectDefinition, interactionType, gameObject, actor));
    }
}
