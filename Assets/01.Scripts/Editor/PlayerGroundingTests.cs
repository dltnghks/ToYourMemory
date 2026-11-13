using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class PlayerGroundingTests
{
    private Scene scene;
    private PhysicsScene physicsScene;
    private const float Tick = 0.02f;

    [SetUp]
    public void SetUp()
    {
        scene = EditorSceneManager.NewPreviewScene();
        physicsScene = scene.GetPhysicsScene();
    }

    [TearDown]
    public void TearDown()
    {
        if (scene.IsValid() && scene.isLoaded)
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }
    }

    [TestCase(1f)]
    [TestCase(0.25f)]
    public void Character_ScaledFeetRecognizeFloor(float scale)
    {
        CreateBox("Floor", new Vector3(0f, -0.1f, 0f), new Vector3(10f, 0.2f, 10f));
        MovementMotor motor = CreateCharacter(Vector3.zero, scale);
        SyncAndRefresh(motor);
        Assert.That(motor.Bounds.min.y, Is.EqualTo(0f).Within(0.005f));
        Assert.IsTrue(motor.Grounded);
    }

    [Test]
    public void Character_UnsupportedFeetDoNotCountAsGrounded()
    {
        CreateBox("Floor", new Vector3(0f, -0.1f, 0f), new Vector3(10f, 0.2f, 10f));
        MovementMotor motor = CreateCharacter(Vector3.up * 0.1f);
        SyncAndRefresh(motor);
        Assert.IsFalse(motor.Grounded);
        Advance(motor, Vector3.zero, 50);
        Assert.IsTrue(motor.Grounded, "Falling should eventually land on the floor.");
    }

    [Test]
    public void Character_JumpLeavesSupportThenLands()
    {
        CreateBox("Floor", new Vector3(0f, -0.1f, 0f), new Vector3(10f, 0.2f, 10f));
        MovementMotor motor = CreateCharacter(Vector3.zero);
        SyncAndRefresh(motor);
        motor.Launch(3f);
        Assert.IsFalse(motor.Grounded);
        Advance(motor, Vector3.zero, 5);
        Assert.Greater(motor.Position.y, 0.05f);
        Advance(motor, Vector3.zero, 100);
        Assert.IsTrue(motor.Grounded);
        Assert.IsFalse(motor.IsJumping);
    }

    [Test]
    public void Character_CeilingStopsJump()
    {
        CreateBox("Floor", new Vector3(0f, -0.1f, 0f), new Vector3(10f, 0.2f, 10f));
        CreateBox("Ceiling", new Vector3(0f, 1.2f, 0f), new Vector3(3f, 0.2f, 3f));
        MovementMotor motor = CreateCharacter(Vector3.zero);
        SyncAndRefresh(motor);
        motor.Launch(4f);
        Advance(motor, Vector3.zero, 25);
        Assert.LessOrEqual(motor.Bounds.max.y, 1.105f);
        Assert.LessOrEqual(motor.VerticalVelocity, 0f);
    }

    [Test]
    public void Character_SteepSlopeSlidesInsteadOfGrounding()
    {
        GameObject slope = CreateBox("SteepSlope", Vector3.zero, new Vector3(4f, 0.04f, 2f));
        slope.transform.rotation = Quaternion.Euler(0f, 0f, 60f);
        MovementMotor motor = CreateCharacter(Vector3.up * 1.4f);
        SyncAndRefresh(motor);
        bool sawSlide = false;
        for (int i = 0; i < 120; i++)
        {
            motor.Step(Vector3.zero, Tick);
            physicsScene.Simulate(Tick);
            if (motor.IsSliding)
            {
                sawSlide = true;
                Assert.IsFalse(motor.Grounded, "A steep surface must not count as walkable support.");
            }
        }
        Assert.IsTrue(sawSlide, "The character must slide when it lands on a steep surface.");
        Assert.Less(motor.Position.x, -0.05f);
    }

    [Test]
    public void Character_OnlyBodyTouchesSlope_DoesNotGainFootSupport()
    {
        GameObject slope = CreateBox("NarrowSlope", new Vector3(0f, 0.8f, 0.17f),
            new Vector3(1.2f, 0.04f, 0.03f));
        slope.transform.rotation = Quaternion.Euler(0f, 0f, 35f);
        MovementMotor motor = CreateCharacter(Vector3.up * 1.4f);
        SyncAndRefresh(motor);
        bool sawSlide = false;
        for (int i = 0; i < 150; i++)
        {
            motor.Step(Vector3.zero, Tick);
            physicsScene.Simulate(Tick);
            if (motor.IsSliding)
            {
                sawSlide = true;
                Assert.IsFalse(motor.Grounded, "A contact outside the foot area must not permit grounding.");
            }
        }
        Assert.IsTrue(sawSlide, "The body must slide when it contacts the narrow slope without foot support.");
    }

    [TestCase(false)]
    [TestCase(true)]
    public void Motor_ClimbsLowStep(bool character)
    {
        CreateBox("Floor", new Vector3(0f, -0.1f, 0f), new Vector3(10f, 0.2f, 10f));
        CreateBox("LowStep", new Vector3(0.7f, 0.02f, 0f), new Vector3(0.5f, 0.04f, 2f));
        MovementMotor motor = character ? CreateCharacter(Vector3.zero) : CreateProp(Vector3.zero);
        SyncAndRefresh(motor);
        Advance(motor, Vector3.right * 0.5f, 90);
        Assert.Greater(motor.Position.x, 0.65f, "A four-centimeter step should not block motion.");
        Assert.Greater(motor.Bounds.min.y, 0.025f);
    }

    [Test]
    public void Prop_HighStepBlocksForwardMotion()
    {
        CreateBox("Floor", new Vector3(0f, -0.1f, 0f), new Vector3(10f, 0.2f, 10f));
        CreateBox("HighStep", new Vector3(0.7f, 0.15f, 0f), new Vector3(0.5f, 0.3f, 2f));
        MovementMotor motor = CreateProp(Vector3.zero);
        SyncAndRefresh(motor);
        Advance(motor, Vector3.right * 0.5f, 90);
        Assert.Less(motor.Position.x, 0.4f);
        Assert.Less(motor.Bounds.min.y, 0.02f);
    }

    [Test]
    public void Prop_LowCeilingPreventsStepUp()
    {
        CreateBox("Floor", new Vector3(0f, -0.1f, 0f), new Vector3(10f, 0.2f, 10f));
        CreateBox("LowStep", new Vector3(0.7f, 0.02f, 0f), new Vector3(0.5f, 0.04f, 2f));
        CreateBox("Ceiling", new Vector3(0.7f, 0.43f, 0f), new Vector3(1.2f, 0.2f, 2f));
        MovementMotor motor = CreateProp(Vector3.zero);
        SyncAndRefresh(motor);
        Advance(motor, Vector3.right * 0.5f, 90);
        Assert.Less(motor.Position.x, 0.4f);
        Assert.Less(motor.Bounds.min.y, 0.02f);
    }

    [Test]
    public void PairedMotors_StopTogetherWhenOneIsBlocked()
    {
        CreateBox("Floor", new Vector3(0f, -0.1f, 0f), new Vector3(10f, 0.2f, 10f));
        CreateBox("Wall", new Vector3(1.1f, 0.5f, 0.6f), new Vector3(0.2f, 1f, 0.5f));
        MovementMotor player = CreateCharacter(Vector3.zero);
        MovementMotor prop = CreateProp(new Vector3(0f, 0f, 0.6f));
        SyncAndRefresh(player, prop);
        player.SetPartner(prop);
        Vector3 playerStart = player.Position;
        Vector3 propStart = prop.Position;
        Advance(player, Vector3.right * 0.5f, 120);
        float playerTravel = player.Position.x - playerStart.x;
        float propTravel = prop.Position.x - propStart.x;
        Assert.Greater(playerTravel, 0.2f);
        Assert.Less(playerTravel, 1f);
        Assert.That(propTravel, Is.EqualTo(playerTravel).Within(0.025f));
    }

    [Test]
    public void PairedMotors_UseIndependentSupportHeights()
    {
        CreateBox("Floor", new Vector3(0f, -0.1f, 0f), new Vector3(10f, 0.2f, 10f));
        CreateBox("PropStep", new Vector3(0.7f, 0.02f, 0.6f), new Vector3(0.5f, 0.04f, 0.5f));
        MovementMotor player = CreateCharacter(Vector3.zero);
        MovementMotor prop = CreateProp(new Vector3(0f, 0f, 0.6f));
        SyncAndRefresh(player, prop);
        player.SetPartner(prop);
        Advance(player, Vector3.right * 0.5f, 75);
        Assert.Greater(player.Position.x, 0.5f);
        Assert.That(prop.Position.x, Is.EqualTo(player.Position.x).Within(0.025f));
        Assert.Greater(prop.Bounds.min.y - player.Bounds.min.y, 0.025f);
    }

    [Test]
    public void ReleasedProp_RestoresDynamicPhysics()
    {
        CreateBox("Floor", new Vector3(0f, -0.1f, 0f), new Vector3(10f, 0.2f, 10f));
        MovementMotor prop = CreateProp(Vector3.up);
        SyncAndRefresh(prop);
        Assert.IsTrue(prop.Body.isKinematic);
        prop.EndControl();
        Assert.IsFalse(prop.Body.isKinematic);
        Assert.IsTrue(prop.Body.useGravity);
        float startY = prop.Body.position.y;
        for (int i = 0; i < 10; i++)
        {
            physicsScene.Simulate(Tick);
        }
        Assert.Less(prop.Body.position.y, startY);
    }

    [Test]
    public void RotatedProp_DoesNotStandOnEmptyBoundsCorner()
    {
        CreateBox("OutsideFootprint", new Vector3(0.28f, -0.1f, 0.28f), new Vector3(0.06f, 0.2f, 0.06f));
        MovementMotor prop = CreateProp(Vector3.zero);
        prop.SetRotation(Quaternion.Euler(0f, 45f, 0f));
        SyncAndRefresh(prop);
        Assert.IsFalse(prop.Grounded, "An AABB corner outside the rotated box is not foot support.");
        Advance(prop, Vector3.zero, 10);
        Assert.Less(prop.Position.y, -0.05f);
    }

    [Test]
    public void InactiveChildCollider_DoesNotChangeSupportOrBounds()
    {
        CreateBox("Floor", new Vector3(0f, -0.1f, 0f), new Vector3(10f, 0.2f, 10f));
        MovementMotor prop = CreateProp(Vector3.zero);
        GameObject unused = new GameObject("InactiveCollider");
        unused.transform.SetParent(prop.transform, false);
        unused.transform.localPosition = Vector3.down;
        unused.AddComponent<BoxCollider>();
        unused.SetActive(false);
        prop.InitializeBody();
        SyncAndRefresh(prop);
        Assert.That(prop.Bounds.min.y, Is.EqualTo(0f).Within(0.002f));
        Assert.IsTrue(prop.Grounded);
        Advance(prop, Vector3.right * 0.5f, 25);
        Assert.Greater(prop.Position.x, 0.2f);
        Assert.That(prop.Bounds.min.y, Is.EqualTo(prop.SkinWidth).Within(0.002f));
    }

    [TestCase(90f)]
    [TestCase(180f)]
    public void TippedProp_UsesWorldDownFaceForSupportAndStep(float angle)
    {
        CreateBox("Floor", new Vector3(0f, -0.1f, 0f), new Vector3(10f, 0.2f, 10f));
        CreateBox("LowStep", new Vector3(0.7f, 0.02f, 0f), new Vector3(0.5f, 0.04f, 2f));
        MovementMotor prop = CreateProp(Vector3.zero);
        prop.Teleport(Vector3.zero, Quaternion.Euler(angle, 0f, 0f));
        prop.Teleport(Vector3.up * -prop.Bounds.min.y, prop.Rotation);
        SyncAndRefresh(prop);
        Assert.IsTrue(prop.Grounded);
        Advance(prop, Vector3.right * 0.5f, 75);
        Assert.Greater(prop.Position.x, 0.65f);
        Assert.Greater(prop.Bounds.min.y, 0.025f);
    }

    private GameObject CreateBox(string name, Vector3 position, Vector3 size)
    {
        GameObject target = new GameObject(name);
        SceneManager.MoveGameObjectToScene(target, scene);
        target.transform.position = position;
        target.AddComponent<BoxCollider>().size = size;
        return target;
    }

    private MovementMotor CreateCharacter(Vector3 position, float scale = 1f)
    {
        GameObject target = new GameObject("Character");
        SceneManager.MoveGameObjectToScene(target, scene);
        target.transform.position = position;
        target.transform.localScale = Vector3.one * scale;
        CharacterController character = target.AddComponent<CharacterController>();
        character.height = 1f;
        character.radius = 0.2f;
        character.center = Vector3.up * 0.5f;
        character.skinWidth = 0.01f;
        character.stepOffset = 0.01f;
        MovementMotor motor = target.AddComponent<MovementMotor>();
        motor.InitializeCharacter(character);
        motor.MaxStepHeight = 0.06f;
        return motor;
    }

    private MovementMotor CreateProp(Vector3 position)
    {
        GameObject target = new GameObject("Prop");
        SceneManager.MoveGameObjectToScene(target, scene);
        target.transform.position = position;
        BoxCollider collider = target.AddComponent<BoxCollider>();
        collider.size = new Vector3(0.4f, 0.3f, 0.4f);
        collider.center = Vector3.up * 0.15f;
        Rigidbody body = target.AddComponent<Rigidbody>();
        body.useGravity = true;
        MovementMotor motor = target.AddComponent<MovementMotor>();
        motor.InitializeBody();
        motor.MaxStepHeight = 0.06f;
        motor.BeginControl();
        return motor;
    }

    private static void SyncAndRefresh(params MovementMotor[] motors)
    {
        Physics.SyncTransforms();
        foreach (MovementMotor motor in motors)
        {
            motor.RefreshGround();
        }
    }

    private void Advance(MovementMotor motor, Vector3 velocity, int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            motor.Step(velocity, Tick);
            physicsScene.Simulate(Tick);
        }
    }
}
