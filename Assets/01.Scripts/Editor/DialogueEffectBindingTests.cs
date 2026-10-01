using NUnit.Framework;
using UnityEngine;

public sealed class DialogueEffectBindingTests
{
    private GameObject bindingObject;
    private DialogueEffectBinding binding;
    private DialogueEffectBindingTestReceiver receiver;
    private DialogueGroupAsset group;
    private DialogueEventDefinition configuredEvent;

    [SetUp]
    public void SetUp()
    {
        bindingObject = new GameObject("DialogueEffectBindingTests.Binding");
        binding = bindingObject.AddComponent<DialogueEffectBinding>();
        receiver = bindingObject.AddComponent<DialogueEffectBindingTestReceiver>();
        configuredEvent = ScriptableObject.CreateInstance<DialogueEventDefinition>();
        configuredEvent.ReplaceData("dialogue.effect.test", DialogueEventType.EnableInteraction,
            null, null, string.Empty, string.Empty, string.Empty);
        binding.Configure(configuredEvent, new MonoBehaviour[] { receiver });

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

        if (configuredEvent != null)
        {
            Object.DestroyImmediate(configuredEvent);
        }
    }

    [Test]
    public void MatchingEvent_ExecutesReceiverWithDialogueContext()
    {
        DialogueEventDefinition gameEvent = configuredEvent;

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
    public void DifferentEventDefinition_DoesNotExecuteReceiver()
    {
        DialogueEventDefinition gameEvent = ScriptableObject.CreateInstance<DialogueEventDefinition>();
        gameEvent.ReplaceData("dialogue.effect.other", DialogueEventType.EnableInteraction,
            null, null, string.Empty, string.Empty, string.Empty);
        try
        {
            EventBus.Publish(new DialogueEventTriggeredEvent(gameEvent, "chapter1.intro.01"));
            Assert.AreEqual(0, receiver.ExecutionCount);
        }
        finally
        {
            Object.DestroyImmediate(gameEvent);
        }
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