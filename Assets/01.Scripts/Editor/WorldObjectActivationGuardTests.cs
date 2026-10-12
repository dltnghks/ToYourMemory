using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public sealed class WorldObjectActivationGuardTests
{
    private Scene scene;
    private GameObject root;
    private GameObject target;
    private GameObject floor;
    private CharacterController player;
    private WorldObjectActivationGuard guard;
    private Transform nearPoint;
    private Transform farPoint;

    [SetUp]
    public void SetUp()
    {
        scene = EditorSceneManager.NewPreviewScene();
        root = new GameObject("ActivationGuardTests");
        SceneManager.MoveGameObjectToScene(root, scene);
        target = Child("SolidTarget", new Vector3(0f, 0.5f, 0f));
        target.AddComponent<BoxCollider>();
        target.SetActive(false);
        floor = Child("Floor", new Vector3(0f, -0.1f, 0f));
        floor.AddComponent<BoxCollider>().size = new Vector3(10f, 0.2f, 10f);
        GameObject actor = Child("Player", Vector3.zero);
        actor.tag = "Player";
        actor.transform.localScale = Vector3.one * 0.25f;
        player = actor.AddComponent<CharacterController>();
        player.radius = 0.52f;
        player.height = 1.2f;
        player.center = new Vector3(0f, 0.6f, 0f);
        player.skinWidth = 0.01f;
        guard = Child("ActivationSafety", target.transform.position).AddComponent<WorldObjectActivationGuard>();
        nearPoint = Child("Near", new Vector3(0.9f, 0f, 0f)).transform;
        farPoint = Child("Far", new Vector3(1.6f, 0f, 0f)).transform;
        SerializedObject settings = new SerializedObject(guard);
        settings.FindProperty("activationTarget").objectReferenceValue = target;
        settings.FindProperty("occupiedBounds").boundsValue = new Bounds(Vector3.zero, Vector3.one);
        SerializedProperty points = settings.FindProperty("safePoints");
        points.arraySize = 2;
        points.GetArrayElementAtIndex(0).objectReferenceValue = nearPoint;
        points.GetArrayElementAtIndex(1).objectReferenceValue = farPoint;
        settings.ApplyModifiedPropertiesWithoutUndo();
        Physics.SyncTransforms();
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(root);
        EditorSceneManager.ClosePreviewScene(scene);
    }

    [Test]
    public void OverlappingPlayer_MovesToNearestClearGroundedPointBeforeActivation()
    {
        Assert.That(guard.TryPrepareActivation(player), Is.True);
        Assert.That(player.transform.position.x, Is.EqualTo(nearPoint.position.x).Within(0.001f));
        Assert.That(player.transform.position.y, Is.GreaterThanOrEqualTo(0f));
        Assert.That(player.enabled, Is.True);
        Assert.That(target.activeSelf, Is.False, "The caller activates the object after clearance succeeds.");
        Vector3 destination = player.transform.position;
        target.SetActive(true);
        Assert.That(guard.TryPrepareActivation(player), Is.True);
        Assert.That(player.transform.position, Is.EqualTo(destination), "Refreshing an active target must not move the player.");
    }

    [Test]
    public void PlayerOutsideAppearanceArea_IsNotMoved()
    {
        player.transform.position = new Vector3(-2f, 0f, 0f);
        Vector3 position = player.transform.position;
        Assert.That(guard.TryPrepareActivation(player), Is.True);
        Assert.That(player.transform.position, Is.EqualTo(position));
    }

    [Test]
    public void CapsuleOverlappingAtTheEdge_IsClearedEvenWhenItsPivotIsOutside()
    {
        player.transform.position = new Vector3(0.6f, 0f, 0f);
        Assert.That(guard.TryPrepareActivation(player), Is.True);
        Assert.That(player.transform.position.x, Is.GreaterThan(0.7f));
    }

    [Test]
    public void ClosestPointBlockedByAnotherProp_SelectsAnotherCandidate()
    {
        GameObject blocker = Child("Blocker", nearPoint.position + Vector3.up * 0.25f);
        blocker.AddComponent<BoxCollider>().size = new Vector3(0.4f, 0.5f, 0.4f);
        Assert.That(guard.TryPrepareActivation(player), Is.True);
        Assert.That(player.transform.position.x, Is.EqualTo(farPoint.position.x).Within(0.001f));
    }

    [Test]
    public void CandidateInsideNewObject_IsRejected()
    {
        nearPoint.position = Vector3.zero;
        farPoint.position = new Vector3(0.1f, 0f, 0f);
        Assert.That(guard.TryPrepareActivation(player), Is.False);
        Assert.That(player.transform.position, Is.EqualTo(Vector3.zero));
        Assert.That(target.activeSelf, Is.False);
    }

    [Test]
    public void NoGroundOrNoConfiguredPoint_PreservesPlayerAndInactiveTarget()
    {
        floor.SetActive(false);
        Assert.That(guard.TryPrepareActivation(player), Is.False);
        Assert.That(player.transform.position, Is.EqualTo(Vector3.zero));
        floor.SetActive(true);
        SerializedObject settings = new SerializedObject(guard);
        settings.FindProperty("safePoints").arraySize = 0;
        settings.ApplyModifiedPropertiesWithoutUndo();
        Assert.That(guard.TryPrepareActivation(player), Is.False);
        Assert.That(target.activeSelf, Is.False);
    }

    [Test]
    public void GuardResolvesThePlayerInItsOwnScene()
    {
        Assert.That(guard.TryPrepareActivation(), Is.True);
        Assert.That(player.transform.position.x, Is.EqualTo(nearPoint.position.x).Within(0.001f));
    }

    [Test]
    public void CompletedDrawer_WithNoSpaceKeepsOldAppearanceAndRetriesWithoutResettingProgress()
    {
        GameObject before = Child("Before", new Vector3(4f, 0f, 0f));
        PuzzleController controller = root.AddComponent<PuzzleController>();
        SerializedObject puzzleSettings = new SerializedObject(controller);
        puzzleSettings.FindProperty("state").enumValueIndex = (int)PuzzleState.Completed;
        puzzleSettings.ApplyModifiedPropertiesWithoutUndo();
        PuzzleWorldState world = root.AddComponent<PuzzleWorldState>();
        SerializedObject settings = new SerializedObject(world);
        settings.FindProperty("puzzleController").objectReferenceValue = controller;
        settings.FindProperty("completionGuard").objectReferenceValue = guard;
        settings.FindProperty("beforeCompletionObjects").arraySize = 1;
        settings.FindProperty("beforeCompletionObjects").GetArrayElementAtIndex(0).objectReferenceValue = before;
        settings.FindProperty("afterCompletionObjects").arraySize = 1;
        settings.FindProperty("afterCompletionObjects").GetArrayElementAtIndex(0).objectReferenceValue = target;
        settings.ApplyModifiedPropertiesWithoutUndo();
        floor.SetActive(false);
        world.RefreshState();
        Assert.That(controller.State, Is.EqualTo(PuzzleState.Completed));
        Assert.That(before.activeSelf, Is.True);
        Assert.That(target.activeSelf, Is.False);
        floor.SetActive(true);
        world.RefreshState();
        Assert.That(before.activeSelf, Is.False);
        Assert.That(target.activeSelf, Is.True);
        Assert.That(player.transform.position.x, Is.EqualTo(nearPoint.position.x).Within(0.001f));
        controller.ResetProgressToAvailable();
        world.RefreshState();
        Assert.That(before.activeSelf, Is.True);
        Assert.That(target.activeSelf, Is.False);
    }

    private GameObject Child(string name, Vector3 position)
    {
        GameObject child = new GameObject(name);
        child.transform.SetParent(root.transform);
        child.transform.position = position;
        return child;
    }

    [Test]
    public void CandidateOnTopOfATallProp_IsRejected()
    {
        GameObject prop = Child("TallProp", nearPoint.position + Vector3.up * 0.2f);
        prop.AddComponent<BoxCollider>().size = new Vector3(1f, 0.4f, 1f);
        Assert.That(guard.TryPrepareActivation(player), Is.True);
        Assert.That(player.transform.position.x, Is.EqualTo(farPoint.position.x).Within(0.001f));
    }

    [TestCase("Ladder")]
    [TestCase("MovingDrawer")]
    public void ChapterOnePrefab_ProvidesClearGroundedDestinationsAgainstActualMapColliders(string ownerName)
    {
        GameObject map = PrefabUtility.LoadPrefabContents("Assets/04.Prefabs/Chapter01/CH01_Map.prefab");
        GameObject actor = new GameObject("LoloClearanceProbe");
        SceneManager.MoveGameObjectToScene(actor, map.scene);
        try
        {
            GameObject playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/04.Prefabs/Chapter01/CH01_Player.prefab");
            CharacterController source = playerPrefab.GetComponentInChildren<CharacterController>(true);
            actor.transform.localScale = source.transform.lossyScale;
            CharacterController character = actor.AddComponent<CharacterController>();
            character.radius = source.radius;
            character.height = source.height;
            character.center = source.center;
            character.skinWidth = source.skinWidth;
            character.stepOffset = source.stepOffset;
            character.slopeLimit = source.slopeLimit;
            WorldObjectActivationGuard mapGuard = null;
            foreach (WorldObjectActivationGuard candidate in map.GetComponentsInChildren<WorldObjectActivationGuard>(true))
            {
                if (candidate.transform.parent.name == ownerName)
                {
                    mapGuard = candidate;
                    break;
                }
            }

            Assert.That(mapGuard, Is.Not.Null);
            GameObject appearance = new SerializedObject(mapGuard).FindProperty("activationTarget").objectReferenceValue as GameObject;
            actor.transform.position = mapGuard.transform.position;
            Vector3 before = actor.transform.position;
            Assert.That(mapGuard.TryPrepareActivation(character), Is.True);
            Assert.That(Vector3.Distance(before, actor.transform.position), Is.GreaterThan(0.1f));
            Assert.That(actor.transform.position.y, Is.InRange(0f, 0.11f), "Safe points must be on the floor, not a prop top.");
            appearance.SetActive(true);
            Physics.SyncTransforms();
            Vector3 center = actor.transform.TransformPoint(character.center);
            float radius = character.radius * actor.transform.lossyScale.x;
            float halfSegment = Mathf.Max(0f, character.height * actor.transform.lossyScale.y * 0.5f - radius);
            Collider[] hits = new Collider[64];
            int count = map.scene.GetPhysicsScene().OverlapCapsule(center - Vector3.up * halfSegment,
                center + Vector3.up * halfSegment, radius, hits, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Assert.That(hits[i].transform.IsChildOf(appearance.transform), Is.False,
                    "The newly activated object's actual collider must not overlap Lolo.");
            }

            Vector3 fromObject = actor.transform.position - mapGuard.transform.position;
            fromObject.y = 0f;
            Vector3 position = actor.transform.position;
            character.Move(fromObject.normalized * 0.08f);
            Assert.That(Vector3.Distance(position, actor.transform.position), Is.GreaterThan(0.02f),
                "Lolo must still be able to walk away after the object appears.");
        }
        finally
        {
            Object.DestroyImmediate(actor);
            PrefabUtility.UnloadPrefabContents(map);
        }
    }
}
