using System.Collections;
using System.Reflection;
using NUnit.Framework;
using StarterAssets;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

public sealed class PlayerControllerPlaybackTests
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
    public IEnumerator RobotPrefab_MovesJumpsLandsAndRespawnsWithSeparatedPresentation()
    {
        return ExercisePlayer("PlayerRobot", true);
    }

    [UnityTest]
    public IEnumerator LoloPrefab_MovesJumpsLandsAndRespawnsWithDedicatedPresentation()
    {
        return ExercisePlayer("PlayerLolo", false);
    }

    [UnityTest]
    public IEnumerator LoloPrefab_SlidesWithoutFootSupportAndLands()
    {
        yield return new EnterPlayMode();
        GameServices.Manager?.SetState(GameState.Playing);
        float previousCaptureDeltaTime = Time.captureDeltaTime;
        bool previousRunInBackground = Application.runInBackground;
        Application.runInBackground = true;
        Time.captureDeltaTime = 1f / 60f;
        GameObject player = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/04.Prefabs/Common/PlayerLolo.prefab"));
        GameObject slope = new GameObject("PlayerFootSupportTestSlope");
        GameObject floor = new GameObject("PlayerFootSupportTestFloor");
        try
        {
            ThirdPersonController movement = player.GetComponentInChildren<ThirdPersonController>();
            CharacterController character = movement.GetComponent<CharacterController>();
            StarterAssetsInputs input = movement.GetComponent<StarterAssetsInputs>();
            UnityEngine.InputSystem.PlayerInput playerInput = movement.GetComponent<UnityEngine.InputSystem.PlayerInput>();
            playerInput.enabled = false;
            input.MoveInput(Vector2.zero);
            character.enabled = false;
            movement.transform.position = new Vector3(7100f, 7101.4f, 7100f);
            character.enabled = true;
            movement.ResetVerticalVelocity();
            slope.transform.position = new Vector3(7100f, 7100.8f, 7100.11f);
            slope.transform.rotation = Quaternion.Euler(0f, 0f, 35f);
            slope.AddComponent<BoxCollider>().size = new Vector3(1.2f, 0.04f, 0.03f);
            floor.transform.position = new Vector3(7100f, 7099.9f, 7100f);
            floor.AddComponent<BoxCollider>().size = new Vector3(10f, 0.2f, 10f);
            Physics.SyncTransforms();

            bool sawSliding = false;
            float end = Time.time + 3f;
            while (Time.time < end)
            {
                if (movement.IsSliding)
                {
                    sawSliding = true;
                    Assert.IsFalse(movement.Grounded);
                }
                if (sawSliding && movement.Grounded && character.bounds.min.y < 7100.04f)
                {
                    break;
                }
                yield return null;
            }

            Assert.IsTrue(sawSliding, "The real Lolo prefab must slide when only its body reaches the slope.");
            Assert.IsTrue(movement.Grounded, $"The player must land after leaving the slope. Position={movement.transform.position}, feetY={character.bounds.min.y:F4}, sliding={movement.IsSliding}, slideVelocity={movement.SlideVelocity}, collisions={character.collisionFlags}");
            Assert.IsFalse(movement.IsSliding);
            Assert.AreEqual(Vector3.zero, movement.SlideVelocity);
            Assert.That(character.bounds.min.y, Is.InRange(7099.98f, 7100.04f));
        }
        finally
        {
            Time.captureDeltaTime = previousCaptureDeltaTime;
            Application.runInBackground = previousRunInBackground;
            Object.DestroyImmediate(player);
            Object.DestroyImmediate(slope);
            Object.DestroyImmediate(floor);
        }
    }

    [UnityTest]
    public IEnumerator LoloPrefab_MovesAndConsumesShortJumpTapAtThirtyFrames()
    {
        return ExercisePlayer("PlayerLolo", false, 1f / 30f);
    }

    [UnityTest]
    public IEnumerator LoloPrefab_MovesAndConsumesShortJumpTapAtOneHundredTwentyFrames()
    {
        return ExercisePlayer("PlayerLolo", false, 1f / 120f);
    }

    [UnityTest]
    public IEnumerator LoloPrefab_UsesOriginalObjectInteractionAtThirtyFrames()
    {
        return ExerciseOriginalInteraction(1f / 30f);
    }

    [UnityTest]
    public IEnumerator LoloPrefab_UsesOriginalObjectInteractionAtOneHundredTwentyFrames()
    {
        return ExerciseOriginalInteraction(1f / 120f);
    }

    private static IEnumerator ExerciseOriginalInteraction(float frameTime)
    {
        yield return new EnterPlayMode();
        GameServices.Manager?.SetState(GameState.Playing);
        float previousCapture = Time.captureDeltaTime;
        bool previousBackground = Application.runInBackground;
        Time.captureDeltaTime = frameTime;
        Application.runInBackground = true;
        GameObject player = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/04.Prefabs/Common/PlayerLolo.prefab"));
        GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        try
        {
            Vector3 origin = new Vector3(720f, 720f, 720f);
            ThirdPersonController movement = player.GetComponentInChildren<ThirdPersonController>();
            CharacterController character = movement.GetComponent<CharacterController>();
            ForwardInteractionController interaction = movement.GetComponent<ForwardInteractionController>();
            StarterAssetsInputs input = movement.GetComponent<StarterAssetsInputs>();
            movement.GetComponent<UnityEngine.InputSystem.PlayerInput>().enabled = false;
            input.MoveInput(Vector2.zero);
            character.enabled = false;
            movement.transform.SetPositionAndRotation(origin + Vector3.up * 0.05f, Quaternion.identity);
            character.enabled = true;
            movement.ResetVerticalVelocity();
            floor.transform.position = origin - Vector3.up * 0.1f;
            floor.transform.localScale = new Vector3(10f, 0.2f, 10f);
            box.transform.position = origin + new Vector3(0f, 0.15f, 0.3f);
            box.transform.localScale = Vector3.one * 0.3f;
            Rigidbody body = box.AddComponent<Rigidbody>();
            body.constraints = RigidbodyConstraints.FreezeRotation;
            MovableObject movable = box.AddComponent<MovableObject>();
            SerializedObject objectSettings = new SerializedObject(movable);
            objectSettings.FindProperty("slideSoundId").intValue = 0;
            objectSettings.ApplyModifiedPropertiesWithoutUndo();
            Physics.SyncTransforms();
            yield return Advance(0.4f);
            FieldInfo heldInput = typeof(ForwardInteractionController).GetField("forwardInteractionHeld",
                BindingFlags.Instance | BindingFlags.NonPublic);
            heldInput.SetValue(interaction, true);
            yield return Advance(0.1f);
            Assert.IsTrue(interaction.IsGrabbing);
            Assert.IsTrue(movement.LockMoveRotation);
            Assert.IsFalse(Physics.GetIgnoreCollision(character, box.GetComponent<Collider>()),
                "The original interaction must keep its physical actor-object collision pair.");
            Vector3 localDirection = Quaternion.Euler(0f, -movement.GetMovementReferenceYaw(), 0f) * movement.transform.forward;
            input.MoveInput(new Vector2(localDirection.x, localDirection.z));
            Vector3 actorBefore = movement.transform.position;
            Vector3 boxBefore = body.position;
            yield return Advance(0.7f);
            Assert.Greater(Vector3.ProjectOnPlane(movement.transform.position - actorBefore, Vector3.up).magnitude, 0.03f);
            Assert.Greater(Vector3.ProjectOnPlane(body.position - boxBefore, Vector3.up).magnitude, 0.03f);
            input.MoveInput(Vector2.zero);
            heldInput.SetValue(interaction, false);
            yield return Advance(0.1f);
            Assert.IsFalse(interaction.IsGrabbing);
            Assert.IsFalse(movement.LockMoveRotation);
            Assert.AreEqual(1f, movement.SpeedMultiplier);
        }
        finally
        {
            Time.captureDeltaTime = previousCapture;
            Application.runInBackground = previousBackground;
            Object.DestroyImmediate(player);
            Object.DestroyImmediate(box);
            Object.DestroyImmediate(floor);
        }
    }

    private static IEnumerator ExercisePlayer(string prefabName, bool usesStarterAnimation, float frameTime = 1f / 60f)
    {
        yield return new EnterPlayMode();
        GameServices.Manager?.SetState(GameState.Playing);
        float previousCaptureDeltaTime = Time.captureDeltaTime;
        bool previousRunInBackground = Application.runInBackground;
        Application.runInBackground = true;
        Time.captureDeltaTime = frameTime;
        GameObject player = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(
            $"Assets/04.Prefabs/Common/{prefabName}.prefab"));
        GameObject floor = new GameObject("PlayerControllerTestFloor");
        try
        {
            ThirdPersonController movement = player.GetComponentInChildren<ThirdPersonController>();
            CharacterController character = movement.GetComponent<CharacterController>();
            StarterAssetsInputs input = movement.GetComponent<StarterAssetsInputs>();
            RespawnPlayer respawn = movement.GetComponent<RespawnPlayer>();
            Animator animator = movement.GetComponentInChildren<Animator>();
            UnityEngine.InputSystem.PlayerInput playerInput = movement.GetComponent<UnityEngine.InputSystem.PlayerInput>();
            Assert.That(playerInput.notificationBehavior, Is.EqualTo(UnityEngine.InputSystem.PlayerNotifications.SendMessages));
            Assert.That(new SerializedObject(playerInput).FindProperty("m_ActionEvents").arraySize, Is.Zero);
            character.enabled = false;
            movement.transform.position = new Vector3(7000f, 7000f, 7000f);
            character.enabled = true;
            Physics.SyncTransforms();
            floor.transform.position = new Vector3(7000f, character.bounds.min.y - 0.1f, 7000f);
            floor.AddComponent<BoxCollider>().size = new Vector3(20f, 0.2f, 20f);
            respawn.yThreshold = 6990f;
            Physics.SyncTransforms();
            Vector3 spawn = movement.transform.position;

            yield return Advance(0.5f);
            Assert.That(movement.Grounded, Is.True);
            if (usesStarterAnimation)
            {
                Assert.That(animator.GetBool("Grounded"), Is.True);
                QuarterViewCameraController camera = movement.GetComponent<QuarterViewCameraController>();
                Transform cameraTarget = (Transform)new SerializedObject(camera).FindProperty("target").objectReferenceValue;
                Assert.That(cameraTarget, Is.Not.Null);
                Assert.That(Mathf.DeltaAngle(cameraTarget.eulerAngles.x, 45f), Is.EqualTo(0f).Within(0.1f));
                Assert.That(Mathf.DeltaAngle(cameraTarget.eulerAngles.y, 45f), Is.EqualTo(0f).Within(0.1f));
            }
            else
            {
                Assert.That(movement.GetComponent<StarterAssetsAnimationController>(), Is.Null);
                Assert.That(movement.GetComponent<ThirdPersonCameraController>().enabled, Is.True);
            }

            input.MoveInput(Vector2.up);
            Vector3 beforeMove = movement.transform.position;
            float moveStarted = Time.time;
            int interpolatedFrames = 0;
            while (Time.time < moveStarted + 0.5f)
            {
                Vector3 physicsPosition = movement.transform.position;
                Vector3 visualPosition = animator.transform.position;
                yield return null;
                if (!usesStarterAnimation && Time.time > moveStarted + 0.2f)
                {
                    Assert.IsTrue(animator.GetBool("iswalking"), "Walking must stay active on frames without a physics tick.");
                    if (movement.transform.position == physicsPosition &&
                        (animator.transform.position - visualPosition).sqrMagnitude > 0.000001f)
                    {
                        interpolatedFrames++;
                    }
                }
            }
            if (!usesStarterAnimation && frameTime < Time.fixedDeltaTime * 0.5f)
            {
                Assert.Greater(interpolatedFrames, 0, "Visuals must interpolate while the physics root waits for its next tick.");
            }
            Assert.That(Vector3.ProjectOnPlane(movement.transform.position - beforeMove, Vector3.up).magnitude,
                Is.GreaterThan(0.1f));
            if (usesStarterAnimation)
            {
                Assert.That(animator.GetFloat("Speed"), Is.GreaterThan(0.1f));
            }
            else
            {
                Assert.That(animator.GetBool("iswalking"), Is.True);
            }

            input.MoveInput(Vector2.zero);
            input.JumpInput(true);
            input.JumpInput(false);
            yield return Advance(0.05f);
            Assert.That(movement.IsJumping, Is.True);
            if (usesStarterAnimation)
            {
                Assert.That(animator.GetBool("Jump"), Is.True);
            }
            Assert.That(movement.Grounded, Is.False);

            yield return Advance(1f);
            Assert.That(movement.Grounded, Is.True);
            if (usesStarterAnimation)
            {
                Assert.That(animator.GetBool("Jump"), Is.False);
                Assert.That(animator.GetBool("FreeFall"), Is.False);
                Assert.That(animator.GetFloat("Speed"), Is.LessThan(0.01f));
            }
            else
            {
                Assert.That(animator.GetBool("iswalking"), Is.False);
            }

            character.enabled = false;
            movement.transform.position = new Vector3(7000f, 6980f, 7000f);
            character.enabled = true;
            yield return Advance(0.05f);
            Assert.That(Vector3.Distance(movement.transform.position, spawn), Is.LessThan(0.1f));
            Assert.That(character.enabled, Is.True);
            Assert.That(movement.IsJumping, Is.False);
            yield return Advance(0.3f);
            Assert.That(movement.Grounded, Is.True);
        }
        finally
        {
            Time.captureDeltaTime = previousCaptureDeltaTime;
            Application.runInBackground = previousRunInBackground;
            Object.DestroyImmediate(player);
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
