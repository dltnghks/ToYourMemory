using NUnit.Framework;
using System.Reflection;
using StarterAssets;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class PlayerJumpTimingTests
{
    private Scene scene;
    private PhysicsScene physicsScene;
    private ThirdPersonController player;
    private StarterAssetsInputs input;
    private PlayerMovementProfile profile;
    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

    [SetUp]
    public void SetUp()
    {
        scene = EditorSceneManager.NewPreviewScene();
        physicsScene = scene.GetPhysicsScene();
        GameObject floor = new GameObject("Floor");
        SceneManager.MoveGameObjectToScene(floor, scene);
        floor.transform.position = Vector3.down * 0.1f;
        floor.AddComponent<BoxCollider>().size = new Vector3(20f, 0.2f, 20f);

        GameObject actor = new GameObject("Player");
        SceneManager.MoveGameObjectToScene(actor, scene);
        CharacterController capsule = actor.AddComponent<CharacterController>();
        capsule.height = 1f;
        capsule.radius = 0.2f;
        capsule.center = Vector3.up * 0.5f;
        player = actor.AddComponent<ThirdPersonController>();
        profile = ScriptableObject.CreateInstance<PlayerMovementProfile>();
        SerializedObject settings = new SerializedObject(profile);
        settings.FindProperty("jumpTimeout").floatValue = 0.3f;
        settings.FindProperty("jumpBufferTime").floatValue = 0.1f;
        settings.FindProperty("coyoteTime").floatValue = 0.1f;
        settings.ApplyModifiedPropertiesWithoutUndo();
        player.SetMovementProfile(profile);
        Invoke("Awake");
        input = actor.GetComponent<StarterAssetsInputs>();
        Physics.SyncTransforms();
        player.Motor.RefreshGround();
        player.Grounded = true;
    }

    [TearDown]
    public void TearDown()
    {
        if (scene.IsValid() && scene.isLoaded)
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }
        Object.DestroyImmediate(profile);
    }

    [Test]
    public void BufferedJumpBeforeLanding_StartsWhenGrounded()
    {
        player.Grounded = false;
        TapJump();
        Invoke("UpdateJumpAssistance", 0.02f);
        Invoke("TryStartJump", false);
        Assert.LessOrEqual(player.Motor.VerticalVelocity, 0f);
        player.Grounded = true;
        Invoke("UpdateJumpAssistance", 0.02f);
        Invoke("TryStartJump", false);
        Assert.Greater(player.Motor.VerticalVelocity, 0f);
    }

    [Test]
    public void JumpBufferExpiresBeforeLateLanding()
    {
        player.Grounded = false;
        TapJump();
        Invoke("UpdateJumpAssistance", 0.02f);
        Invoke("UpdateJumpAssistance", 0.2f);
        player.Grounded = true;
        Invoke("UpdateJumpAssistance", 0.02f);
        Invoke("TryStartJump", false);
        Assert.LessOrEqual(player.Motor.VerticalVelocity, 0f);
    }

    [Test]
    public void CoyoteTime_AllowsJumpShortlyAfterLeavingSupport()
    {
        player.Grounded = true;
        Invoke("UpdateJumpAssistance", 0.02f);
        player.Grounded = false;
        TapJump();
        Invoke("UpdateJumpAssistance", 0.02f);
        Invoke("TryStartJump", false);
        Assert.Greater(player.Motor.VerticalVelocity, 0f);
    }

    [Test]
    public void CoyoteTime_ExpiresBeforeLateJump()
    {
        player.Grounded = true;
        Invoke("UpdateJumpAssistance", 0.02f);
        player.Grounded = false;
        Invoke("UpdateJumpAssistance", 0.2f);
        TapJump();
        Invoke("UpdateJumpAssistance", 0.02f);
        Invoke("TryStartJump", false);
        Assert.LessOrEqual(player.Motor.VerticalVelocity, 0f);
    }

    [Test]
    public void CooldownAndBlockedInput_RejectRepeatUntilAllowed()
    {
        TapJump();
        Invoke("UpdateJumpAssistance", 0.02f);
        Invoke("TryStartJump", false);
        Assert.Greater(player.Motor.VerticalVelocity, 0f);
        player.Motor.Launch(1f);
        player.Grounded = true;
        TapJump();
        Invoke("UpdateJumpAssistance", 0.02f);
        Invoke("TryStartJump", false);
        Assert.That(player.Motor.VerticalVelocity, Is.EqualTo(1f).Within(0.001f));
        Invoke("UpdateJumpCooldown", 0.4f);
        Invoke("TryStartJump", true);
        Assert.That(player.Motor.VerticalVelocity, Is.EqualTo(1f).Within(0.001f));
        Invoke("TryStartJump", false);
        Assert.Greater(player.Motor.VerticalVelocity, 1f);
    }

    [Test]
    public void GrabbingWithoutAxisConstraint_BlocksJumpButKeepsHorizontalControl()
    {
        player.ApplyGrabMovementConstraint(0.5f, Vector3.zero, 0f);
        input.MoveInput(Vector2.up);
        TapJump();
        Invoke("UpdateJumpAssistance", 0.02f);
        Invoke("TryStartJump", false);
        Assert.That(player.Motor.VerticalVelocity, Is.LessThanOrEqualTo(0f));
        Assert.That(player.IsJumping, Is.False);
        Assert.That(player.IsMovementBlocked, Is.False);
        Assert.That(player.SpeedMultiplier, Is.EqualTo(0.5f));
        Assert.That(input.move, Is.EqualTo(Vector2.up));
    }

    [Test]
    public void Grabbing_DiscardsJumpBufferedBeforeGrabStarts()
    {
        TapJump();
        Invoke("UpdateJumpAssistance", 0.02f);
        player.ApplyGrabMovementConstraint(0.5f, Vector3.zero, 0f);
        player.ClearGrabMovementConstraint();
        Invoke("UpdateJumpAssistance", 0.02f);
        Invoke("TryStartJump", false);
        Assert.That(player.Motor.VerticalVelocity, Is.LessThanOrEqualTo(0f));
        Assert.That(player.IsJumping, Is.False);
    }

    [Test]
    public void ReleasingGrab_DiscardsHeldJumpAndAllowsANewPress()
    {
        player.ApplyGrabMovementConstraint(0.5f, Vector3.zero, 0f);
        input.JumpInput(true);
        player.ClearGrabMovementConstraint();
        Invoke("UpdateJumpAssistance", 0.02f);
        Invoke("TryStartJump", false);
        Assert.That(player.Motor.VerticalVelocity, Is.LessThanOrEqualTo(0f));
        input.JumpInput(false);
        TapJump();
        Invoke("UpdateJumpAssistance", 0.02f);
        Invoke("TryStartJump", false);
        Assert.That(player.Motor.VerticalVelocity, Is.GreaterThan(0f));
        Assert.That(player.IsJumping, Is.True);
        Assert.That(player.SpeedMultiplier, Is.EqualTo(1f));
    }

    [Test]
    public void MovementAndJump_AwaitFixedUpdate()
    {
        input.MoveInput(Vector2.up);
        TapJump();
        Vector3 before = player.Motor.Position;
        for (int i = 0; i < 10; i++)
        {
            Invoke("Update");
        }
        Assert.That(player.Motor.Position, Is.EqualTo(before));
        Assert.IsFalse(player.IsJumping);
        Invoke("FixedUpdate");
        physicsScene.Simulate(Time.fixedDeltaTime);
        Assert.IsTrue(player.IsJumping);
        Assert.Greater(player.Motor.Position.y, before.y);
    }

    private void TapJump()
    {
        input.JumpInput(true);
        input.JumpInput(false);
    }

    private void Invoke(string methodName, params object[] arguments)
    {
        MethodInfo method = typeof(ThirdPersonController).GetMethod(methodName, PrivateInstance);
        Assert.That(method, Is.Not.Null, methodName);
        method.Invoke(player, arguments);
    }
}
