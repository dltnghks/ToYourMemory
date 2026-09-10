using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public sealed class DialogueSessionTests
{
    private GameObject managerObject;
    private GameObject presenterObject;
    private DialogueManager dialogueManager;
    private DialogueGroupAsset firstGroup;
    private DialogueGroupAsset secondGroup;
    private DialogueGroupAsset thirdGroup;

    [SetUp]
    public void SetUp()
    {
        managerObject = new GameObject("DialogueSessionTests.Manager");
        dialogueManager = managerObject.AddComponent<DialogueManager>();

        presenterObject = new GameObject("DialogueSessionTests.Presenter", typeof(RectTransform));
        FixedDialoguePresenter presenter = presenterObject.AddComponent<FixedDialoguePresenter>();
        presenterObject.SetActive(false);
        dialogueManager.SetPresenter(presenter);

        firstGroup = CreateGroup("first");
        secondGroup = CreateGroup("second");
        thirdGroup = CreateGroup("third");
    }

    [TearDown]
    public void TearDown()
    {
        if (dialogueManager != null)
        {
            dialogueManager.Stop();
        }

        if (managerObject != null)
        {
            Object.DestroyImmediate(managerObject);
        }

        if (presenterObject != null)
        {
            Object.DestroyImmediate(presenterObject);
        }

        Object.DestroyImmediate(firstGroup);
        Object.DestroyImmediate(secondGroup);
        Object.DestroyImmediate(thirdGroup);
    }

    [Test]
    public void Queue_CompletedDialogueStartsNextSessionAndReportsCompletion()
    {
        List<DialogueEndedEvent> endedEvents = new List<DialogueEndedEvent>();
        System.Action<DialogueEndedEvent> handler = endedEvents.Add;
        EventBus.Subscribe(handler);

        try
        {
            DialoguePlayResult firstResult = dialogueManager.RequestPlay(firstGroup);
            DialoguePlayResult secondResult = dialogueManager.RequestPlay(secondGroup);

            Assert.AreEqual(DialoguePlayStatus.Started, firstResult.Status);
            Assert.AreEqual(DialoguePlayStatus.Queued, secondResult.Status);

            dialogueManager.Advance();

            Assert.AreEqual(firstGroup, endedEvents[0].Group);
            Assert.AreEqual(firstResult.SessionId, endedEvents[0].SessionId);
            Assert.AreEqual(DialogueEndReason.Completed, endedEvents[0].Reason);
            Assert.AreEqual(secondGroup, dialogueManager.CurrentGroup);
            Assert.AreEqual(secondResult.SessionId, dialogueManager.CurrentSessionId);
        }
        finally
        {
            EventBus.Unsubscribe(handler);
        }
    }

    [Test]
    public void Interrupt_ReportsInterruptedReasonAndStartsReplacementSession()
    {
        List<DialogueEndedEvent> endedEvents = new List<DialogueEndedEvent>();
        System.Action<DialogueEndedEvent> handler = endedEvents.Add;
        EventBus.Subscribe(handler);

        try
        {
            DialoguePlayResult firstResult = dialogueManager.RequestPlay(firstGroup);
            DialoguePlayResult replacementResult = dialogueManager.RequestPlay(thirdGroup, DialogueRequestPolicy.Interrupt);

            Assert.AreEqual(DialoguePlayStatus.Started, replacementResult.Status);
            Assert.AreEqual(firstResult.SessionId, endedEvents[0].SessionId);
            Assert.AreEqual(DialogueEndReason.Interrupted, endedEvents[0].Reason);
            Assert.AreEqual(thirdGroup, dialogueManager.CurrentGroup);
            Assert.AreEqual(replacementResult.SessionId, dialogueManager.CurrentSessionId);
        }
        finally
        {
            EventBus.Unsubscribe(handler);
        }
    }

    private static DialogueGroupAsset CreateGroup(string groupId)
    {
        DialogueGroupAsset group = ScriptableObject.CreateInstance<DialogueGroupAsset>();
        List<DialogueLineDefinition> lines = new List<DialogueLineDefinition>
        {
            new DialogueLineDefinition
            {
                DialogueId = groupId + ".line",
                GroupId = groupId,
                Text = "Test"
            }
        };
        group.ReplaceData(groupId, DialoguePresentationType.FixedPanel, false, string.Empty, lines);
        return group;
    }
}