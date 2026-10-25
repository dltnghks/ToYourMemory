using System.Reflection;
using NUnit.Framework;
using StarterAssets;
using UnityEditor;
using UnityEngine;

public sealed class GrabMovementTests
{
    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
    private readonly Vector3 origin = new Vector3(4000f, 4000f, 4000f);
    private GameObject actor;
    private GameObject box;
    private GameObject floor;
    private GameObject wall;
    private ThirdPersonController movement;
    private ForwardInteractionController interaction;
    private StarterAssetsInputs input;
    private CharacterController character;
    private MovableObject movable;
    private Rigidbody body;
    private BoxCollider boxCollider;
    private PlayerMovementProfile profile;
    private ForwardInteractionSettings settings;

    [SetUp]
    public void SetUp()
    {
        floor = new GameObject("GrabMovementFloor");
        floor.transform.position = origin - Vector3.up * 0.1f;
        floor.AddComponent<BoxCollider>().size = new Vector3(20f, 0.2f, 20f);
        actor = new GameObject("GrabMovementActor");
        actor.layer = 8;
        actor.transform.position = origin;
        actor.transform.localScale = Vector3.one * 0.25f;
        character = actor.AddComponent<CharacterController>();
        character.height = 1.2f;
        character.radius = 0.52f;
        character.center = Vector3.up * 0.6f;
        character.skinWidth = 0.01f;
        character.stepOffset = 0f;
        movement = actor.AddComponent<ThirdPersonController>();
        interaction = actor.AddComponent<ForwardInteractionController>();
        input = actor.GetComponent<StarterAssetsInputs>();
        profile = ScriptableObject.CreateInstance<PlayerMovementProfile>();
        SerializedObject movementSettings = new SerializedObject(profile);
        movementSettings.FindProperty("moveSpeed").floatValue = 0.75f;
        movementSettings.FindProperty("groundedRadius").floatValue = 0.52f;
        movementSettings.ApplyModifiedPropertiesWithoutUndo();
        movement.SetMovementProfile(profile);
        Invoke(movement, "Awake");
        typeof(ThirdPersonController).GetField("_mainCamera", PrivateInstance).SetValue(movement, null);
        settings = ScriptableObject.CreateInstance<ForwardInteractionSettings>();
        SerializedObject grabSettings = new SerializedObject(settings);
        grabSettings.FindProperty("forwardProbeDistance").floatValue = 0.5f;
        grabSettings.FindProperty("forwardProbeRadius").floatValue = 0.1f;
        grabSettings.FindProperty("forwardProbeHeight").floatValue = 0.15f;
        grabSettings.FindProperty("logGrabEvents").boolValue = false;
        grabSettings.ApplyModifiedPropertiesWithoutUndo();
        typeof(ForwardInteractionController).GetField("settings", PrivateInstance).SetValue(interaction, settings);
        Invoke(interaction, "Awake");
        typeof(ForwardInteractionController).GetField("forwardInteractionHeld", PrivateInstance).SetValue(interaction, true);
        box = new GameObject("GrabMovementBox");
        box.transform.position = origin + new Vector3(0f, 0.15f, 0.3f);
        boxCollider = box.AddComponent<BoxCollider>();
        boxCollider.size = Vector3.one * 0.3f;
        body = box.AddComponent<Rigidbody>();
        body.useGravity = false;
        movable = box.AddComponent<MovableObject>();
        Invoke(movable, "Awake");
        Physics.SyncTransforms();
        for (int i = 0; i < 4; i++)
        {
            character.Move(Vector3.down * 0.01f);
        }
        Invoke(movement, "GroundedCheck");
        Invoke(interaction, "PrepareMovement", Time.fixedDeltaTime);
        Assert.IsTrue(interaction.IsGrabbing, "The grounded actor must acquire the box in front.");
    }

    [TearDown]
    public void TearDown()
    {
        if (movable != null)
        {
            movable.EndForwardInteraction(actor);
        }
        Object.DestroyImmediate(actor);
        Object.DestroyImmediate(box);
        Object.DestroyImmediate(floor);
        if (wall != null)
        {
            Object.DestroyImmediate(wall);
        }
        Object.DestroyImmediate(profile);
        Object.DestroyImmediate(settings);
    }

    [Test]
    public void Push_AccelerationAndDisplacementMatch()
    {
        Vector3 actorStart = actor.transform.position;
        Vector3 boxStart = body.position;
        input.MoveInput(Vector2.up);
        float firstDistance = Tick();
        float lastDistance = firstDistance;
        for (int i = 0; i < 59; i++)
        {
            lastDistance = Tick();
        }
        Assert.Greater(lastDistance, firstDistance);
        Assert.Greater(actor.transform.position.z - actorStart.z, 0.2f);
        Assert.That(body.position.z - boxStart.z, Is.EqualTo(actor.transform.position.z - actorStart.z).Within(0.002f));
        Assert.LessOrEqual(lastDistance, 0.375f * Time.fixedDeltaTime + 0.001f);
    }

    [Test]
    public void MultiplePhysicsTicksWithoutRenderUpdate_KeepMovingTogether()
    {
        input.MoveInput(Vector2.up);
        Invoke(interaction, "Update");
        Tick(false);
        for (int i = 0; i < 10; i++)
        {
            Assert.Greater(Tick(false), 0f);
        }
    }

    [Test]
    public void AnalogAndDiagonalInput_UseSharedReducedSpeed()
    {
        input.analogMovement = true;
        input.MoveInput(new Vector2(0.25f, 0.25f));
        for (int i = 0; i < 60; i++)
        {
            Tick();
        }
        float distance = Tick();
        Assert.That(distance / Time.fixedDeltaTime, Is.EqualTo(0.75f * 0.5f * 0.25f).Within(0.025f));
        Assert.That(actor.transform.position.x, Is.EqualTo(origin.x).Within(0.001f));
    }

    [Test]
    public void ReleasingMoveInput_StopsBothImmediately()
    {
        input.MoveInput(Vector2.up);
        for (int i = 0; i < 20; i++)
        {
            Tick();
        }
        input.MoveInput(Vector2.zero);
        Assert.That(Tick(), Is.LessThan(0.001f));
        Assert.IsTrue(interaction.IsGrabbing);
        Assert.IsFalse(interaction.IsMovingObject);
    }

    [Test]
    public void Pull_UpdatesPlayerStateBeforeMovement()
    {
        input.MoveInput(Vector2.down);
        Tick();
        Assert.IsTrue(interaction.IsPulling);
        Assert.AreEqual(PlayerMoveState.Pull, actor.GetComponent<PlayerStateController>().CurrentState);
        Assert.Greater(Tick(), 0f);
        Assert.Less(actor.transform.position.z, origin.z);
    }

    [Test]
    public void SidewaysInput_DoesNotMoveEitherParticipant()
    {
        input.MoveInput(Vector2.right);
        Assert.That(Tick(), Is.LessThan(0.001f));
        Assert.IsFalse(interaction.IsMovingObject);
    }

    [Test]
    public void WallInFrontOfObject_StopsBothWithoutChangingOffset()
    {
        AddWall(0.8f);
        Vector3 offset = body.position - actor.transform.position;
        input.MoveInput(Vector2.up);
        for (int i = 0; i < 150; i++)
        {
            Tick();
        }
        Assert.LessOrEqual(boxCollider.bounds.max.z, wall.GetComponent<Collider>().bounds.min.z + 0.002f);
        Assert.That(Vector3.ProjectOnPlane(body.position - actor.transform.position - offset, Vector3.up).magnitude, Is.LessThan(0.003f));
        Assert.IsFalse(interaction.IsMovingObject);
    }

    [Test]
    public void WallBehindPlayer_StopsPullAndObjectTogether()
    {
        AddWall(-0.4f);
        Vector3 offset = body.position - actor.transform.position;
        input.MoveInput(Vector2.down);
        for (int i = 0; i < 150; i++)
        {
            Tick();
        }
        Assert.GreaterOrEqual(character.bounds.min.z, wall.GetComponent<Collider>().bounds.max.z - 0.002f);
        Assert.That(Vector3.ProjectOnPlane(body.position - actor.transform.position - offset, Vector3.up).magnitude, Is.LessThan(0.003f));
        Assert.IsFalse(interaction.IsMovingObject);
    }

    [Test]
    public void LosingGround_ReleasesGrabAndRestoresCollisionPair()
    {
        Assert.IsTrue(Physics.GetIgnoreCollision(character, boxCollider));
        character.enabled = false;
        actor.transform.position += Vector3.up * 0.5f;
        character.enabled = true;
        Physics.SyncTransforms();
        Invoke(movement, "FixedUpdate");
        Assert.IsFalse(interaction.IsGrabbing);
        Assert.IsFalse(Physics.GetIgnoreCollision(character, boxCollider));
    }

    [Test]
    public void TargetBehindPlayer_ReleasesGrab()
    {
        body.position = origin + new Vector3(0f, 0.15f, -0.3f);
        box.transform.position = body.position;
        Physics.SyncTransforms();
        Invoke(movement, "FixedUpdate");
        Assert.IsFalse(interaction.IsGrabbing);
        Assert.IsFalse(Physics.GetIgnoreCollision(character, boxCollider));
    }

    [Test]
    public void ReleasingGrabInput_RestoresMovementAndCollision()
    {
        typeof(ForwardInteractionController).GetField("forwardInteractionHeld", PrivateInstance).SetValue(interaction, false);
        Invoke(movement, "FixedUpdate");
        Assert.IsFalse(interaction.IsGrabbing);
        Assert.IsFalse(movement.LockMoveRotation);
        Assert.AreEqual(1f, movement.SpeedMultiplier);
        Assert.IsFalse(Physics.GetIgnoreCollision(character, boxCollider));
    }

    [Test]
    public void JumpRequest_ReleasesGrabBeforeMovingTheObject()
    {
        Vector3 boxBefore = body.position;
        input.JumpInput(true);
        input.JumpInput(false);
        Invoke(movement, "FixedUpdate");
        Assert.IsFalse(interaction.IsGrabbing);
        Assert.IsTrue(movement.IsJumping);
        Assert.Greater(actor.transform.position.y, origin.y + 0.02f);
        Assert.That((body.position - boxBefore).magnitude, Is.LessThan(0.001f));
        Assert.IsFalse(Physics.GetIgnoreCollision(character, boxCollider));
    }

    [Test]
    public void RenderUpdates_DoNotMovePlayerOrObject()
    {
        input.MoveInput(Vector2.up);
        Vector3 actorBefore = actor.transform.position;
        Vector3 boxBefore = body.position;
        for (int i = 0; i < 10; i++)
        {
            Invoke(interaction, "Update");
        }
        Assert.AreEqual(actorBefore, actor.transform.position);
        Assert.AreEqual(boxBefore, body.position);
        Assert.Greater(Tick(false) + Tick(false), 0f);
    }

    [Test]
    public void ReleasingGrabBetweenPhysicsTicks_ResumesNormalMovementOnce()
    {
        input.MoveInput(Vector2.up);
        for (int i = 0; i < 20; i++)
        {
            Tick(false);
        }
        typeof(ForwardInteractionController).GetField("forwardInteractionHeld", PrivateInstance).SetValue(interaction, false);
        Vector3 actorBefore = actor.transform.position;
        Vector3 boxBefore = body.position;
        Invoke(movement, "FixedUpdate");
        float distance = Vector3.ProjectOnPlane(actor.transform.position - actorBefore, Vector3.up).magnitude;
        Assert.IsFalse(interaction.IsGrabbing);
        Assert.AreEqual(profile.MoveSpeed, movement.RequestedMoveSpeed);
        Assert.Greater(distance, 0f);
        Assert.LessOrEqual(distance, profile.MoveSpeed * Time.fixedDeltaTime + 0.001f);
        Assert.AreEqual(boxBefore, body.position);
    }

    private float Tick(bool renderUpdate = true)
    {
        if (renderUpdate)
        {
            Invoke(interaction, "Update");
        }
        Vector3 actorBefore = actor.transform.position;
        Vector3 boxBefore = body.position;
        Invoke(movement, "FixedUpdate");
        Invoke(movable, "FixedUpdate");
        float actorDistance = Vector3.ProjectOnPlane(actor.transform.position - actorBefore, Vector3.up).magnitude;
        float boxDistance = Vector3.ProjectOnPlane(body.position - boxBefore, Vector3.up).magnitude;
        Assert.That(actorDistance, Is.EqualTo(boxDistance).Within(0.001f), "Each physics tick must move the actor and box by the same amount.");
        return actorDistance;
    }

    private void AddWall(float z)
    {
        wall = new GameObject("GrabMovementWall");
        wall.transform.position = origin + new Vector3(0f, 0.3f, z);
        wall.AddComponent<BoxCollider>().size = new Vector3(2f, 0.6f, 0.1f);
        Physics.SyncTransforms();
    }

    private static void Invoke(object target, string method, params object[] arguments)
    {
        target.GetType().GetMethod(method, PrivateInstance).Invoke(target, arguments);
    }
}
