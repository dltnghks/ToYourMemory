using System.Collections;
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

    private static IEnumerator ExercisePlayer(string prefabName, bool usesStarterAnimation)
    {
        yield return new EnterPlayMode();
        GameServices.Manager?.SetState(GameState.Playing);
        float previousCaptureDeltaTime = Time.captureDeltaTime;
        bool previousRunInBackground = Application.runInBackground;
        Application.runInBackground = true;
        Time.captureDeltaTime = 1f / 60f;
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
            yield return Advance(0.5f);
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
