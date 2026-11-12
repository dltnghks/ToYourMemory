using System.Reflection;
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

    [Test]
    public void Opening_SamplesSitPoseClampsAndOverridesGameplayUntilEnded()
    {
        LoloAnimationController controller = CreateController();
        Assert.That(controller.OpeningStandDuration, Is.EqualTo(1.20833337f).Within(0.001f));
        Assert.That(controller.BeginOpening(), Is.True);
        Assert.That(controller.BeginOpening(), Is.False);
        Assert.That(controller.IsOpening, Is.True);
        Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("Armature|Sit"), Is.True);
        Transform[] bones = model.GetComponentsInChildren<Transform>(true);
        Vector3[] seatedPositions = new Vector3[bones.Length];
        Quaternion[] seatedRotations = new Quaternion[bones.Length];
        for (int i = 0; i < bones.Length; i++)
        {
            seatedPositions[i] = bones[i].localPosition;
            seatedRotations[i] = bones[i].localRotation;
        }

        controller.SetOpeningPose(-1f);
        Assert.That(animator.GetCurrentAnimatorStateInfo(0).normalizedTime, Is.EqualTo(0f).Within(0.001f));
        bool poseChanged = false;
        for (int i = 0; i < bones.Length; i++)
        {
            poseChanged |= Vector3.Distance(seatedPositions[i], bones[i].localPosition) > 0.0001f ||
                Quaternion.Angle(seatedRotations[i], bones[i].localRotation) > 0.01f;
        }
        Assert.That(poseChanged, Is.True, "Sit endpoint and standing endpoint must differ on the model.");

        controller.SetOpeningPose(2f);
        Assert.That(animator.GetCurrentAnimatorStateInfo(0).normalizedTime, Is.EqualTo(1f).Within(0.001f));
        animator.SetBool("iswalking", true);
        animator.SetBool("ispushing", true);
        Invoke(controller, "LateUpdate");
        Assert.That(controller.IsSitting, Is.True);
        Assert.That(controller.IsPushing, Is.False);
        Assert.That(animator.GetBool("issitting"), Is.True);
        Assert.That(animator.GetBool("iswalking"), Is.False);
        Assert.That(animator.GetBool("ispushing"), Is.False);
        Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("Armature|Sit"), Is.True);
        Assert.That(animator.GetCurrentAnimatorStateInfo(0).normalizedTime, Is.EqualTo(1f).Within(0.001f));

        controller.EndOpening();
        Assert.That(controller.IsOpening, Is.False);
        Assert.That(controller.IsSitting, Is.False);
        Assert.That(animator.GetBool("issitting"), Is.False);
        Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("Armature|Idle"), Is.True);
    }

    [Test]
    public void Opening_DisableRestoresIdleAndAllowsAnotherOpening()
    {
        LoloAnimationController controller = CreateController();
        Assert.That(controller.BeginOpening(), Is.True);
        controller.enabled = false;
        Invoke(controller, "OnDisable");
        Assert.That(controller.IsOpening, Is.False);
        Assert.That(controller.IsSitting, Is.False);
        Assert.That(animator.GetBool("issitting"), Is.False);
        Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("Armature|Idle"), Is.True);
        controller.enabled = true;
        Assert.That(controller.BeginOpening(), Is.True);
    }

    [Test]
    public void Opening_WithoutAnimatorControllerFailsSafely()
    {
        animator.runtimeAnimatorController = null;
        LoloAnimationController controller = CreateController();
        Assert.That(controller.BeginOpening(), Is.False);
        Assert.That(controller.IsOpening, Is.False);
        controller.SetOpeningPose(0.5f);
        controller.EndOpening();
    }

    private LoloAnimationController CreateController()
    {
        LoloAnimationController controller = model.AddComponent<LoloAnimationController>();
        Invoke(controller, "Awake");
        Invoke(controller, "OnEnable");
        return controller;
    }

    private static void Invoke(object target, string name)
    {
        typeof(LoloAnimationController).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, null);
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
