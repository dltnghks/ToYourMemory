using NUnit.Framework;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class MovementMotorAssetTests
{
    private const string MovablePath = "Assets/04.Prefabs/Chapter01/Gameplay/Movable/";
    private const string RugPath = "Assets/02.Art/Chapter01/Models/CH01_Rug_Collision.asset";
    private const float Tick = 0.02f;
    private Scene scene;
    private PhysicsScene physicsScene;
    private MeshCollider rug;

    [SetUp]
    public void SetUp()
    {
        scene = EditorSceneManager.NewPreviewScene();
        physicsScene = scene.GetPhysicsScene();
        GameObject floor = CreateObject("Floor");
        floor.transform.position = Vector3.down * 0.1f;
        floor.AddComponent<BoxCollider>().size = new Vector3(12f, 0.2f, 12f);

        GameObject rugObject = CreateObject("Chapter01 rug collision");
        rugObject.transform.SetPositionAndRotation(new Vector3(0f, 0.02337f, 0f), Quaternion.Euler(270f, 0f, 0f));
        rugObject.transform.localScale = Vector3.one * 100f;
        rug = rugObject.AddComponent<MeshCollider>();
        rug.sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(RugPath);
        Assert.That(rug.sharedMesh, Is.Not.Null, "The Chapter 01 collision mesh must be available.");
    }

    [TearDown]
    public void TearDown()
    {
        if (scene.IsValid() && scene.isLoaded)
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }
    }

    [TestCase("CH01_Box01", 1f, 0f)]
    [TestCase("CH01_Box02", -1f, 0f)]
    [TestCase("CH01_Box03", 0f, 1f)]
    [TestCase("CH01_MovableBox", 0f, -1f)]
    public void ActualProp_EntersRugFromOutside(string prefabName, float x, float z)
    {
        MovementMotor prop = CreateProp(prefabName);
        ExerciseRugEntry(prop, new Vector3(x, 0f, z), prefabName);
    }

    [TestCase("RoundStool")]
    [TestCase("CH01_PROP_Ladder_Parts")]
    public void MapProp_EntersRugUsingItsActualCompoundColliders(string objectName)
    {
        GameObject map = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/04.Prefabs/Chapter01/CH01_Map.prefab");
        MovableObject source = map.GetComponentsInChildren<MovableObject>(true).First(target => target.name == objectName);
        GameObject instance = Object.Instantiate(source.gameObject);
        instance.transform.localScale = source.transform.lossyScale;
        SceneManager.MoveGameObjectToScene(instance, scene);
        instance.SetActive(true);
        MovementMotor prop = instance.GetComponent<MovementMotor>();
        if (prop == null)
        {
            prop = instance.AddComponent<MovementMotor>();
        }
        prop.InitializeBody();
        prop.BeginControl();
        ExerciseRugEntry(prop, Vector3.forward, objectName);
    }

    private void ExerciseRugEntry(MovementMotor prop, Vector3 direction, string objectName)
    {
        Physics.SyncTransforms();
        Bounds rugBounds = rug.bounds;
        float rugExtent = ExtentAlong(rugBounds, direction);
        float propExtent = ExtentAlong(prop.Bounds, direction);
        Vector3 centerOffset = Vector3.ProjectOnPlane(prop.Bounds.center - prop.Position, Vector3.up);
        Vector3 start = -direction * (rugExtent + propExtent + 0.12f) - centerOffset;
        start.y = prop.Position.y - prop.Bounds.min.y + 0.004f;
        prop.Teleport(start, prop.transform.rotation);
        Physics.SyncTransforms();
        prop.RefreshGround();

        float highestFoot = float.NegativeInfinity;
        float worstPenetration = 0f;
        for (int i = 0; i < 200; i++)
        {
            Step(prop, direction * 0.65f);
            highestFoot = Mathf.Max(highestFoot, prop.Bounds.min.y);
            worstPenetration = Mathf.Max(worstPenetration, GetPenetration(prop.gameObject, rug));
        }

        Assert.Greater(Vector3.Dot(prop.Position - start, direction), 1.8f,
            $"{objectName} must travel across the rug edge.");
        Assert.Greater(highestFoot, rugBounds.max.y - 0.015f, "The real collider must rise onto the rug.");
        Assert.Less(worstPenetration, 0.01f, "The object must not penetrate the rug during traversal.");
    }

    [Test]
    public void ActualProp_LeavesRugAndSettlesOnFloor()
    {
        MovementMotor prop = CreateProp("CH01_Box02");
        Physics.SyncTransforms();
        float rugTop = rug.bounds.max.y;
        Vector3 centerOffset = Vector3.ProjectOnPlane(prop.Bounds.center - prop.Position, Vector3.up);
        Vector3 start = -centerOffset + Vector3.up * (prop.Position.y - prop.Bounds.min.y + rugTop + 0.004f);
        prop.Teleport(start, prop.transform.rotation);
        Physics.SyncTransforms();
        prop.RefreshGround();
        for (int i = 0; i < 180; i++)
        {
            Step(prop, Vector3.right * 0.65f);
        }
        Assert.Greater(prop.Position.x, rug.bounds.max.x + ExtentAlong(prop.Bounds, Vector3.right));
        Assert.That(prop.Bounds.min.y, Is.EqualTo(0f).Within(0.015f));
        Assert.Less(GetPenetration(prop.gameObject, rug), 0.01f);
    }

    [TestCase(false)]
    [TestCase(true)]
    public void ActualProp_PairedPlayerMaintainsHorizontalOffsetAtRugEdge(bool pushing)
    {
        MovementMotor prop = CreateProp("CH01_Box02");
        MovementMotor player = CreateCharacter();
        Physics.SyncTransforms();
        Vector3 centerOffset = Vector3.ProjectOnPlane(prop.Bounds.center - prop.Position, Vector3.up);
        Vector3 propStart = Vector3.left * (rug.bounds.extents.x + prop.Bounds.extents.x + 0.3f) - centerOffset;
        propStart.y = prop.Position.y - prop.Bounds.min.y + 0.004f;
        prop.Teleport(propStart, prop.transform.rotation);
        Vector3 playerStart = propStart + centerOffset + Vector3.right *
            ((prop.Bounds.extents.x + player.Bounds.extents.x + 0.1f) * (pushing ? -1f : 1f));
        playerStart.y = player.Position.y - player.Bounds.min.y + 0.004f;
        player.Teleport(playerStart, Quaternion.identity);
        Physics.SyncTransforms();
        player.RefreshGround();
        prop.RefreshGround();
        player.SetPartner(prop);
        Vector3 initialOffset = Vector3.ProjectOnPlane(prop.Position - player.Position, Vector3.up);
        float greatestHeightDifference = 0f;
        float worstPenetration = 0f;
        float greatestOffsetError = 0f;
        for (int i = 0; i < 180; i++)
        {
            Step(player, Vector3.right * 0.65f);
            greatestHeightDifference = Mathf.Max(greatestHeightDifference,
                Mathf.Abs(player.Bounds.min.y - prop.Bounds.min.y));
            worstPenetration = Mathf.Max(worstPenetration, GetPenetration(prop.gameObject, rug));
            greatestOffsetError = Mathf.Max(greatestOffsetError,
                (Vector3.ProjectOnPlane(prop.Position - player.Position, Vector3.up) - initialOffset).magnitude);
        }
        Vector3 finalOffset = Vector3.ProjectOnPlane(prop.Position - player.Position, Vector3.up);
        Assert.Greater(player.Position.x - playerStart.x, 1.8f);
        Assert.That(Vector3.Distance(initialOffset, finalOffset), Is.LessThan(0.04f));
        Assert.Less(greatestOffsetError, 0.025f, "The pair must maintain its spacing throughout the crossing.");
        Assert.Greater(greatestHeightDifference, 0.02f, "Each motor must follow its own support height.");
        Assert.Less(worstPenetration, 0.01f);
    }

    private MovementMotor CreateProp(string name)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(MovablePath + name + ".prefab");
        Assert.That(prefab, Is.Not.Null, name);
        GameObject instance = Object.Instantiate(prefab);
        SceneManager.MoveGameObjectToScene(instance, scene);
        instance.SetActive(true);
        MovementMotor motor = instance.GetComponent<MovementMotor>();
        if (motor == null)
        {
            motor = instance.AddComponent<MovementMotor>();
        }
        motor.InitializeBody();
        motor.MaxStepHeight = 0.06f;
        motor.BeginControl();
        return motor;
    }

    private MovementMotor CreateCharacter()
    {
        GameObject actor = CreateObject("Character");
        CharacterController source = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/04.Prefabs/Chapter01/CH01_Player.prefab").GetComponentInChildren<CharacterController>(true);
        actor.transform.localScale = source.transform.lossyScale;
        CharacterController capsule = actor.AddComponent<CharacterController>();
        EditorUtility.CopySerialized(source, capsule);
        MovementMotor motor = actor.AddComponent<MovementMotor>();
        motor.InitializeCharacter(capsule);
        motor.MaxStepHeight = 0.06f;
        return motor;
    }

    private GameObject CreateObject(string name)
    {
        GameObject result = new GameObject(name);
        SceneManager.MoveGameObjectToScene(result, scene);
        return result;
    }

    private void Step(MovementMotor motor, Vector3 velocity)
    {
        motor.Step(velocity, Tick);
        physicsScene.Simulate(Tick);
    }

    private static float ExtentAlong(Bounds bounds, Vector3 direction)
    {
        return Mathf.Abs(direction.x) * bounds.extents.x + Mathf.Abs(direction.z) * bounds.extents.z;
    }

    private static float GetPenetration(GameObject target, Collider other)
    {
        float deepest = 0f;
        foreach (Collider collider in target.GetComponentsInChildren<Collider>())
        {
            if (collider.enabled && !collider.isTrigger &&
                Physics.ComputePenetration(collider, collider.transform.position, collider.transform.rotation,
                    other, other.transform.position, other.transform.rotation, out _, out float depth))
            {
                deepest = Mathf.Max(deepest, depth);
            }
        }
        return deepest;
    }
}
