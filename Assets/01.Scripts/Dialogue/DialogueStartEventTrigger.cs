using UnityEngine;

[DisallowMultipleComponent]
public sealed class DialogueStartEventTrigger : MonoBehaviour
{
    [SerializeField] private DialogueGroupAsset dialogueGroup;
    [SerializeField] private DialogueRequestPolicy requestPolicy = DialogueRequestPolicy.Queue;
    [SerializeField] private bool triggerOnStart;

    public DialogueGroupAsset DialogueGroup => dialogueGroup;

    private void Start()
    {
        if (triggerOnStart)
        {
            Trigger();
        }
    }

    public void Trigger()
    {
        if (dialogueGroup == null)
        {
            Debug.LogWarning("Cannot trigger dialogue without a DialogueGroupAsset.", this);
            return;
        }

        EventBus.Publish(new DialogueStartRequestedEvent(dialogueGroup, requestPolicy));
    }
}