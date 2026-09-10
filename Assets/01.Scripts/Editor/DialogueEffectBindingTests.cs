using NUnit.Framework;
using UnityEngine;

public sealed class DialogueEffectBindingTests
{
    private GameObject bindingObject;
    private DialogueEffectBinding binding;
    private DialogueEffectBindingTestReceiver receiver;
    private DialogueGroupAsset group;

    [SetUp]
    public void SetUp()
    {
        bindingObject = new GameObject("DialogueEffectBindingTests.Binding");
        binding = bindingObject.AddComponent<DialogueEffectBinding>();
        receiver = bindingObject.AddComponent<DialogueEffectBindingTestReceiver>();
        binding.Configure("dialogue.effect.test", new MonoBehaviour[] { receiver });

        group = ScriptableObject.CreateInstance<DialogueGroupAsset>();
    }

    [TearDown]
    public void TearDown()
    {
        if (bindingObject != null)
        {
            Object.DestroyImmediate(bindingObject);
        }

        if (group != null)
        {
            Object.DestroyImmediate(group);
        }
    }

    [Test]
    public void MatchingEvent_ExecutesReceiverWithDialogueContext()
    {
        DialogueEventDefinition gameEvent = new DialogueEventDefinition
        {
            EventId = "dialogue.effect.test",
            EventType = DialogueEventType.EnableInteraction
        };

        EventBus.Publish(new DialogueEventTriggeredEvent(
            gameEvent,
            group,
            "chapter1.intro.01",
            42,
            DialogueEventTiming.After));

        Assert.AreEqual(1, receiver.ExecutionCount);
        Assert.AreEqual(gameEvent, receiver.LastContext.Event);
        Assert.AreEqual(group, receiver.LastContext.Group);
        Assert.AreEqual("chapter1.intro.01", receiver.LastContext.DialogueId);
        Assert.AreEqual(42, receiver.LastContext.SessionId);
        Assert.AreEqual(DialogueEventTiming.After, receiver.LastContext.Timing);
    }

    [Test]
    public void DifferentEventId_DoesNotExecuteReceiver()
    {
        DialogueEventDefinition gameEvent = new DialogueEventDefinition
        {
            EventId = "dialogue.effect.other"
        };

        EventBus.Publish(new DialogueEventTriggeredEvent(gameEvent, "chapter1.intro.01"));

        Assert.AreEqual(0, receiver.ExecutionCount);
    }
}

public sealed class DialogueEffectBindingTestReceiver : MonoBehaviour, IDialogueEffectReceiver
{
    public int ExecutionCount { get; private set; }
    public DialogueEffectContext LastContext { get; private set; }

    public void Execute(DialogueEffectContext context)
    {
        ExecutionCount++;
        LastContext = context;
    }
}