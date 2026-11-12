using System.Reflection;
using NUnit.Framework;
using StarterAssets;
using UnityEditor;
using UnityEngine;

public sealed class PlayerGroundingTests
{
    private GameObject player;
    private GameObject floor;
    private ThirdPersonController movement;
    private CharacterController controller;
    private PlayerMovementProfile profile;
    private readonly Vector3 testOrigin = new Vector3(3000f, 3000f, 3000f);
    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

    [SetUp]
    public void SetUp()
    {
        floor = new GameObject("GroundingTestFloor");
        floor.transform.position = testOrigin + Vector3.down * 0.1f;
        BoxCollider ground = floor.AddComponent<BoxCollider>();
        ground.size = new Vector3(4f, 0.2f, 4f);
        player = new GameObject("GroundingTestPlayer");
        player.layer = 8;
        player.transform.position = testOrigin;
        player.transform.localScale = Vector3.one * 0.25f;
        controller = player.AddComponent<CharacterController>();
        controller.height = 1.8f;
        controller.radius = 0.28f;
        controller.center = new Vector3(0f, 0.93f, 0f);
        controller.skinWidth = 0.02f;
        controller.stepOffset = 0.25f;
        movement = player.AddComponent<ThirdPersonController>();
        profile = ScriptableObject.CreateInstance<PlayerMovementProfile>();
        SerializedObject settings = new SerializedObject(profile);
        settings.FindProperty("jumpHeight").floatValue = 2.5f;
        settings.FindProperty("jumpTimeout").floatValue = 0.5f;
        settings.ApplyModifiedPropertiesWithoutUndo();
        movement.SetMovementProfile(profile);
        SetField("_controller", controller);
        SetField("groundedStepOffset", controller.stepOffset);
        Physics.SyncTransforms();
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(player);
        Object.DestroyImmediate(floor);
        Object.DestroyImmediate(profile);
    }

    [Test]
    public void GroundedCheck_AcceptsFloorUnderScaledFeet()
    {
        Invoke("GroundedCheck");
        Assert.IsTrue(movement.Grounded);
    }

    [Test]
    public void GroundedCheck_NarrowWalkableSlopeKeepsPhysicalSupport()
    {
        GameObject slope = new GameObject("NarrowWalkableSlope");
        try
        {
            slope.transform.position = testOrigin + Vector3.up * 0.2f;
            slope.transform.rotation = Quaternion.Euler(0f, 0f, 43f);
            slope.AddComponent<BoxCollider>().size = new Vector3(1.5f, 0.02f, 0.1f);
            controller.height = 1.2f;
            controller.radius = 0.52f;
            controller.center = new Vector3(0f, 0.62f, 0f);
            controller.skinWidth = 0.01f;
            controller.stepOffset = 0f;
            player.transform.position = testOrigin + Vector3.up * 0.65f;
            Physics.SyncTransforms();

            bool supported = false;
            for (int i = 0; i < 100 && !supported; i++)
            {
                supported = (controller.Move(Vector3.down * 0.01f) & CollisionFlags.Below) != 0;
            }

            Assert.IsTrue(supported, "The capsule must physically land on the walkable slope.");
            movement.Grounded = false;
            SetField("_verticalVelocity", -2f);

            Invoke("GroundedCheck");

            Assert.IsTrue(movement.Grounded,
                "A narrow walkable slope must support the player even when centre and outer-rim probes miss it.");
        }
        finally
        {
            Object.DestroyImmediate(slope);
        }
    }

    [Test]
    public void GroundedCheck_SmallInsetSupportKeepsJumpAvailable()
    {
        GameObject support = new GameObject("SmallInsetSupport");
        try
        {
            support.transform.position = testOrigin + new Vector3(0.0325f, 0.25f, 0f);
            support.AddComponent<BoxCollider>().size = new Vector3(0.02f, 0.02f, 0.02f);
            controller.height = 1.2f;
            controller.radius = 0.52f;
            controller.center = new Vector3(0f, 0.62f, 0f);
            controller.skinWidth = 0.01f;
            controller.stepOffset = 0f;
            player.transform.position = testOrigin + Vector3.up * 0.65f;
            Physics.SyncTransforms();

            bool supported = false;
            for (int i = 0; i < 100 && !supported; i++)
            {
                supported = (controller.Move(Vector3.down * 0.01f) & CollisionFlags.Below) != 0;
            }

            Assert.IsTrue(supported, "The capsule must physically land on the small inset support.");
            movement.Grounded = false;
            SetField("_verticalVelocity", -2f);
            Invoke("GroundedCheck");
            Assert.IsTrue(movement.Grounded, "A supported inner contact must not leave the player permanently airborne.");

            SetField("_jumpBufferDelta", 0.1f);
            SetField("_coyoteTimeDelta", 0.1f);
            SetField("_jumpTimeoutDelta", 0f);
            Invoke("TryStartJump", false);
            Assert.Greater(GetFloat("_verticalVelocity"), 0f);
        }
        finally
        {
            Object.DestroyImmediate(support);
        }
    }

    [Test]
    public void MoveCharacter_SteepSlopeDoesNotBecomeWalkableSupport()
    {
        GameObject slope = new GameObject("SteepSlope");
        try
        {
            slope.transform.position = testOrigin + Vector3.up * 0.2f;
            slope.transform.rotation = Quaternion.Euler(0f, 0f, 60f);
            slope.AddComponent<BoxCollider>().size = new Vector3(1.5f, 0.02f, 1f);
            controller.height = 1.2f;
            controller.radius = 0.52f;
            controller.center = new Vector3(0f, 0.62f, 0f);
            controller.skinWidth = 0.01f;
            controller.stepOffset = 0f;
            player.transform.position = testOrigin + Vector3.up * 0.65f;
            Physics.SyncTransforms();
            movement.Grounded = false;
            SetField("_verticalVelocity", -2f);

            Invoke("MoveCharacter", Vector3.down * 0.4f);

            Assert.AreNotEqual(CollisionFlags.None, controller.collisionFlags, "The capsule must contact the steep slope.");
            Assert.Greater(controller.bounds.min.y, testOrigin.y + 0.1f, "The floor must remain out of support range.");
            Assert.IsFalse(movement.Grounded, "Physical contact must not override the character's walkable slope limit.");
        }
        finally
        {
            Object.DestroyImmediate(slope);
        }
    }

    [Test]
    public void GroundedCheck_RejectsFloorTenCentimetersBelowFeet()
    {
        player.transform.position += Vector3.up * 0.1f;
        Physics.SyncTransforms();
        Invoke("GroundedCheck");
        Assert.IsFalse(movement.Grounded);
    }

    [Test]
    public void GroundedCheck_RejectsSupportWhileAscending()
    {
        SetField("_verticalVelocity", 1f);
        Invoke("GroundedCheck");
        Assert.IsFalse(movement.Grounded);
    }

    [Test]
    public void MoveCharacter_DisablesStepOnAscendingFrameEvenWithStaleGrounded()
    {
        movement.Grounded = true;
        SetField("_verticalVelocity", 1f);
        Invoke("MoveCharacter", Vector3.up * 0.01f);
        Assert.AreEqual(0f, controller.stepOffset);
        Assert.IsFalse(movement.Grounded);
    }

    [Test]
    public void MoveCharacter_DisablesStepWhileFalling()
    {
        player.transform.position += Vector3.up;
        Physics.SyncTransforms();
        movement.Grounded = false;
        SetField("_verticalVelocity", -1f);
        Invoke("MoveCharacter", Vector3.down * 0.01f);
        Assert.AreEqual(0f, controller.stepOffset);
    }

    [Test]
    public void MoveCharacter_RestoresStepWhenSupported()
    {
        controller.stepOffset = 0f;
        SetField("_verticalVelocity", -1f);
        Invoke("GroundedCheck");
        Invoke("MoveCharacter", Vector3.zero);
        Assert.AreEqual(0.25f, controller.stepOffset);
        Assert.IsTrue(movement.Grounded);
    }

    [Test]
    public void MoveCharacter_FallingAgainstSideDoesNotGainHeight()
    {
        GameObject obstacle = new GameObject("GroundingTestObstacle");
        try
        {
            obstacle.transform.position = testOrigin + new Vector3(0.12f, 0.2f, 0f);
            obstacle.AddComponent<BoxCollider>().size = new Vector3(0.1f, 0.4f, 0.4f);
            player.transform.position = testOrigin + Vector3.up * 0.1f;
            Physics.SyncTransforms();
            movement.Grounded = false;
            SetField("_verticalVelocity", -1f);
            float previousHeight = player.transform.position.y;
            Invoke("MoveCharacter", new Vector3(0.02f, -0.01f, 0f));
            Assert.LessOrEqual(player.transform.position.y, previousHeight + 0.001f);
            Assert.AreEqual(0f, controller.stepOffset);
        }
        finally
        {
            Object.DestroyImmediate(obstacle);
        }
    }

    [Test]
    public void MoveCharacter_LandsOnTopFromAbove()
    {
        player.transform.position += Vector3.up * 0.1f;
        Physics.SyncTransforms();
        movement.Grounded = false;
        SetField("_verticalVelocity", -1f);
        Invoke("MoveCharacter", Vector3.down * 0.2f);
        Assert.IsTrue(movement.Grounded);
    }

    [Test]
    public void GroundedCheck_AfterPhysicsSettlesScaledPlayer_AllowsJump()
    {
        player.transform.position += Vector3.up * 0.2f;
        Physics.SyncTransforms();
        for (int i = 0; i < 60; i++)
        {
            controller.Move(Vector3.down * 0.01f);
        }

        Assert.IsTrue(controller.isGrounded);
        SetField("_verticalVelocity", -2f);
        Invoke("GroundedCheck");
        Assert.IsTrue(movement.Grounded, "Physical skin separation must still count as supported.");
        SetField("_jumpBufferDelta", 0.1f);
        SetField("_coyoteTimeDelta", 0.1f);
        SetField("_jumpTimeoutDelta", 0f);
        Invoke("TryStartJump", false);
        float velocity = (float)typeof(ThirdPersonController)
            .GetField("_verticalVelocity", PrivateInstance).GetValue(movement);
        Assert.Greater(velocity, 0f);
        Assert.IsFalse(movement.Grounded);
    }

    [Test]
    public void MoveCharacter_CapsuleRimOutsideFeet_DoesNotGrantGrounding()
    {
        GameObject obstacle = new GameObject("RimSupport");
        try
        {
            obstacle.transform.position = testOrigin + new Vector3(0.27f, 0.2f, 0f);
            obstacle.AddComponent<BoxCollider>().size = new Vector3(0.4f, 0.4f, 0.4f);
            player.transform.position = testOrigin + new Vector3(0.003f, 0.365f, 0f);
            Physics.SyncTransforms();
            movement.Grounded = false;
            SetField("_verticalVelocity", -10f);
            Invoke("MoveCharacter", new Vector3(0.001f, -0.02f, 0f));
            Assert.IsTrue((controller.collisionFlags & CollisionFlags.Below) != 0);
            Assert.IsFalse(movement.Grounded, "Body contact outside the foot area must not count as standing.");
            Assert.AreNotEqual(-2f, GetFloat("_verticalVelocity"), "Unsupported contact must not reset falling speed to the grounded bias.");
        }
        finally
        {
            Object.DestroyImmediate(obstacle);
        }
    }

    [Test]
    public void JumpCooldown_ExpiresDuringFlight_AndAllowsBufferedLandingJump()
    {
        SerializedObject settings = new SerializedObject(profile);
        settings.FindProperty("jumpTimeout").floatValue = 0.3f;
        settings.ApplyModifiedPropertiesWithoutUndo();
        SetField("_jumpBufferDelta", 0.1f);
        SetField("_coyoteTimeDelta", 0.1f);
        SetField("_jumpTimeoutDelta", 0f);
        Invoke("TryStartJump", false);
        Assert.AreEqual(0.3f, GetFloat("_jumpTimeoutDelta"));
        Assert.IsFalse(movement.Grounded);
        Invoke("UpdateJumpCooldown", 0.4f);
        Assert.AreEqual(0f, GetFloat("_jumpTimeoutDelta"));

        movement.Grounded = true;
        SetField("_verticalVelocity", -2f);
        SetField("_jumpBufferDelta", 0.08f);
        SetField("_coyoteTimeDelta", 0.1f);
        Invoke("TryStartJump", false);
        Assert.Greater(GetFloat("_verticalVelocity"), 0f);
        Assert.IsFalse(movement.Grounded);
    }

    [Test]
    public void JumpCooldown_StillRejectsEarlyRepeatAndBlockedInput()
    {
        SetField("_jumpBufferDelta", 0.1f);
        SetField("_coyoteTimeDelta", 0.1f);
        SetField("_jumpTimeoutDelta", 0.2f);
        SetField("_verticalVelocity", -2f);
        Invoke("TryStartJump", false);
        Assert.AreEqual(-2f, GetFloat("_verticalVelocity"));
        Invoke("UpdateJumpCooldown", 0.3f);
        Invoke("TryStartJump", true);
        Assert.AreEqual(-2f, GetFloat("_verticalVelocity"));
    }

    [Test]
    public void Update_WaitsForPhysicsTickBeforeMovingOrJumping()
    {
        Invoke("Awake");
        StarterAssetsInputs input = player.GetComponent<StarterAssetsInputs>();
        input.MoveInput(Vector2.up);
        input.JumpInput(true);
        input.JumpInput(false);
        Vector3 before = player.transform.position;
        for (int i = 0; i < 10; i++)
        {
            Invoke("Update");
        }
        Assert.AreEqual(before, player.transform.position);
        Assert.IsFalse(movement.IsJumping);
        Invoke("FixedUpdate");
        Assert.IsTrue(movement.IsJumping);
        Assert.Greater(player.transform.position.y, before.y);
    }

    [Test]
    public void Update_DiscardsJumpQueuedWhilePhysicsIsPaused()
    {
        Invoke("Awake");
        StarterAssetsInputs input = player.GetComponent<StarterAssetsInputs>();
        float previousTimeScale = Time.timeScale;
        try
        {
            Time.timeScale = 0f;
            input.JumpInput(true);
            input.JumpInput(false);
            Invoke("Update");
            Time.timeScale = 1f;
            Invoke("FixedUpdate");
            Assert.IsFalse(movement.IsJumping);
            Assert.IsTrue(movement.Grounded);
        }
        finally
        {
            Time.timeScale = previousTimeScale;
        }
    }

    [Test]
    public void FixedUpdate_MovesWithoutAnyRenderUpdates()
    {
        Invoke("Awake");
        SetField("_mainCamera", null);
        StarterAssetsInputs input = player.GetComponent<StarterAssetsInputs>();
        input.MoveInput(Vector2.up);
        Vector3 before = player.transform.position;
        for (int i = 0; i < 15; i++)
        {
            Invoke("FixedUpdate");
        }
        Assert.Greater(player.transform.position.z - before.z, 0.1f);
        Assert.IsTrue(movement.Grounded);
    }

    [Test]
    public void FixedUpdate_ShortJumpTapIsConsumedOnce()
    {
        Invoke("Awake");
        StarterAssetsInputs input = player.GetComponent<StarterAssetsInputs>();
        input.JumpInput(true);
        input.JumpInput(false);
        Invoke("FixedUpdate");
        Assert.IsTrue(movement.IsJumping);
        Assert.Greater(player.transform.position.y, testOrigin.y);
        bool landed = false;
        for (int i = 0; i < 150; i++)
        {
            Invoke("FixedUpdate");
            landed |= movement.Grounded;
            if (landed)
            {
                Assert.IsFalse(movement.IsJumping, "A consumed tap must not trigger another jump after landing.");
            }
        }
        Assert.IsTrue(landed);
    }

    [Test]
    public void FixedUpdate_ExpiresJumpBufferWithoutRenderUpdates()
    {
        Invoke("Awake");
        player.transform.position += Vector3.up * 2f;
        Physics.SyncTransforms();
        StarterAssetsInputs input = player.GetComponent<StarterAssetsInputs>();
        input.JumpInput(true);
        input.JumpInput(false);
        for (int i = 0; i < 100; i++)
        {
            Invoke("FixedUpdate");
            Assert.IsFalse(movement.IsJumping, "A tap long before landing must expire on the physics clock.");
        }
        Assert.IsTrue(movement.Grounded);
    }

    [Test]
    public void ResetVerticalVelocity_DiscardsQueuedJump()
    {
        Invoke("Awake");
        StarterAssetsInputs input = player.GetComponent<StarterAssetsInputs>();
        input.JumpInput(true);
        input.JumpInput(false);
        movement.ResetVerticalVelocity();
        Invoke("FixedUpdate");
        Assert.IsFalse(movement.IsJumping);
        Assert.IsTrue(movement.Grounded);
    }

    [Test]
    public void DesiredSpeed_BuildsDespiteZeroPhysicalVelocity_AndStopsOnRelease()
    {
        Assert.AreEqual(Vector3.zero, controller.velocity);
        for (int i = 0; i < 30; i++)
        {
            Invoke("UpdateDesiredSpeed", 0.5f, 1f / 60f);
        }
        Assert.Greater(GetFloat("_speed"), 0.49f);
        Assert.LessOrEqual(GetFloat("_speed"), 0.5f);
        Invoke("UpdateDesiredSpeed", 0f, 1f / 60f);
        Assert.AreEqual(0f, GetFloat("_speed"));
    }

    [Test]
    public void FootSupport_WalkableSlopeUnderFeet_RemainsStableWithoutInput()
    {
        GameObject slope = CreateSlope(30f, 1f, 0f);
        try
        {
            Assert.IsTrue(movement.Grounded);
            Assert.IsFalse(movement.IsSliding);
            Vector3 start = player.transform.position;
            AdvanceGravity(60, 1f / 60f);
            Assert.IsTrue(movement.Grounded);
            Assert.IsFalse(movement.IsSliding);
            Assert.Less((player.transform.position - start).magnitude, 0.02f);
        }
        finally
        {
            Object.DestroyImmediate(slope);
        }
    }

    [TestCase(1f / 30f)]
    [TestCase(1f / 120f)]
    public void FootSupport_OnlyBodyTouchesWalkableSlope_SlidesWithoutInput(float deltaTime)
    {
        GameObject slope = CreateSlope(35f, 0.03f, 0.11f);
        try
        {
            Assert.IsFalse(movement.Grounded, "The thin surface is outside the foot area.");
            Assert.IsTrue(movement.IsSliding, "Physical body support must become a slide instead of a grounded state.");
            Vector3 start = player.transform.position;
            AdvanceGravity(Mathf.RoundToInt(0.5f / deltaTime), deltaTime);
            Vector3 displacement = player.transform.position - start;
            Assert.Greater(new Vector2(displacement.x, displacement.z).magnitude, 0.03f);
            Assert.Less(displacement.y, -0.02f);
        }
        finally
        {
            Object.DestroyImmediate(slope);
        }
    }

    [Test]
    public void FootSupport_SteepSlope_SlidesDownhillWithoutInput()
    {
        GameObject slope = CreateSlope(60f, 1f, 0f);
        try
        {
            Assert.IsFalse(movement.Grounded);
            Assert.IsTrue(movement.IsSliding);
            Vector3 start = player.transform.position;
            AdvanceGravity(20, 1f / 60f);
            Assert.Less(player.transform.position.x, start.x - 0.03f);
            Assert.Less(player.transform.position.y, start.y - 0.03f);
            Assert.AreEqual(0f, controller.stepOffset);
        }
        finally
        {
            Object.DestroyImmediate(slope);
        }
    }

    [Test]
    public void FootSupport_AfterSlidingOffSlope_LandsAndClearsSlide()
    {
        GameObject slope = CreateSlope(60f, 1f, 0f);
        try
        {
            floor.SetActive(true);
            Physics.SyncTransforms();
            AdvanceGravity(240, 1f / 60f);
            Assert.IsTrue(movement.Grounded);
            Assert.IsFalse(movement.IsSliding);
            Assert.AreEqual(Vector3.zero, movement.SlideVelocity);
            Assert.That(controller.bounds.min.y - testOrigin.y, Is.InRange(-0.01f, 0.04f));
        }
        finally
        {
            Object.DestroyImmediate(slope);
        }
    }

    [Test]
    public void FootSupport_ResetDuringSlide_ClearsMotion()
    {
        GameObject slope = CreateSlope(60f, 1f, 0f);
        try
        {
            AdvanceGravity(5, 1f / 60f);
            Assert.IsTrue(movement.IsSliding);
            Assert.Greater(movement.SlideVelocity.sqrMagnitude, 0f);
            movement.ResetVerticalVelocity();
            Assert.IsFalse(movement.IsSliding);
            Assert.AreEqual(Vector3.zero, movement.SlideVelocity);
            Assert.AreEqual(0f, GetFloat("_verticalVelocity"));
        }
        finally
        {
            Object.DestroyImmediate(slope);
        }
    }

    [Test]
    public void FootSupport_SlideSpeedLimit_BoundsDisplacement()
    {
        GameObject slope = CreateSlope(60f, 1f, 0f);
        try
        {
            SerializedObject settings = new SerializedObject(profile);
            settings.FindProperty("maxSlideSpeed").floatValue = 0.3f;
            settings.ApplyModifiedPropertiesWithoutUndo();
            Vector3 start = player.transform.position;
            AdvanceGravity(60, 1f / 60f);
            float distance = (player.transform.position - start).magnitude;
            Assert.That(distance, Is.InRange(0.1f, 0.36f));
            Assert.LessOrEqual(movement.SlideVelocity.magnitude, 0.3001f);
        }
        finally
        {
            Object.DestroyImmediate(slope);
        }
    }

    private GameObject CreateSlope(float angle, float width, float sideOffset)
    {
        floor.SetActive(false);
        controller.height = 1.2f;
        controller.radius = 0.52f;
        controller.center = new Vector3(0f, 0.6f, 0f);
        controller.skinWidth = 0.01f;
        controller.stepOffset = 0f;
        SerializedObject settings = new SerializedObject(profile);
        settings.FindProperty("groundedRadius").floatValue = 0.52f;
        settings.FindProperty("groundedOffset").floatValue = -0.04f;
        settings.ApplyModifiedPropertiesWithoutUndo();

        GameObject slope = new GameObject("FootSupportTestSlope");
        slope.transform.position = testOrigin + new Vector3(0f, 0.8f, sideOffset);
        slope.transform.rotation = Quaternion.Euler(0f, 0f, angle);
        slope.AddComponent<BoxCollider>().size = new Vector3(1.2f, 0.04f, width);
        player.transform.position = testOrigin + Vector3.up * 1.4f;
        Physics.SyncTransforms();
        for (int i = 0; i < 120; i++)
        {
            if (controller.Move(Vector3.down * 0.01f) != CollisionFlags.None)
            {
                break;
            }
        }

        movement.Grounded = false;
        SetField("_verticalVelocity", -2f);
        Invoke("GroundedCheck");
        return slope;
    }

    private void AdvanceGravity(int frames, float deltaTime)
    {
        for (int i = 0; i < frames; i++)
        {
            Invoke("GroundedCheck");
            Invoke("UpdateGravity", deltaTime);
            Vector3 velocity = movement.IsSliding
                ? movement.SlideVelocity
                : Vector3.up * GetFloat("_verticalVelocity");
            Invoke("MoveCharacter", velocity * deltaTime);
        }
    }

    private float GetFloat(string name)
    {
        return (float)typeof(ThirdPersonController).GetField(name, PrivateInstance).GetValue(movement);
    }

    private void SetField(string name, object value)
    {
        typeof(ThirdPersonController).GetField(name, PrivateInstance).SetValue(movement, value);
    }

    private void Invoke(string name, params object[] arguments)
    {
        typeof(ThirdPersonController).GetMethod(name, PrivateInstance).Invoke(movement, arguments);
    }
}
