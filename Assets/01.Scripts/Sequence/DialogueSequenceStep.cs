using System;
using UnityEngine;

[CreateAssetMenu(menuName = "ToYourMemory/Sequence/Dialogue Step", fileName = "DialogueStep")]
public sealed class DialogueSequenceStep : SequenceStepAsset
{
    [SerializeField] private DialogueGroupAsset dialogueGroup;

    public DialogueGroupAsset DialogueGroup => dialogueGroup;

    public override void Execute(Action onCompleted)
    {
        if (dialogueGroup == null)
        {
            onCompleted?.Invoke();
            return;
        }

        EventBus.Subscribe<DialogueFinishedEvent>(HandleDialogueFinished);
        EventBus.Publish(new DialogueStartRequestedEvent(dialogueGroup));

        void HandleDialogueFinished(DialogueFinishedEvent eventData)
        {
            if (eventData.Group != dialogueGroup)
            {
                return;
            }

            EventBus.Unsubscribe<DialogueFinishedEvent>(HandleDialogueFinished);
            onCompleted?.Invoke();
        }
    }
}


