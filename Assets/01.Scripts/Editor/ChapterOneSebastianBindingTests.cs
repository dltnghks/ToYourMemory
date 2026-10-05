using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public sealed class ChapterOneSebastianBindingTests
{
    private GameObject flowObject;
    private GameObject actor;
    private ChapterOneDialogueFlow flow;
    private FlowActionKey showAction;

    [SetUp]
    public void SetUp()
    {
        flowObject = new GameObject("SebastianBindingTests");
        flow = flowObject.AddComponent<ChapterOneDialogueFlow>();
        actor = new GameObject("AssignedNPC");
        actor.transform.SetParent(flowObject.transform);
        showAction = ScriptableObject.CreateInstance<FlowActionKey>();
        SerializedObject settings = new SerializedObject(flow);
        settings.FindProperty("sebastian").objectReferenceValue = actor;
        settings.FindProperty("showSebastianAction").objectReferenceValue = showAction;
        settings.ApplyModifiedPropertiesWithoutUndo();
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(flowObject);
        Object.DestroyImmediate(showAction);
    }

    [Test]
    public void AssignedActor_IsConfiguredEvenWithADifferentName()
    {
        InvokeStart();

        Assert.That(actor.GetComponent<ChapterOneSebastianInteractable>(), Is.Not.Null);
        Assert.That(actor.activeSelf, Is.False);
        Assert.That(flow.ExecuteAction(showAction), Is.True);
        Assert.That(actor.activeSelf, Is.True);
    }

    [Test]
    public void AuthoredClickCollider_IsPreservedWithoutAddingASolidCollider()
    {
        GameObject interaction = new GameObject("Interaction");
        interaction.transform.SetParent(actor.transform);
        BoxCollider trigger = interaction.AddComponent<BoxCollider>();
        trigger.isTrigger = true;

        InvokeStart();

        Assert.That(actor.GetComponentsInChildren<Collider>(true), Has.Length.EqualTo(1));
        Assert.That(trigger.isTrigger, Is.True);
        Assert.That(actor.GetComponent<Collider>(), Is.Null);
    }

    [Test]
    public void MissingExplicitBinding_PreservesLegacyNameLookup()
    {
        actor.name = "Sebastian";
        SerializedObject settings = new SerializedObject(flow);
        settings.FindProperty("sebastian").objectReferenceValue = null;
        settings.ApplyModifiedPropertiesWithoutUndo();

        InvokeStart();

        Assert.That(actor.GetComponent<ChapterOneSebastianInteractable>(), Is.Not.Null);
        Assert.That(flow.ExecuteAction(showAction), Is.True);
        Assert.That(actor.activeSelf, Is.True);
    }

    private void InvokeStart()
    {
        typeof(ChapterOneDialogueFlow).GetMethod("Start", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(flow, null);
    }
}
