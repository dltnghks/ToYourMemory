using System.Collections;
using System.Reflection;
using NUnit.Framework;
using Unity.Cinemachine;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

public sealed class CameraPresentationPlaybackTests
{
    [UnityTearDown]
    public IEnumerator TearDown()
    {
        if (Application.isPlaying)
        {
            yield return new ExitPlayMode();
        }
    }

    [UnityTest]
    public IEnumerator FocusPipeline_OverridesEitherRegistrationOrderAndRestoresGameplay()
    {
        yield return new EnterPlayMode();
        GameObject rig = new GameObject("CameraPresentationPlaybackRig");
        rig.SetActive(false);
        try
        {
            Vector3 origin = Vector3.one * 7000f;
            rig.transform.position = origin;
            GameObject target = Child("OrbitTarget", rig.transform);
            GameObject shotTarget = Child("ShotTarget", rig.transform);
            shotTarget.transform.position = origin + new Vector3(2f, 1f, 0f);
            GameObject cameraObject = Child("Camera", rig.transform);
            CinemachineCamera camera = cameraObject.AddComponent<CinemachineCamera>();
            camera.Lens.FieldOfView = 60f;
            camera.Follow = target.transform;
            CinemachineThirdPersonFollow follow = cameraObject.AddComponent<CinemachineThirdPersonFollow>();
            follow.Damping = Vector3.zero;
            follow.ShoulderOffset = Vector3.zero;
            follow.VerticalArmLength = 0f;
            CameraMinimumDistanceResolver resolver = cameraObject.AddComponent<CameraMinimumDistanceResolver>();
            CameraFocusPresentation focus = cameraObject.AddComponent<CameraFocusPresentation>();
            ThirdPersonCameraController controller = rig.AddComponent<ThirdPersonCameraController>();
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
            rig.SetActive(true);
            Physics.SyncTransforms();

            MethodInfo register = typeof(CinemachineVirtualCameraBase).GetMethod("AddExtension", BindingFlags.Instance | BindingFlags.NonPublic);
            foreach (bool resolverLast in new[] { true, false })
            {
                register.Invoke(camera, new object[] { resolverLast ? (CinemachineExtension)resolver : focus });
                focus.FocusTarget = shotTarget.transform;
                focus.Position = shotTarget.transform.position + Vector3.back * 0.8f;
                focus.FieldOfView = 42f;
                focus.Weight = 1f;
                camera.PreviousStateIsValid = false;
                camera.InternalUpdateCameraState(Vector3.up, -1f);
                Assert.That(Vector3.Distance(camera.State.GetFinalPosition(), focus.Position), Is.LessThan(0.005f),
                    "Gameplay collision must not overwrite a focused shot, regardless of Awake registration order.");
                Assert.That(camera.State.Lens.FieldOfView, Is.EqualTo(42f).Within(0.01f));

                focus.Weight = 0f;
                camera.PreviousStateIsValid = false;
                camera.InternalUpdateCameraState(Vector3.up, -1f);
                Assert.That(Vector3.Distance(camera.State.GetFinalPosition(), origin), Is.EqualTo(1.1f).Within(0.01f));
                Assert.That(camera.State.Lens.FieldOfView, Is.EqualTo(60f).Within(0.01f));
                Assert.That(target.transform.rotation, Is.EqualTo(Quaternion.identity), "The player's orbit must remain untouched.");
            }
        }
        finally
        {
            Object.DestroyImmediate(rig);
        }
    }

    private static GameObject Child(string name, Transform parent)
    {
        GameObject child = new GameObject(name);
        child.transform.SetParent(parent, false);
        return child;
    }
}
