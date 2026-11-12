using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

[Category("CH1")]
public sealed class ChapterOpeningPresentationTests
{
    private const string PlayerPath = "Assets/04.Prefabs/Chapter01/CH01_Player.prefab";
    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
    private GameObject player;
    private ChapterOpeningPresentation opening;
    private LoloAnimationController animationController;
    private ThirdPersonCameraController cameraController;
    private Animator animator;
    private bool cameraInitialized;

    [SetUp]
    public void SetUp()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPath);
        Assert.That(prefab, Is.Not.Null);
        player = Object.Instantiate(prefab);
        opening = player.GetComponentInChildren<ChapterOpeningPresentation>(true);
        cameraController = player.GetComponentInChildren<ThirdPersonCameraController>(true);
        animationController = player.GetComponentInChildren<LoloAnimationController>(true);
        Assert.That(opening, Is.Not.Null);
        Assert.That(cameraController, Is.Not.Null);
        Assert.That(animationController, Is.Not.Null);
        animator = animationController.GetComponent<Animator>();
        Assert.That(animator, Is.Not.Null);
        animator.Rebind();
        animator.Update(0f);
        Invoke(animationController, "Awake");
        Invoke(animationController, "OnEnable");
        Invoke(cameraController, "Awake");
        Invoke(cameraController, "OnEnable");
        cameraInitialized = true;
    }

    [TearDown]
    public void TearDown()
    {
        if (opening != null)
        {
            opening.Cancel();
        }
        if (cameraInitialized && cameraController != null)
        {
            Invoke(cameraController, "OnDisable");
        }
        if (player != null)
        {
            Object.DestroyImmediate(player);
        }
    }

    [Test]
    public void PlayerPrefab_WiresOpeningToItsAnimationAndCamera()
    {
        SerializedObject settings = new SerializedObject(opening);
        Assert.That(settings.FindProperty("animationController").objectReferenceValue, Is.SameAs(animationController));
        Assert.That(settings.FindProperty("cameraController").objectReferenceValue, Is.SameAs(cameraController));
        Assert.That(opening.gameObject, Is.SameAs(cameraController.gameObject));
    }

    [TestCase(ChapterEntryMode.Travel, ChapterId.Attic)]
    [TestCase(ChapterEntryMode.LoadGame, ChapterId.Attic)]
    [TestCase(ChapterEntryMode.NewGame, ChapterId.Stairs)]
    public void Prepare_OnlyNewGameAtticStarts(ChapterEntryMode mode, ChapterId chapter)
    {
        Vector3 originalOrbit = CaptureOrbit();
        Assert.That(opening.Prepare(mode, chapter), Is.False);
        Assert.That(opening.IsPresenting, Is.False);
        Assert.That(animationController.IsOpening, Is.False);
        AssertOrbit(originalOrbit);
        Assert.That(opening.Prepare(ChapterEntryMode.NewGame, ChapterId.Attic), Is.True);
    }

    [Test]
    public void NewGame_SeatsStandsTurnsAndRestoresAuthoredOrbitWithoutTurningPlayer()
    {
        Vector3 originalOrbit = CaptureOrbit();
        Transform target = OrbitTarget();
        Vector3 originalTargetPosition = target.localPosition;
        Quaternion facing = cameraController.transform.rotation;
        Assert.That(opening.Prepare(ChapterEntryMode.NewGame, ChapterId.Attic), Is.True);
        Assert.That(Vector3.Distance(target.localPosition, originalTargetPosition), Is.GreaterThan(0.001f));
        Assert.That(opening.Prepare(ChapterEntryMode.NewGame, ChapterId.Attic), Is.False);
        Assert.That(opening.Stage, Is.EqualTo(ChapterOpeningStage.Sitting));
        Assert.That(animationController.IsOpening, Is.True);
        AssertSitTime(1f);
        float initialYaw = CaptureOrbit().y;
        Assert.That(Mathf.Abs(Mathf.DeltaAngle(originalOrbit.y, initialYaw)), Is.GreaterThan(1f));

        Tick(0.65f);
        Assert.That(opening.Stage, Is.EqualTo(ChapterOpeningStage.Standing));
        Tick(animationController.OpeningStandDuration * 0.5f);
        AssertSitTime(0.5f);
        Tick(animationController.OpeningStandDuration * 0.5f + 0.001f);
        Assert.That(opening.Stage, Is.EqualTo(ChapterOpeningStage.Turning));
        AssertSitTime(0f);
        Tick(0.675f);
        float middleYaw = CaptureOrbit().y;
        Assert.That(Mathf.Abs(Mathf.DeltaAngle(middleYaw, originalOrbit.y)), Is.LessThan(Mathf.Abs(Mathf.DeltaAngle(initialYaw, originalOrbit.y))));
        Tick(0.676f);
        Assert.That(opening.Stage, Is.EqualTo(ChapterOpeningStage.Completed));
        Assert.That(opening.IsPresenting, Is.False);
        Assert.That(animationController.IsOpening, Is.False);
        AssertOrbit(originalOrbit);
        Assert.That(Vector3.Distance(target.localPosition, originalTargetPosition), Is.LessThan(0.0001f));
        Assert.That(Quaternion.Angle(facing, cameraController.transform.rotation), Is.LessThan(0.001f));
        Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("Armature|Idle"), Is.True);
        Assert.That(opening.Prepare(ChapterEntryMode.NewGame, ChapterId.Attic), Is.False);
    }

    [TestCase(false)]
    [TestCase(true)]
    public void CancelOrDisableDuringOpening_RestoresOrbitAndIdle(bool disable)
    {
        Vector3 originalOrbit = CaptureOrbit();
        Transform target = OrbitTarget();
        Vector3 originalTargetPosition = target.localPosition;
        Assert.That(opening.Prepare(ChapterEntryMode.NewGame, ChapterId.Attic), Is.True);
        Assert.That(Vector3.Distance(target.localPosition, originalTargetPosition), Is.GreaterThan(0.001f));
        Tick(0.65f);
        Tick(animationController.OpeningStandDuration * 0.5f);
        if (disable)
        {
            Invoke(opening, "OnDisable");
        }
        else
        {
            opening.Cancel();
        }
        Assert.That(opening.IsPresenting, Is.False);
        Assert.That(animationController.IsOpening, Is.False);
        Assert.That(opening.Stage, Is.EqualTo(ChapterOpeningStage.None));
        AssertOrbit(originalOrbit);
        Assert.That(Vector3.Distance(target.localPosition, originalTargetPosition), Is.LessThan(0.0001f));
        Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("Armature|Idle"), Is.True);
        Assert.That(opening.Prepare(ChapterEntryMode.NewGame, ChapterId.Attic), Is.False);
    }

    [TestCase(true)]
    [TestCase(false)]
    public void Prepare_RejectsDisabledRequiredComponent(bool disableAnimation)
    {
        if (disableAnimation)
        {
            animationController.enabled = false;
        }
        else
        {
            cameraController.enabled = false;
        }
        Assert.That(opening.Prepare(ChapterEntryMode.NewGame, ChapterId.Attic), Is.False);
        Assert.That(opening.IsPresenting, Is.False);
        Assert.That(animationController.IsOpening, Is.False);
    }

    private void Tick(float delta)
    {
        typeof(ChapterOpeningPresentation).GetMethod("Tick", PrivateInstance).Invoke(opening, new object[] { delta });
    }

    private Vector3 CaptureOrbit()
    {
        return (Vector3)typeof(ThirdPersonCameraController).GetMethod("CaptureOrbit", PrivateInstance).Invoke(cameraController, null);
    }

    private Transform OrbitTarget()
    {
        Transform target = (Transform)new SerializedObject(cameraController).FindProperty("orbitTarget").objectReferenceValue;
        Assert.That(target, Is.Not.Null);
        return target;
    }

    private void AssertOrbit(Vector3 expected)
    {
        Vector3 actual = CaptureOrbit();
        Assert.That(actual.x, Is.EqualTo(expected.x).Within(0.001f));
        Assert.That(Mathf.Abs(Mathf.DeltaAngle(actual.y, expected.y)), Is.LessThan(0.001f));
        Assert.That(actual.z, Is.EqualTo(expected.z).Within(0.001f));
    }

    private void AssertSitTime(float expected)
    {
        AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
        Assert.That(state.IsName("Armature|Sit"), Is.True);
        Assert.That(state.normalizedTime, Is.EqualTo(expected).Within(0.002f));
    }

    private static void Invoke(object target, string method)
    {
        target.GetType().GetMethod(method, PrivateInstance).Invoke(target, null);
    }
}
