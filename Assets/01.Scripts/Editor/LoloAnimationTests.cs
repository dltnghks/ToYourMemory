using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public sealed class LoloAnimationTests
{
    private GameObject model;
    private Animator animator;

    [SetUp]
    public void SetUp()
    {
        GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/02.Art/Chapter01/Models/Lolo_Player/Lolo_Animation.fbx");
        model = Object.Instantiate(source);
        animator = model.GetComponent<Animator>();
        if (animator == null)
        {
            animator = model.AddComponent<Animator>();
        }

        animator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(
            "Assets/02.Art/Chapter01/Models/Lolo_Player/Lolo_Controller.controller");
        animator.Rebind();
        animator.Update(0f);
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(model);
    }

    [TestCase("issitting", "Armature|Sit", false)]
    [TestCase("ispushing", "Armature|Push", true)]
    public void HeldAction_CompletesEntryWithoutRepeatedlyInterruptingItself(
        string parameter, string stateName, bool shouldLoop)
    {
        animator.SetBool(parameter, true);

        Advance(3f);

        Assert.That(animator.IsInTransition(0), Is.False);
        AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
        Assert.That(state.IsName(stateName), Is.True);
        Assert.That(state.loop, Is.EqualTo(shouldLoop));
        Assert.That(state.normalizedTime, Is.GreaterThan(1f));
    }

    [Test]
    public void Movement_InterruptsSeatedPoseAndRestoresWalking()
    {
        animator.SetBool("issitting", true);
        Advance(2f);

        animator.SetBool("issitting", false);
        animator.SetBool("iswalking", true);
        Advance(0.5f);

        Assert.That(animator.IsInTransition(0), Is.False);
        Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("Armature|Walk"), Is.True);
    }

    [Test]
    public void Push_TakesPriorityAndReturnsToIdleWhenReleased()
    {
        animator.SetBool("issitting", true);
        Advance(2f);

        animator.SetBool("ispushing", true);
        Advance(0.5f);
        Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("Armature|Push"), Is.True);

        animator.SetBool("issitting", false);
        animator.SetBool("ispushing", false);
        Advance(0.5f);
        Assert.That(animator.IsInTransition(0), Is.False);
        Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("Armature|Idle"), Is.True);
    }

    [Test]
    public void Push_ReturnsToWalkingWhenReleasedDuringMovement()
    {
        animator.SetBool("ispushing", true);
        Advance(2f);

        animator.SetBool("ispushing", false);
        animator.SetBool("iswalking", true);
        Advance(0.5f);

        Assert.That(animator.IsInTransition(0), Is.False);
        Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("Armature|Walk"), Is.True);
    }

    private void Advance(float seconds)
    {
        int frames = Mathf.CeilToInt(seconds / 0.02f);
        for (int i = 0; i < frames; i++)
        {
            animator.Update(0.02f);
        }
    }
}
