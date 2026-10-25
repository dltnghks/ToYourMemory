using System.Collections;
using System.Reflection;
using NUnit.Framework;
using StarterAssets;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

public sealed class GrabMovementPlaybackTests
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
    public IEnumerator LoloPrefab_GrabMovementStaysTogetherAtThirtyFrames()
    {
        return ExerciseGrab(1f / 30f);
    }

    [UnityTest]
    public IEnumerator LoloPrefab_GrabMovementStaysTogetherAtOneHundredTwentyFrames()
    {
        return ExerciseGrab(1f / 120f);
    }

    private static IEnumerator ExerciseGrab(float frameTime)
    {
        yield return new EnterPlayMode();
        GameServices.Manager?.SetState(GameState.Playing);
        float oldCapture = Time.captureDeltaTime;
        bool oldBackground = Application.runInBackground;
        Time.captureDeltaTime = frameTime;
        Application.runInBackground = true;
        GameObject root = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/04.Prefabs/Common/PlayerLolo.prefab"));
        GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        GameObject floor = new GameObject("GrabPlaybackFloor");
        try
        {
            ThirdPersonController movement = root.GetComponentInChildren<ThirdPersonController>();
            CharacterController character = movement.GetComponent<CharacterController>();
            ForwardInteractionController interaction = movement.GetComponent<ForwardInteractionController>();
            StarterAssetsInputs input = movement.GetComponent<StarterAssetsInputs>();
            movement.GetComponent<UnityEngine.InputSystem.PlayerInput>().enabled = false;
            input.MoveInput(Vector2.zero);
            input.JumpInput(false);
            character.enabled = false;
            movement.transform.SetPositionAndRotation(new Vector3(7500f, 7500.05f, 7500f), Quaternion.identity);
            character.enabled = true;
            movement.ResetVerticalVelocity();
            floor.transform.position = new Vector3(7500f, 7499.9f, 7500f);
            floor.AddComponent<BoxCollider>().size = new Vector3(10f, 0.2f, 10f);
            box.name = "GrabPlaybackBox";
            box.transform.position = new Vector3(7500f, 7500.15f, 7500.3f);
            box.transform.localScale = Vector3.one * 0.3f;
            Rigidbody body = box.AddComponent<Rigidbody>();
            body.constraints = RigidbodyConstraints.FreezeRotation;
            MovableObject movable = box.AddComponent<MovableObject>();
            SerializedObject objectSettings = new SerializedObject(movable);
            objectSettings.FindProperty("slideSoundId").intValue = 0;
            objectSettings.ApplyModifiedPropertiesWithoutUndo();
            Physics.SyncTransforms();
            yield return Advance(0.4f);
            Assert.IsTrue(movement.Grounded);

            typeof(ForwardInteractionController).GetField("forwardInteractionHeld",
                BindingFlags.Instance | BindingFlags.NonPublic).SetValue(interaction, true);
            yield return Advance(0.1f);
            Assert.IsTrue(interaction.IsGrabbing, "The real prefab must grab the box in front.");
            Assert.IsTrue(Physics.GetIgnoreCollision(character, box.GetComponent<Collider>()));
            Vector3 startOffset = Vector3.ProjectOnPlane(body.position - movement.transform.position, Vector3.up);
            Vector3 localDirection = Quaternion.Euler(0f, -movement.GetMovementReferenceYaw(), 0f) * movement.transform.forward;
            Vector2 pushInput = new Vector2(localDirection.x, localDirection.z);
            input.MoveInput(pushInput);
            Vector3 actorBefore = movement.transform.position;
            Vector3 objectBefore = body.position;
            yield return Advance(0.7f);
            float actorDistance = Vector3.ProjectOnPlane(movement.transform.position - actorBefore, Vector3.up).magnitude;
            float objectDistance = Vector3.ProjectOnPlane(body.position - objectBefore, Vector3.up).magnitude;
            Assert.Greater(actorDistance, 0.1f);
            Assert.That(objectDistance, Is.EqualTo(actorDistance).Within(0.01f));
            Assert.That((Vector3.ProjectOnPlane(body.position - movement.transform.position, Vector3.up) - startOffset).magnitude,
                Is.LessThan(0.01f));

            input.MoveInput(Vector2.zero);
            yield return Advance(0.1f);
            actorBefore = movement.transform.position;
            objectBefore = body.position;
            yield return Advance(0.15f);
            Assert.IsFalse(interaction.IsMovingObject);
            Assert.Less(Vector3.ProjectOnPlane(movement.transform.position - actorBefore, Vector3.up).magnitude, 0.002f);
            Assert.Less(Vector3.ProjectOnPlane(body.position - objectBefore, Vector3.up).magnitude, 0.002f);

            input.MoveInput(-pushInput);
            actorBefore = movement.transform.position;
            yield return Advance(0.4f);
            Assert.IsTrue(interaction.IsPulling);
            Assert.AreEqual(PlayerMoveState.Pull, movement.GetComponent<PlayerStateController>().CurrentState);
            Assert.Less(Vector3.Dot(movement.transform.position - actorBefore, movement.transform.forward), -0.05f);
            Assert.That((Vector3.ProjectOnPlane(body.position - movement.transform.position, Vector3.up) - startOffset).magnitude,
                Is.LessThan(0.01f));

            input.MoveInput(Vector2.zero);
            character.enabled = false;
            movement.transform.position += Vector3.up * 0.5f;
            character.enabled = true;
            movement.ResetVerticalVelocity();
            yield return Advance(0.05f);
            Assert.IsFalse(interaction.IsGrabbing);
            Assert.IsFalse(Physics.GetIgnoreCollision(character, box.GetComponent<Collider>()));
            movable.EndForwardInteraction(movement.gameObject);
        }
        finally
        {
            Time.captureDeltaTime = oldCapture;
            Application.runInBackground = oldBackground;
            Object.DestroyImmediate(root);
            Object.DestroyImmediate(box);
            Object.DestroyImmediate(floor);
        }
    }

    private static IEnumerator Advance(float seconds)
    {
        float end = Time.time + seconds;
        while (Time.time < end)
        {
            yield return null;
        }
    }
}
