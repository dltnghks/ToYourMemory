using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using StarterAssets;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

public sealed class GrabDirectionPlaybackTests
{
    private static readonly FieldInfo HeldInput = typeof(ForwardInteractionController).GetField(
        "forwardInteractionHeld", BindingFlags.Instance | BindingFlags.NonPublic);

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        if (Application.isPlaying)
        {
            yield return new ExitPlayMode();
        }
    }

    [UnityTest]
    public IEnumerator Box01_GrabMovesInEightDirectionsAtThirtyFrames()
    {
        return ExerciseGrab("CH01_Box01", 1f / 30f);
    }

    [UnityTest]
    public IEnumerator Box02_GrabMovesInEightDirectionsAtOneHundredTwentyFrames()
    {
        return ExerciseGrab("CH01_Box02", 1f / 120f);
    }

    [UnityTest]
    public IEnumerator Box01_PushesOntoOriginalRugWithPlayer()
    {
        return ExerciseRug("CH01_Box01", false);
    }

    [UnityTest]
    public IEnumerator Box02_PullsOntoOriginalRugWithPlayer()
    {
        return ExerciseRug("CH01_Box02", true);
    }

    private static IEnumerator ExerciseRug(string prefabName, bool pull)
    {
        yield return new EnterPlayMode();
        float previousCapture = Time.captureDeltaTime;
        bool previousBackground = Application.runInBackground;
        GameObject fixture = new GameObject("GrabRugValidation");
        try
        {
            Application.runInBackground = true;
            GameServices.Manager?.SetState(GameState.Playing);
            Time.captureDeltaTime = 1f / 60f;
            Vector3 origin = new Vector3(40f, 0f, 40f);
            GameObject floor = new GameObject("Floor");
            floor.transform.SetParent(fixture.transform);
            floor.transform.position = origin + Vector3.down * 0.1f;
            floor.AddComponent<BoxCollider>().size = new Vector3(12f, 0.2f, 12f);
            GameObject rug = new GameObject("OriginalRugCollision");
            rug.transform.SetParent(fixture.transform);
            rug.transform.SetPositionAndRotation(origin + Vector3.up * 0.02337f, Quaternion.Euler(270f, 0f, 0f));
            rug.transform.localScale = Vector3.one * 100f;
            rug.AddComponent<MeshCollider>().sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(
                "Assets/02.Art/Chapter01/Models/CH01_Rug_Collision.asset");
            GameObject prop = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/04.Prefabs/Chapter01/Gameplay/Movable/" + prefabName + ".prefab"), fixture.transform);
            MovementMotor objectMotor = prop.GetComponent<MovementMotor>();
            objectMotor.InitializeBody();
            Physics.SyncTransforms();
            Bounds objectBounds = objectMotor.Bounds;
            Vector3 rootToCenter = objectBounds.center - objectMotor.Position;
            Vector3 propStart = origin + Vector3.left * (1.3333f + objectBounds.extents.x + 0.1f) -
                Vector3.ProjectOnPlane(rootToCenter, Vector3.up);
            propStart.y = origin.y - objectBounds.min.y + objectMotor.Position.y + 0.005f;
            objectMotor.Teleport(propStart, prop.transform.rotation);
            GameObject player = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/04.Prefabs/Chapter01/CH01_Player.prefab"), fixture.transform);
            ThirdPersonController movement = player.GetComponentInChildren<ThirdPersonController>();
            movement.GetComponent<UnityEngine.InputSystem.PlayerInput>().enabled = false;
            StarterAssetsInputs input = movement.GetComponent<StarterAssetsInputs>();
            ForwardInteractionController interaction = movement.GetComponent<ForwardInteractionController>();
            Vector3 playerPosition = propStart + Vector3.ProjectOnPlane(rootToCenter, Vector3.up) + Vector3.right *
                ((objectBounds.extents.x + movement.Motor.Bounds.extents.x + 0.03f) * (pull ? 1f : -1f));
            playerPosition.y = origin.y - movement.Motor.Bounds.min.y + movement.Motor.Position.y + 0.07f;
            movement.Motor.Teleport(playerPosition, Quaternion.Euler(0f, pull ? 270f : 90f, 0f));
            movement.ResetVerticalVelocity();
            input.MoveInput(Vector2.zero);
            Physics.SyncTransforms();
            yield return Advance(0.6f);
            HeldInput.SetValue(interaction, true);
            yield return Advance(0.2f);
            Assert.IsTrue(interaction.IsGrabbing);
            Vector3 playerBefore = movement.Motor.Position;
            Vector3 propBefore = objectMotor.Position;
            Vector3 initialOffset = Vector3.ProjectOnPlane(propBefore - playerBefore, Vector3.up);
            Vector3 local = Quaternion.Euler(0f, -movement.GetMovementReferenceYaw(), 0f) * Vector3.right;
            input.MoveInput(new Vector2(local.x, local.z));
            float end = Time.time + 2.8f;
            while (Time.time < end)
            {
                Vector3 offset = Vector3.ProjectOnPlane(objectMotor.Position - movement.Motor.Position, Vector3.up);
                Assert.Less(Vector3.Distance(offset, initialOffset), 0.015f,
                    "The held pair must preserve horizontal spacing throughout the rug crossing.");
                yield return null;
            }
            Assert.That(interaction.IsPulling, Is.EqualTo(pull));
            input.MoveInput(Vector2.zero);
            yield return Advance(0.15f);
            float playerTravel = movement.Motor.Position.x - playerBefore.x;
            float propTravel = objectMotor.Position.x - propBefore.x;
            Assert.IsTrue(interaction.IsGrabbing);
            Assert.Greater(propTravel, 0.7f);
            Assert.That(propTravel, Is.EqualTo(playerTravel).Within(0.015f));
            Assert.Greater(objectMotor.Bounds.min.y, 0.03f);
            Assert.Greater(movement.Motor.Bounds.min.y, 0.03f);
            HeldInput.SetValue(interaction, false);
            yield return Advance(0.15f);
            Assert.IsFalse(objectMotor.Controlled);
            Assert.IsFalse(objectMotor.Body.isKinematic);
        }
        finally
        {
            Time.captureDeltaTime = previousCapture;
            Application.runInBackground = previousBackground;
            Object.DestroyImmediate(fixture);
        }
    }

    private static IEnumerator ExerciseGrab(string boxName, float frameTime)
    {
        yield return new EnterPlayMode();
        float previousCapture = Time.captureDeltaTime;
        bool previousBackground = Application.runInBackground;
        GameObject player = null;
        GameObject box = null;
        GameObject floor = null;
        GameObject freezeBindings = null;
        try
        {
            Application.runInBackground = true;
            CoreBootstrapper.EnsureInitialized();
            GameServices.Manager?.SetState(GameState.Playing);
            yield return null;
            float bootDeadline = Time.realtimeSinceStartup + 30f;
            while (GameServices.SceneFlow != null && GameServices.SceneFlow.IsTransitioning &&
                Time.realtimeSinceStartup < bootDeadline)
            {
                yield return null;
            }
            Assert.That(GameServices.SceneFlow == null || !GameServices.SceneFlow.IsTransitioning, Is.True,
                "Scene loading must finish before the grab fixture is created.");
            GameServices.Manager?.SetState(GameState.Playing);
            Time.captureDeltaTime = frameTime;
            Vector3 origin = new Vector3(720f, 720f, 720f);
            floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.position = origin - Vector3.up * 0.1f;
            floor.transform.localScale = new Vector3(12f, 0.2f, 12f);
            player = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/04.Prefabs/Chapter01/CH01_Player.prefab"));
            box = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/04.Prefabs/Chapter01/Gameplay/Movable/" + boxName + ".prefab"));
            ThirdPersonController movement = player.GetComponentInChildren<ThirdPersonController>();
            MovementMotor motor = movement.Motor;
            Collider character = movement.GetComponent<CapsuleCollider>();
            ForwardInteractionController interaction = movement.GetComponent<ForwardInteractionController>();
            StarterAssetsInputs input = movement.GetComponent<StarterAssetsInputs>();
            PlayerStateController state = movement.GetComponent<PlayerStateController>();
            movement.GetComponent<UnityEngine.InputSystem.PlayerInput>().enabled = false;
            input.MoveInput(Vector2.zero);
            motor.Teleport(origin + Vector3.up * 0.05f, Quaternion.identity);
            movement.ResetVerticalVelocity();

            Rigidbody body = box.GetComponent<Rigidbody>();
            MovableObject movable = box.GetComponent<MovableObject>();
            SerializedObject objectSettings = new SerializedObject(movable);
            objectSettings.FindProperty("slideSoundId").intValue = 0;
            objectSettings.ApplyModifiedPropertiesWithoutUndo();
            body.position += origin + Vector3.forward * 0.5f - box.transform.position;
            Physics.SyncTransforms();
            Bounds bounds = GetSolidBounds(box);
            body.position += Vector3.up * (origin.y + 0.002f - bounds.min.y);
            Physics.SyncTransforms();
            yield return Advance(0.6f);
            HeldInput.SetValue(interaction, true);
            yield return Advance(0.15f);
            Assert.That(interaction.IsGrabbing, Is.True);
            Assert.That(movement.LockMoveRotation, Is.True);
            Assert.That(movement.SpeedMultiplier, Is.EqualTo(0.5f));
            foreach (Collider collider in box.GetComponentsInChildren<Collider>())
            {
                if (!collider.isTrigger)
                {
                    Assert.That(Physics.GetIgnoreCollision(character, collider), Is.False);
                }
            }

            Quaternion grabbedRotation = movement.transform.rotation;
            Vector3 forward = movement.transform.forward;
            Vector3 right = movement.transform.right;
            Vector3[] directions =
            {
                right, -right, forward, -forward,
                (forward + right).normalized, (-forward - right).normalized,
                (forward - right).normalized, (-forward + right).normalized
            };
            List<object> measurements = new List<object>();
            for (int i = 0; i < directions.Length; i++)
            {
                Vector3 direction = directions[i];
                Vector3 local = Quaternion.Euler(0f, -movement.GetMovementReferenceYaw(), 0f) * direction;
                input.MoveInput(new Vector2(local.x, local.z));
                Vector3 actorBefore = movement.transform.position;
                Vector3 boxBefore = body.position;
                yield return Advance(0.45f);
                Vector3 actorDelta = Vector3.ProjectOnPlane(movement.transform.position - actorBefore, Vector3.up);
                Vector3 boxDelta = Vector3.ProjectOnPlane(body.position - boxBefore, Vector3.up);
                Assert.That(Vector3.Dot(actorDelta, direction), Is.GreaterThan(0.04f),
                    $"Player must move in grab direction {i}: {direction}, actual={actorDelta}.");
                Assert.That(Vector3.Dot(boxDelta, direction), Is.GreaterThan(0.04f),
                    $"{boxName} must follow direction {i}: {direction}, actual={boxDelta}.");
                Assert.That(Vector3.Dot(actorDelta.normalized, direction), Is.GreaterThan(0.95f));
                Assert.That(Vector3.Dot(boxDelta.normalized, direction), Is.GreaterThan(0.95f));
                Assert.That(Quaternion.Angle(grabbedRotation, movement.transform.rotation), Is.LessThan(0.1f));
                Assert.That(interaction.IsMovingObject, Is.True);
                Assert.That(interaction.IsGrabbing, Is.True);
                bool pulling = Vector3.Dot(direction, forward) < -0.25f;
                Assert.That(interaction.IsPulling, Is.EqualTo(pulling));
                Assert.That(state.ActionState, Is.EqualTo(pulling ? PlayerMoveState.Pull : PlayerMoveState.Push));
                measurements.Add(new { direction = direction.ToString("F3"), actorDelta = actorDelta.ToString("F4"),
                    boxDelta = boxDelta.ToString("F4"), pulling });

                input.MoveInput(Vector2.zero);
                yield return Advance(0.1f);
                Vector3 stoppedActor = movement.transform.position;
                Vector3 stoppedBox = body.position;
                yield return Advance(0.2f);
                Assert.That(Vector3.ProjectOnPlane(movement.transform.position - stoppedActor, Vector3.up).magnitude,
                    Is.LessThan(0.01f));
                Assert.That(Vector3.ProjectOnPlane(body.position - stoppedBox, Vector3.up).magnitude,
                    Is.LessThan(0.01f));
                Assert.That(interaction.IsMovingObject, Is.False);
                Assert.That(interaction.IsGrabbing, Is.True);
            }

            Vector3 blockedLocal = Quaternion.Euler(0f, -movement.GetMovementReferenceYaw(), 0f) * right;
            input.MoveInput(new Vector2(blockedLocal.x, blockedLocal.z));
            yield return Advance(0.2f);
            GameServices.Manager.SetState(GameState.Cutscene);
            yield return Advance(0.1f);
            Vector3 blockedActor = movement.transform.position;
            Vector3 blockedBox = body.position;
            yield return Advance(0.2f);
            Assert.That(Vector3.ProjectOnPlane(movement.transform.position - blockedActor, Vector3.up).magnitude,
                Is.LessThan(0.01f), "Cutscenes must stop held player movement.");
            Assert.That(Vector3.ProjectOnPlane(body.position - blockedBox, Vector3.up).magnitude,
                Is.LessThan(0.01f), "Cutscenes must clear the persistent object movement request.");
            Assert.That(interaction.IsMovingObject, Is.False);
            Assert.That(interaction.IsGrabbing, Is.True);
            input.MoveInput(Vector2.zero);
            GameServices.Manager.SetState(GameState.Playing);
            HeldInput.SetValue(interaction, false);
            yield return Advance(0.15f);
            Assert.That(interaction.IsGrabbing, Is.False);
            Assert.That(movement.LockMoveRotation, Is.False);
            Assert.That(movement.SpeedMultiplier, Is.EqualTo(1f));
            Assert.That(state.HasActionState, Is.False);
            HeldInput.SetValue(interaction, true);
            yield return Advance(0.15f);
            Assert.That(interaction.IsGrabbing, Is.True, "The target can be grabbed again after release.");

            freezeBindings = new GameObject("GrabFreezeValidation");
            ChapterSceneBindings bindings = freezeBindings.AddComponent<ChapterSceneBindings>();
            freezeBindings.GetComponent<ChapterStateRestorer>().enabled = false;
            SaveableWorldTransform saveable = box.GetComponent<SaveableWorldTransform>();
            if (saveable == null)
            {
                saveable = box.AddComponent<SaveableWorldTransform>();
            }
            SerializedObject bindingSettings = new SerializedObject(bindings);
            bindingSettings.FindProperty("player").objectReferenceValue = movement.GetComponent<CharacterController>();
            bindingSettings.FindProperty("movableObjects").arraySize = 1;
            bindingSettings.FindProperty("movableObjects").GetArrayElementAtIndex(0).objectReferenceValue = saveable;
            bindingSettings.ApplyModifiedPropertiesWithoutUndo();
            bindings.SetFrozen(true);
            Assert.IsFalse(interaction.IsGrabbing);
            Assert.IsTrue(body.isKinematic);
            Assert.IsTrue(motor.Suspended);
            Vector3 frozenBox = body.position;
            yield return Advance(0.1f);
            Assert.That(Vector3.Distance(body.position, frozenBox), Is.LessThan(0.001f));
            bindings.SetFrozen(false);
            Assert.IsFalse(body.isKinematic, "Unfreezing must restore the released object's original dynamic state.");
            Assert.IsFalse(motor.Suspended);
            Assert.IsTrue(motor.Controlled);
            HeldInput.SetValue(interaction, true);
            yield return Advance(0.15f);
            Assert.IsTrue(interaction.IsGrabbing);
            interaction.enabled = false;
            Assert.That(interaction.IsGrabbing, Is.False);
            Assert.That(movement.LockMoveRotation, Is.False);
            Assert.That(movement.SpeedMultiplier, Is.EqualTo(1f));
            Vector3 beforeFreeMove = movement.transform.position;
            Vector3 freeDirection = -right;
            Vector3 freeLocal = Quaternion.Euler(0f, -movement.GetMovementReferenceYaw(), 0f) * freeDirection;
            input.MoveInput(new Vector2(freeLocal.x, freeLocal.z));
            yield return Advance(0.4f);
            Assert.That(Vector3.Dot(movement.transform.position - beforeFreeMove, freeDirection), Is.GreaterThan(0.08f));
            Assert.That(Quaternion.Angle(grabbedRotation, movement.transform.rotation), Is.GreaterThan(45f));
            System.IO.Directory.CreateDirectory("Temp/GrabDirectionValidation");
            System.IO.File.WriteAllText("Temp/GrabDirectionValidation/" + boxName + ".json",
                Newtonsoft.Json.JsonConvert.SerializeObject(measurements, Newtonsoft.Json.Formatting.Indented));
        }
        finally
        {
            Time.captureDeltaTime = previousCapture;
            Application.runInBackground = previousBackground;
            Object.DestroyImmediate(freezeBindings);
            Object.DestroyImmediate(player);
            Object.DestroyImmediate(box);
            Object.DestroyImmediate(floor);
        }
    }

    private static Bounds GetSolidBounds(GameObject target)
    {
        Bounds bounds = new Bounds();
        bool initialized = false;
        foreach (Collider collider in target.GetComponentsInChildren<Collider>())
        {
            if (!collider.enabled || collider.isTrigger || collider.bounds.size.sqrMagnitude < 0.00000001f)
            {
                continue;
            }
            if (!initialized)
            {
                bounds = collider.bounds;
                initialized = true;
            }
            else
            {
                bounds.Encapsulate(collider.bounds);
            }
        }
        return bounds;
    }

    private static IEnumerator Advance(float seconds)
    {
        float deadline = Time.time + seconds;
        while (Time.time < deadline)
        {
            yield return null;
        }
    }
}
