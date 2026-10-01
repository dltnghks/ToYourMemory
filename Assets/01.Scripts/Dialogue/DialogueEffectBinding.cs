using System;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class DialogueEffectBinding : MonoBehaviour
{
    [SerializeField] private DialogueEventDefinition eventDefinition;
    [SerializeField] private MonoBehaviour[] receivers = Array.Empty<MonoBehaviour>();
    [SerializeField] private EventSequenceAsset sequence;

    private bool hasLoggedInvalidReceiver;

    public DialogueEventDefinition EventDefinition => eventDefinition;
    public EventSequenceAsset Sequence => sequence;

    private void OnEnable()
    {
        EventBus.Subscribe<DialogueEventTriggeredEvent>(HandleDialogueEventTriggered);
    }

    private void OnDisable()
    {
        EventBus.Unsubscribe<DialogueEventTriggeredEvent>(HandleDialogueEventTriggered);
    }

    public void Configure(DialogueEventDefinition bindingEvent, MonoBehaviour[] effectReceivers, EventSequenceAsset eventSequence = null)
    {
        eventDefinition = bindingEvent;
        receivers = effectReceivers ?? Array.Empty<MonoBehaviour>();
        sequence = eventSequence;
    }

    public bool TryGetConfigurationError(out string error)
    {
        if (eventDefinition == null)
        {
            error = "Event Definition is required.";
            return true;
        }

        MonoBehaviour[] configuredReceivers = receivers ?? Array.Empty<MonoBehaviour>();
        bool hasReceiver = false;
        for (int i = 0; i < configuredReceivers.Length; i++)
        {
            MonoBehaviour receiver = configuredReceivers[i];
            if (receiver == null)
            {
                error = "Receiver entries cannot be empty.";
                return true;
            }

            if (!(receiver is IDialogueEffectReceiver))
            {
                error = receiver.GetType().Name + " must implement IDialogueEffectReceiver.";
                return true;
            }

            hasReceiver = true;
        }

        if (!hasReceiver && sequence == null)
        {
            error = "Assign at least one Receiver or an Event Sequence.";
            return true;
        }

        error = string.Empty;
        return false;
    }

    [ContextMenu("Validate Dialogue Effect Binding")]
    private void ValidateBinding()
    {
        if (TryGetConfigurationError(out string error))
        {
            Debug.LogWarning("Dialogue effect binding is invalid: " + error, this);
        }
        else
        {
            Debug.Log("Dialogue effect binding is valid.", this);
        }
    }

    private void HandleDialogueEventTriggered(DialogueEventTriggeredEvent eventData)
    {
        if (eventDefinition == null || eventData.Event != eventDefinition)
        {
            return;
        }

        DialogueEffectContext context = new DialogueEffectContext(
            eventData.Event,
            eventData.Group,
            eventData.DialogueId,
            eventData.SessionId,
            eventData.Timing);

        ExecuteReceivers(context);
        PlaySequence();
    }

    private void ExecuteReceivers(DialogueEffectContext context)
    {
        MonoBehaviour[] configuredReceivers = receivers ?? Array.Empty<MonoBehaviour>();
        for (int i = 0; i < configuredReceivers.Length; i++)
        {
            MonoBehaviour receiver = configuredReceivers[i];
            if (receiver is IDialogueEffectReceiver effectReceiver)
            {
                effectReceiver.Execute(context);
                continue;
            }

            if (!hasLoggedInvalidReceiver)
            {
                Debug.LogWarning("Dialogue effect binding contains a receiver that does not implement IDialogueEffectReceiver.", this);
                hasLoggedInvalidReceiver = true;
            }
        }
    }

    private void PlaySequence()
    {
        if (sequence == null)
        {
            return;
        }

        SequenceRunner sequenceRunner = GameServices.Sequence;
        if (sequenceRunner == null || !sequenceRunner.Play(sequence))
        {
            Debug.LogWarning("Dialogue effect sequence could not be started.", this);
        }
    }
}