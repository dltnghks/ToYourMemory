using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using Unity.Cinemachine;
using UnityEditor;
using UnityEngine;

public sealed class CameraCollisionTests
{
    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
    private GameObject rig;
    private GameObject obstacles;
    private ThirdPersonCameraController controller;
    private CinemachineThirdPersonFollow follow;
    private CameraMinimumDistanceResolver resolver;
    private CameraOccluder occluder;
    private BoxCollider fadedCollider;
    private Vector3 origin;

    [SetUp]
    public void SetUp()
    {
        origin = new Vector3(7000f, 7000f, 7000f);
        rig = new GameObject("CameraCollisionTestRig");
        rig.SetActive(false);
        rig.transform.position = origin;
        GameObject target = Child("Target", rig.transform);
        GameObject cameraObject = Child("Camera", rig.transform);
        CinemachineCamera camera = cameraObject.AddComponent<CinemachineCamera>();
        camera.Follow = target.transform;
        follow = cameraObject.AddComponent<CinemachineThirdPersonFollow>();
        resolver = cameraObject.AddComponent<CameraMinimumDistanceResolver>();
        controller = rig.AddComponent<ThirdPersonCameraController>();
        SerializedObject settings = new SerializedObject(controller);
        settings.FindProperty("thirdPersonCamera").objectReferenceValue = camera;
        settings.FindProperty("thirdPersonFollow").objectReferenceValue = follow;
        settings.FindProperty("orbitTarget").objectReferenceValue = target.transform;
        settings.FindProperty("playerRoot").objectReferenceValue = rig.transform;
        settings.FindProperty("cameraTransform").objectReferenceValue = cameraObject.transform;
        settings.ApplyModifiedPropertiesWithoutUndo();
        SerializedObject collisionSettings = new SerializedObject(resolver);
        collisionSettings.FindProperty("controller").objectReferenceValue = controller;
        collisionSettings.ApplyModifiedPropertiesWithoutUndo();

        obstacles = new GameObject("CameraCollisionTestObstacles");
        GameObject group = Child("FadeGroup", obstacles.transform);
        occluder = group.AddComponent<CameraOccluder>();
        fadedCollider = Child("Collision", group.transform).AddComponent<BoxCollider>();
        fadedCollider.transform.position = origin + Vector3.forward;
        fadedCollider.size = Vector3.one * 0.3f;
        Physics.SyncTransforms();
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(obstacles);
        Object.DestroyImmediate(rig);
    }

    [TestCase(true, true, false)]
    [TestCase(false, true, true)]
    [TestCase(true, false, true)]
    [TestCase(false, false, true)]
    public void FadeSetting_FiltersBothCameraCastAndCameraVolume(bool fadeEnabled, bool enabled, bool blocks)
    {
        SetFadeEnabled(occluder, fadeEnabled);
        occluder.enabled = enabled;
        Assert.That(TryGetBlockingHit(out RaycastHit hit), Is.EqualTo(blocks));
        if (blocks)
        {
            Assert.That(hit.collider, Is.SameAs(fadedCollider));
        }

        Assert.That(IsVolumeClear(fadedCollider.transform.position), Is.EqualTo(!blocks));
        Assert.That(Physics.Raycast(origin, Vector3.forward, out RaycastHit physicalHit, 3f), Is.True);
        Assert.That(physicalHit.collider, Is.SameAs(fadedCollider), "Normal physics must still see faded colliders.");
        Assert.That(fadedCollider.enabled, Is.True);
        Assert.That(fadedCollider.gameObject.layer, Is.Zero);
    }

    [Test]
    public void SolidWallBehindAFadedObject_StillBlocksTheCamera()
    {
        BoxCollider wall = Child("Wall", obstacles.transform).AddComponent<BoxCollider>();
        wall.transform.position = origin + Vector3.forward * 2f;
        wall.size = Vector3.one * 0.3f;
        Physics.SyncTransforms();
        Assert.That(TryGetBlockingHit(out RaycastHit hit), Is.True);
        Assert.That(hit.collider, Is.SameAs(wall));
        Assert.That(IsVolumeClear(wall.transform.position), Is.False);
    }

    [TestCase(true, true)]
    [TestCase(false, true)]
    [TestCase(true, false)]
    [TestCase(false, false)]
    public void ExplicitCollisionSetting_IsIndependentOfFade(bool fadeEnabled, bool blocksCamera)
    {
        SetFadeEnabled(occluder, fadeEnabled);
        SerializedObject settings = new SerializedObject(occluder);
        settings.FindProperty("cameraCollision").enumValueIndex = blocksCamera ? 1 : 2;
        Renderer visual = fadedCollider.gameObject.AddComponent<MeshRenderer>();
        settings.FindProperty("renderers").arraySize = 1;
        settings.FindProperty("renderers").GetArrayElementAtIndex(0).objectReferenceValue = visual;
        settings.ApplyModifiedPropertiesWithoutUndo();

        Assert.That(TryGetBlockingHit(out _), Is.EqualTo(blocksCamera));
        Assert.That(IsVolumeClear(fadedCollider.transform.position), Is.EqualTo(!blocksCamera));
        HashSet<Renderer> collected = new HashSet<Renderer>();
        occluder.CollectRenderers(collected, null);
        Assert.That(collected.Contains(visual), Is.EqualTo(fadeEnabled), "The collision override must not alter fading.");
    }

    [Test]
    public void DisabledCollisionOverride_DoesNotAllowCameraPassThrough()
    {
        SerializedObject settings = new SerializedObject(occluder);
        settings.FindProperty("cameraCollision").enumValueIndex = 2;
        settings.ApplyModifiedPropertiesWithoutUndo();
        occluder.enabled = false;
        Assert.That(TryGetBlockingHit(out _), Is.True);
        Assert.That(IsVolumeClear(fadedCollider.transform.position), Is.False);
    }

    [Test]
    public void LocalSolidExclusion_OverridesAFadedParentGroup()
    {
        CameraOccluder local = fadedCollider.gameObject.AddComponent<CameraOccluder>();
        SetFadeEnabled(local, false);
        Assert.That(TryGetBlockingHit(out RaycastHit hit), Is.True);
        Assert.That(hit.collider, Is.SameAs(fadedCollider));
        Assert.That(IsVolumeClear(fadedCollider.transform.position), Is.False);
    }

    [TestCase(true)]
    [TestCase(false)]
    public void ShoulderOffset_UsesTheSameFadeFilter(bool fadeEnabled)
    {
        SetFadeEnabled(occluder, fadeEnabled);
        fadedCollider.transform.position = origin + Vector3.right * 0.5f;
        Physics.SyncTransforms();
        Vector3 focus = origin + Vector3.right;
        Vector3 resolved = (Vector3)typeof(CameraMinimumDistanceResolver)
            .GetMethod("ResolveCollisionFocus", PrivateInstance).Invoke(resolver, new object[] { focus });
        if (fadeEnabled)
        {
            Assert.That(resolved, Is.EqualTo(focus));
        }
        else
        {
            Assert.That(resolved.x, Is.LessThan(origin.x + 0.35f));
            Assert.That(IsVolumeClear(resolved), Is.True);
        }
    }

    [Test]
    public void OrbitPose_DisablesTheUnfilteredBuiltInCollisionSolver()
    {
        follow.AvoidObstacles.Enabled = true;
        typeof(ThirdPersonCameraController).GetMethod("ApplyOrbitPose", PrivateInstance).Invoke(controller, null);
        Assert.That(follow.AvoidObstacles.Enabled, Is.False);
    }

    [Test]
    public void InteractionTrigger_StillDoesNotBlockTheCamera()
    {
        SetFadeEnabled(occluder, false);
        fadedCollider.isTrigger = true;
        Assert.That(TryGetBlockingHit(out _), Is.False);
        Assert.That(IsVolumeClear(fadedCollider.transform.position), Is.True);
    }

    private bool TryGetBlockingHit(out RaycastHit hit)
    {
        object[] arguments = { origin, Vector3.forward, 3f, default(RaycastHit) };
        bool result = (bool)typeof(CameraMinimumDistanceResolver)
            .GetMethod("TryGetBlockingHit", PrivateInstance).Invoke(resolver, arguments);
        hit = (RaycastHit)arguments[3];
        return result;
    }

    private bool IsVolumeClear(Vector3 position)
    {
        return (bool)typeof(CameraMinimumDistanceResolver).GetMethod("IsCameraVolumeClear", PrivateInstance)
            .Invoke(resolver, new object[] { position });
    }

    private static void SetFadeEnabled(CameraOccluder target, bool enabled)
    {
        SerializedObject settings = new SerializedObject(target);
        settings.FindProperty("fadeEnabled").boolValue = enabled;
        settings.ApplyModifiedPropertiesWithoutUndo();
    }

    private static GameObject Child(string name, Transform parent)
    {
        GameObject child = new GameObject(name);
        child.transform.SetParent(parent, false);
        return child;
    }
}
