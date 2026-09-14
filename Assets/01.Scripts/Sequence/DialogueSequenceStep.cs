using System;
using UnityEngine;

[CreateAssetMenu(menuName = "ToYourMemory/Sequence/Dialogue Step", fileName = "DialogueStep")]
public sealed class DialogueSequenceStep : SequenceStepAsset
{
    [SerializeField] private DialogueGroupAsset dialogueGroup;
    [SerializeField] private DialogueRequestPolicy requestPolicy = DialogueRequestPolicy.Queue;

    public DialogueGroupAsset DialogueGroup => dialogueGroup;

    public override void Execute(Action onCompleted)
    {
        if (dialogueGroup == null)
        {
            onCompleted?.Invoke();
            return;
        }

        DialogueManager dialogueManager = GameServices.Dialogue;
        if (dialogueManager == null)
        {
            onCompleted?.Invoke();
            return;
        }

        int expectedSessionId = 0;
        EventBus.Subscribe<DialogueEndedEvent>(HandleDialogueEnded);
        DialoguePlayResult playResult = dialogueManager.RequestPlay(dialogueGroup, requestPolicy);
        if (!playResult.IsAccepted)
        {
            EventBus.Unsubscribe<DialogueEndedEvent>(HandleDialogueEnded);
            onCompleted?.Invoke();
            return;
        }

        expectedSessionId = playResult.SessionId;

        void HandleDialogueEnded(DialogueEndedEvent eventData)
        {
            if (eventData.SessionId != expectedSessionId)
            {
                return;
            }

            EventBus.Unsubscribe<DialogueEndedEvent>(HandleDialogueEnded);
            onCompleted?.Invoke();
        }
    }
}