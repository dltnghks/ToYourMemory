using System.Collections;
using NUnit.Framework;
using Unity.Cinemachine;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

public sealed class CameraCollisionPlaybackTests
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
    public IEnumerator CameraPipeline_ControlsCollisionIndependentlyOfFade()
    {
        yield return new EnterPlayMode();
        GameObject rig = new GameObject("CameraCollisionPlaybackRig");
        rig.SetActive(false);
        GameObject obstacles = new GameObject("CameraCollisionPlaybackObstacles");
        try
        {
            Vector3 origin = new Vector3(7000f, 7000f, 7000f);
            rig.transform.position = origin;
            GameObject target = Child("Target", rig.transform);
            GameObject cameraObject = Child("Camera", rig.transform);
            CinemachineCamera camera = cameraObject.AddComponent<CinemachineCamera>();
            camera.Follow = target.transform;
            CinemachineThirdPersonFollow follow = cameraObject.AddComponent<CinemachineThirdPersonFollow>();
            follow.Damping = Vector3.zero;
            follow.ShoulderOffset = Vector3.zero;
            follow.VerticalArmLength = 0f;
            CameraMinimumDistanceResolver resolver = cameraObject.AddComponent<CameraMinimumDistanceResolver>();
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
            GameObject prop = Child("FadedProp", obstacles.transform);
            prop.transform.position = origin - Vector3.forward * 0.8f;
            prop.AddComponent<BoxCollider>().size = new Vector3(0.5f, 0.5f, 0.8f);
            CameraOccluder occluder = prop.AddComponent<CameraOccluder>();
            rig.SetActive(true);
            Physics.SyncTransforms();
            camera.PreviousStateIsValid = false;
            camera.InternalUpdateCameraState(Vector3.up, -1f);
            Assert.That(Vector3.Distance(camera.State.GetFinalPosition(), origin), Is.EqualTo(1.1f).Within(0.01f),
                "Both the boom cast and final camera volume must allow faded geometry, including a camera inside the prop.");

            GameObject wall = Child("SolidWall", obstacles.transform);
            wall.transform.position = origin - Vector3.forward * 0.9f;
            wall.AddComponent<BoxCollider>().size = Vector3.one * 0.2f;
            Physics.SyncTransforms();
            camera.PreviousStateIsValid = false;
            camera.InternalUpdateCameraState(Vector3.up, -1f);
            Assert.That(Vector3.Distance(camera.State.GetFinalPosition(), origin), Is.InRange(0.5f, 0.8f),
                "A solid wall behind the faded prop must still pull the camera in.");

            wall.SetActive(false);
            SerializedObject fade = new SerializedObject(occluder);
            fade.FindProperty("fadeEnabled").boolValue = false;
            fade.ApplyModifiedPropertiesWithoutUndo();
            Physics.SyncTransforms();
            camera.PreviousStateIsValid = false;
            camera.InternalUpdateCameraState(Vector3.up, -1f);
            Assert.That(Vector3.Distance(camera.State.GetFinalPosition(), origin), Is.InRange(0.1f, 0.4f),
                "Follow Fade must preserve collision when Fade Enabled is disabled.");

            fade.FindProperty("cameraCollision").enumValueIndex = 2;
            fade.ApplyModifiedPropertiesWithoutUndo();
            camera.PreviousStateIsValid = false;
            camera.InternalUpdateCameraState(Vector3.up, -1f);
            Assert.That(Vector3.Distance(camera.State.GetFinalPosition(), origin), Is.EqualTo(1.1f).Within(0.01f),
                "Ignore must allow the camera through an opaque object.");

            fade.FindProperty("fadeEnabled").boolValue = true;
            fade.FindProperty("cameraCollision").enumValueIndex = 1;
            fade.ApplyModifiedPropertiesWithoutUndo();
            camera.PreviousStateIsValid = false;
            camera.InternalUpdateCameraState(Vector3.up, -1f);
            Assert.That(Vector3.Distance(camera.State.GetFinalPosition(), origin), Is.InRange(0.1f, 0.4f),
                "Block must stop the camera even when the object can fade.");
        }
        finally
        {
            Object.DestroyImmediate(rig);
            Object.DestroyImmediate(obstacles);
        }
    }

    private static GameObject Child(string name, Transform parent)
    {
        GameObject child = new GameObject(name);
        child.transform.SetParent(parent, false);
        return child;
    }
}
