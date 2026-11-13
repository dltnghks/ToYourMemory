using System.Reflection;
using NUnit.Framework;
using StarterAssets;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

[Category("CH1")]
public sealed class ChapterOneLadderPlacementTests
{
    private const string MapPath = "Assets/04.Prefabs/Chapter01/CH01_Map.prefab";

    private GameObject map;
    private GameObject services;
    private PuzzleProgressManager previousProgress;
    private InventoryManager previousInventory;
    private FlowProgressManager previousFlowProgress;
    private FlowProgressManager flowProgress;
    private FlowDefinition flowDefinition;
    private FlowFlagKey placedFlag;
    private ChapterOneLadderPlacement placement;
    private PuzzleController puzzle;
    private InventoryManager inventory;
    private ItemDefinition item;
    private GameObject parts;
    private GameObject assembled;
    private Collider partsCollision;
    private Collider assembledCollision;
    private Transform actor;
    private Transform anchor;

    [SetUp]
    public void SetUp()
    {
        GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(MapPath);
        Assert.That(source, Is.Not.Null);

        services = new GameObject("ChapterOneLadderPlacementTests.Services");
        inventory = services.AddComponent<InventoryManager>();
        PuzzleProgressManager progress = services.AddComponent<PuzzleProgressManager>();
        flowProgress = services.AddComponent<FlowProgressManager>();
        previousInventory = SwapService("inventory", inventory) as InventoryManager;
        previousProgress = SwapService("puzzleProgress", progress) as PuzzleProgressManager;
        previousFlowProgress = SwapService("flowProgress", flowProgress) as FlowProgressManager;

        ChapterOneLadderPlacement sourcePlacement = source.GetComponentInChildren<ChapterOneLadderPlacement>(true);
        map = Object.Instantiate(sourcePlacement.gameObject);
        placement = map.GetComponentInChildren<ChapterOneLadderPlacement>(true);
        Assert.That(placement, Is.Not.Null);
        puzzle = placement.GetComponent<PuzzleController>();
        SerializedObject settings = new SerializedObject(placement);
        item = settings.FindProperty("ladderItem").objectReferenceValue as ItemDefinition;
        parts = settings.FindProperty("brokenParts").objectReferenceValue as GameObject;
        assembled = settings.FindProperty("completeLadder").objectReferenceValue as GameObject;
        anchor = settings.FindProperty("placementAnchor").objectReferenceValue as Transform;
        flowDefinition = settings.FindProperty("flowDefinition").objectReferenceValue as FlowDefinition;
        placedFlag = settings.FindProperty("ladderPlacedFlag").objectReferenceValue as FlowFlagKey;
        Assert.That(anchor, Is.Not.Null);
        Assert.That(flowDefinition, Is.Not.Null);
        Assert.That(placedFlag, Is.Not.Null);
        actor = new GameObject("TestPlayer").transform;
        actor.SetParent(services.transform);
        actor.position = anchor.position;
        typeof(ChapterOneLadderPlacement).GetField("playerTransform", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(placement, actor);
        partsCollision = parts.GetComponentInChildren<Collider>(true);
        assembledCollision = assembled.GetComponentInChildren<Collider>(true);
        Assert.That(item, Is.Not.Null);
        Assert.That(parts, Is.Not.Null);
        Assert.That(assembled, Is.Not.Null);
        Assert.That(partsCollision, Is.Not.Null);
        Assert.That(assembledCollision, Is.Not.Null);
        Assert.That(partsCollision.transform.IsChildOf(parts.transform), Is.True);
        Assert.That(assembledCollision.transform.IsChildOf(assembled.transform), Is.True);
        InvokeLifecycle("OnDisable");
        InvokeLifecycle("OnEnable");
        placement.RefreshState();
    }

    [TearDown]
    public void TearDown()
    {
        if (map != null)
        {
            if (placement != null)
            {
                InvokeLifecycle("OnDisable");
            }

            Object.DestroyImmediate(map);
        }

        SwapService("inventory", previousInventory);
        SwapService("puzzleProgress", previousProgress);
        SwapService("flowProgress", previousFlowProgress);
        if (services != null)
        {
            Object.DestroyImmediate(services);
        }
    }

    [TestCase(PuzzleState.Completed)]
    [TestCase(PuzzleState.Rewarded)]
    public void Ladder_OnlyAppearsAfterCompletedPuzzleItemIsUsed(PuzzleState completedState)
    {
        Assert.That(parts.activeSelf, Is.True);
        Assert.That(assembled.activeSelf, Is.False);
        Assert.That(partsCollision.gameObject.activeInHierarchy, Is.True);
        Assert.That(assembledCollision.gameObject.activeInHierarchy, Is.False);
        Assert.That(partsCollision.bounds.Contains(parts.GetComponent<Renderer>().bounds.min), Is.True);
        Assert.That(partsCollision.bounds.Contains(parts.GetComponent<Renderer>().bounds.max), Is.True);

        inventory.AddItem(item);
        InventoryItemUseRequest earlyRequest = UseItem();
        Assert.That(earlyRequest.Handled, Is.False);
        Assert.That(inventory.GetQuantity(item), Is.EqualTo(1));

        SetPuzzleState(completedState);
        Assert.That(parts.activeSelf, Is.False);
        Assert.That(assembled.activeSelf, Is.False);
        Assert.That(partsCollision.gameObject.activeInHierarchy, Is.False);
        Assert.That(assembledCollision.gameObject.activeInHierarchy, Is.False);

        InventoryItemUseRequest request = UseItem();
        Assert.That(request.Handled, Is.True);
        Assert.That(placement.IsPlaced, Is.True);
        Assert.That(parts.activeSelf, Is.False);
        Assert.That(assembled.activeSelf, Is.True);
        Assert.That(partsCollision.gameObject.activeInHierarchy, Is.False);
        Assert.That(assembledCollision.gameObject.activeInHierarchy, Is.True);
        Bounds collisionBounds = assembledCollision.bounds;
        if (assembledCollision is MeshCollider meshCollider && meshCollider.convex)
        {
            // Convex cooking can simplify boundary vertices; include the physics contact margin.
            collisionBounds.Expand(assembledCollision.contactOffset * 2f);
        }

        // Mesh and renderer bounds can differ slightly after transforming the vertices.
        collisionBounds.Expand(0.0001f);

        Assert.That(collisionBounds.Contains(assembled.GetComponent<Renderer>().bounds.min), Is.True);
        Assert.That(collisionBounds.Contains(assembled.GetComponent<Renderer>().bounds.max), Is.True);
        Assert.That(inventory.GetQuantity(item), Is.Zero, "Installing the ladder must consume its inventory item.");
        Assert.That(flowProgress.GetFlag(flowDefinition, placedFlag), Is.True);

        flowProgress.SetFlag(flowDefinition, placedFlag, false);
        placement.RefreshState();
        Assert.That(assembled.activeSelf, Is.True, "The placed state must restore from puzzle progress.");
        Assert.That(flowProgress.GetFlag(flowDefinition, placedFlag), Is.True, "Restored placement must also restore the door gate.");
        inventory.AddItem(item);
        Assert.That(UseItem().Handled, Is.False, "An installed ladder cannot be used a second time.");
        Assert.That(inventory.GetQuantity(item), Is.EqualTo(1), "A repeated request must not consume another ladder.");
    }

    [Test]
    public void ResettingPuzzle_RestoresDebrisAndClearsPlacement()
    {
        SetPuzzleState(PuzzleState.Rewarded);
        inventory.AddItem(item);
        Assert.That(UseItem().Handled, Is.True);

        SetPuzzleState(PuzzleState.Available);

        Assert.That(placement.IsPlaced, Is.False);
        Assert.That(parts.activeSelf, Is.True);
        Assert.That(assembled.activeSelf, Is.False);
        Assert.That(partsCollision.gameObject.activeInHierarchy, Is.True);
        Assert.That(assembledCollision.gameObject.activeInHierarchy, Is.False);
        Assert.That(flowProgress.GetFlag(flowDefinition, placedFlag), Is.False);
    }

    [Test]
    public void InventoryInstallationAndRestore_DoNotRequestCameraPresentation()
    {
        GameObject cameraObject = new GameObject("LadderPresentationTestCamera");
        cameraObject.transform.SetParent(services.transform);
        cameraObject.AddComponent<CinemachineCamera>();
        CameraFocusPresentation focus = cameraObject.AddComponent<CameraFocusPresentation>();
        CameraPresentationDirector director = services.AddComponent<CameraPresentationDirector>();
        SerializedObject directorData = new SerializedObject(director);
        directorData.FindProperty("focusCamera").objectReferenceValue = focus;
        directorData.ApplyModifiedPropertiesWithoutUndo();
        PuzzleCameraPresentation presentation = map.GetComponent<PuzzleCameraPresentation>();
        Assert.That(presentation, Is.Not.Null);
        typeof(PuzzleCameraPresentation).GetField("director", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(presentation, director);

        SetPuzzleState(PuzzleState.Rewarded);
        inventory.AddItem(item);
        Assert.That(director.IsPresenting, Is.False);
        actor.position = anchor.position + Vector3.right * 3f;
        Assert.That(UseItem().Handled, Is.False);
        Assert.That(director.IsPresenting, Is.False);
        actor.position = anchor.position;
        Assert.That(UseItem().Handled, Is.True);
        Assert.That(assembled.activeInHierarchy, Is.True);
        Assert.That(inventory.GetQuantity(item), Is.Zero);
        Assert.That(flowProgress.GetFlag(flowDefinition, placedFlag), Is.True);
        typeof(PuzzleCameraPresentation).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(presentation, null);
        Assert.That(director.IsPresenting, Is.False, "Installing a ladder must not start a completion zoom.");
        Assert.That(focus.Weight, Is.Zero);
        placement.RefreshState();
        typeof(PuzzleCameraPresentation).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(presentation, null);
        Assert.That(director.IsPresenting, Is.False, "Restoring saved placement must not start a zoom.");
    }

    [TestCase(0f, true)]
    [TestCase(2.5f, true)]
    [TestCase(2.6f, false)]
    public void LadderItem_CanOnlyBeUsedWithinDoorRange(float distance, bool expected)
    {
        SetPuzzleState(PuzzleState.Rewarded);
        inventory.AddItem(item);
        actor.position = anchor.position + Vector3.right * distance;

        InventoryItemUseRequest request = UseItem();

        Assert.That(request.Handled, Is.EqualTo(expected));
        Assert.That(placement.IsPlaced, Is.EqualTo(expected));
        Assert.That(assembled.activeSelf, Is.EqualTo(expected));
        Assert.That(flowProgress.GetFlag(flowDefinition, placedFlag), Is.EqualTo(expected));
        Assert.That(inventory.GetQuantity(item), Is.EqualTo(expected ? 0 : 1));
    }

    [Test]
    public void LadderItem_ResolvesPlayerInItsOwnScene()
    {
        SetPuzzleState(PuzzleState.Rewarded);
        inventory.AddItem(item);
        actor.gameObject.AddComponent<ForwardInteractionController>();
        CharacterController character = actor.GetComponent<CharacterController>();
        character.radius = 0.13f;
        character.height = 0.3f;
        character.center = new Vector3(0f, 0.15f, 0f);
        character.skinWidth = 0.01f;
        typeof(ChapterOneLadderPlacement).GetField("playerTransform", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(placement, null);

        Assert.That(UseItem().Handled, Is.True);
        Assert.That(placement.IsPlaced, Is.True);
        Assert.That(inventory.GetQuantity(item), Is.Zero);
    }

    [Test]
    public void LadderItem_CannotBeUsedOnAnotherFloorAboveDoor()
    {
        SetPuzzleState(PuzzleState.Rewarded);
        inventory.AddItem(item);
        actor.position = anchor.position + Vector3.up * 3f;

        Assert.That(UseItem().Handled, Is.False);
        Assert.That(placement.IsPlaced, Is.False);
        Assert.That(inventory.GetQuantity(item), Is.EqualTo(1));
    }

    [Test]
    public void LadderItem_MissingPlacementAnchorCannotUnlockDoor()
    {
        SetPuzzleState(PuzzleState.Rewarded);
        inventory.AddItem(item);
        SerializedObject settings = new SerializedObject(placement);
        settings.FindProperty("placementAnchor").objectReferenceValue = null;
        settings.ApplyModifiedPropertiesWithoutUndo();

        Assert.That(UseItem().Handled, Is.False);
        Assert.That(flowProgress.GetFlag(flowDefinition, placedFlag), Is.False);
        Assert.That(inventory.GetQuantity(item), Is.EqualTo(1));
    }

    [Test]
    public void InstalledLadder_SupportsJumpsFromLowerTreadToTop()
    {
        SetPuzzleState(PuzzleState.Rewarded);
        inventory.AddItem(item);
        Assert.That(UseItem().Handled, Is.True);
        Assert.That(assembledCollision, Is.TypeOf<MeshCollider>());
        Assert.That(((MeshCollider)assembledCollision).convex, Is.False);
        Assert.That(assembledCollision.attachedRigidbody, Is.Null, "The installed ladder must stay fixed while the player lands on it.");
        Assert.That(parts.GetComponent<Rigidbody>(), Is.Not.Null, "Only the broken parts retain their movable body.");
        Assert.That(parts.GetComponent<MovableObject>(), Is.Not.Null);

        GameObject playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/04.Prefabs/Chapter01/CH01_Player.prefab");
        CharacterController sourceController = playerPrefab.GetComponentInChildren<CharacterController>(true);
        ThirdPersonController sourceMovement = sourceController.GetComponent<ThirdPersonController>();
        Scene originalScene = map.scene;
        Scene physicsScene = EditorSceneManager.NewPreviewScene();
        GameObject player = null;
        GameObject floor = null;
        try
        {
            // Keep the real placement component and its installed collision mesh in the same
            // isolated physics scene as the player so the access test checks their actual wiring.
            SceneManager.MoveGameObjectToScene(map, physicsScene);
            GameObject installedLadder = assembled;

            Vector3 origin = installedLadder.transform.position;
            floor = new GameObject("LadderJumpTestFloor");
            SceneManager.MoveGameObjectToScene(floor, physicsScene);
            floor.transform.position = new Vector3(origin.x, -0.05f, origin.z);
            floor.AddComponent<BoxCollider>().size = new Vector3(4f, 0.1f, 4f);

            player = new GameObject("LadderJumpTestPlayer");
            SceneManager.MoveGameObjectToScene(player, physicsScene);
            player.layer = sourceController.gameObject.layer;
            player.transform.localScale = sourceController.transform.lossyScale;
            CharacterController controller = player.AddComponent<CharacterController>();
            EditorUtility.CopySerialized(sourceController, controller);
            player.transform.position = new Vector3(origin.x, 0.02f, origin.z + 0.52f);
            ThirdPersonController movement = player.AddComponent<ThirdPersonController>();
            SerializedObject movementSettings = new SerializedObject(movement);
            movementSettings.FindProperty("movementProfile").objectReferenceValue = sourceMovement.MovementProfile;
            movementSettings.ApplyModifiedPropertiesWithoutUndo();
            if (movement.Motor == null)
            {
                typeof(ThirdPersonController).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(movement, null);
            }

            MovementMotor motor = movement.Motor;
            PlayerMovementProfile profile = sourceMovement.MovementProfile;
            motor.Gravity = sourceMovement.CurrentGravity;
            motor.TerminalVelocity = profile != null ? profile.TerminalVelocity : 53f;
            motor.GroundLayers = profile != null ? profile.GroundLayers : 1;
            float footRadius = profile != null ? Mathf.Min(controller.radius, Mathf.Max(0.01f, profile.GroundedRadius)) : controller.radius;
            Vector3 playerScale = player.transform.lossyScale;
            motor.FootSupportRadius = footRadius * Mathf.Max(Mathf.Abs(playerScale.x), Mathf.Abs(playerScale.z)) *
                (profile != null ? Mathf.Clamp(profile.FootSupportRadiusRatio, 0.1f, 1f) : 0.55f);
            motor.MaxStepHeight = 0.06f;
            motor.SlopeLimit = 45f;
            PhysicsScene physics = physicsScene.GetPhysicsScene();
            Physics.SyncTransforms();
            for (int i = 0; i < 30; i++)
            {
                motor.Step(Vector3.zero, 1f / 120f);
                physics.Simulate(1f / 120f);
            }
            Assert.That(placement.IsStandingOnTop(player), Is.False, "The floor must not grant door access.");

            float previousSurface = 0f;
            // Land on the lower tread, middle tread, then the top using Lolo's current jump settings.
            float[] landingOffsets = { 0.33f, 0.275f, 0f };
            for (int i = 0; i < landingOffsets.Length; i++)
            {
                Assert.That(JumpToward(physics, motor, sourceMovement, origin.z + landingOffsets[i]), Is.True,
                    "Lolo must land after jump " + (i + 1));
                Assert.That(TryGetLadderSupport(physics, motor, installedLadder.transform, out float surface), Is.True,
                    "The ladder must provide walkable support after jump " + (i + 1));
                Assert.That(surface, Is.GreaterThan(previousSurface + 0.1f));
                Assert.That(placement.IsStandingOnTop(player), Is.EqualTo(i == landingOffsets.Length - 1),
                    "Only the highest installed ladder tread must grant door access after jump " + (i + 1));
                previousSurface = surface;
            }

            Assert.That(previousSurface, Is.EqualTo(installedLadder.GetComponent<Renderer>().bounds.max.y).Within(0.01f));
            Vector3 landingPosition = player.transform.position;
            for (int i = 0; i < 120; i++)
            {
                motor.Step(Vector3.zero, 1f / 120f);
                physics.Simulate(1f / 120f);
            }

            Assert.That(player.transform.position.y, Is.EqualTo(landingPosition.y).Within(0.01f),
                "Lolo must remain supported on the installed ladder.");
            Assert.That(installedLadder.transform.position, Is.EqualTo(origin));
        }
        finally
        {
            if (player != null)
            {
                Object.DestroyImmediate(player);
            }
            if (map != null && originalScene.IsValid() && originalScene.isLoaded)
            {
                SceneManager.MoveGameObjectToScene(map, originalScene);
            }
            if (floor != null)
            {
                Object.DestroyImmediate(floor);
            }

            EditorSceneManager.ClosePreviewScene(physicsScene);
        }
    }

    private static bool JumpToward(PhysicsScene physics, MovementMotor motor, ThirdPersonController movement, float targetZ)
    {
        const float deltaTime = 1f / 120f;
        motor.Launch(Mathf.Sqrt(movement.CurrentJumpHeight * -2f * movement.CurrentGravity));
        for (int i = 0; i < 180; i++)
        {
            float horizontalStep = movement.CurrentMoveSpeed * deltaTime;
            float displacementZ = Mathf.Clamp(targetZ - motor.Position.z, -horizontalStep, horizontalStep);
            motor.Step(new Vector3(0f, 0f, displacementZ / deltaTime), deltaTime);
            physics.Simulate(deltaTime);
            if (motor.Grounded)
            {
                return true;
            }
        }

        return false;
    }

    private static bool TryGetLadderSupport(PhysicsScene physics, MovementMotor motor, Transform ladder, out float surface)
    {
        float radius = motor.CapsuleRadius * Mathf.Max(Mathf.Abs(motor.transform.lossyScale.x), Mathf.Abs(motor.transform.lossyScale.z));
        float lift = Mathf.Max(0.01f, radius * 0.5f);
        Bounds bounds = motor.Bounds;
        Vector3 origin = new Vector3(bounds.center.x, bounds.min.y + lift, bounds.center.z);
        float probeDistance = lift + motor.SkinWidth + radius * 0.1f;
        float minimumNormalY = Mathf.Cos(motor.SlopeLimit * Mathf.Deg2Rad);
        for (int i = 0; i < 9; i++)
        {
            float angle = i * Mathf.PI * 0.25f;
            Vector3 offset = i == 8 ? Vector3.zero : new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
            if (physics.Raycast(origin + offset, Vector3.down, out RaycastHit hit, probeDistance, 1, QueryTriggerInteraction.Ignore) &&
                hit.normal.y >= minimumNormalY && hit.collider.transform.IsChildOf(ladder))
            {
                surface = hit.point.y;
                return true;
            }
        }

        surface = 0f;
        return false;
    }

    private InventoryItemUseRequest UseItem()
    {
        InventoryItemUseRequest request = new InventoryItemUseRequest(inventory, item);
        EventBus.Publish(request);
        return request;
    }

    [Test]
    public void OccupiedInstallationWithoutASafePoint_PreservesLadderItemAndDoorGate()
    {
        WorldObjectActivationGuard guard = new SerializedObject(placement)
            .FindProperty("placementGuard").objectReferenceValue as WorldObjectActivationGuard;
        Assert.That(guard, Is.Not.Null);
        CharacterController character = actor.gameObject.AddComponent<CharacterController>();
        character.radius = 0.13f;
        character.height = 0.3f;
        character.center = new Vector3(0f, 0.15f, 0f);
        actor.position = guard.transform.position;
        SerializedObject settings = new SerializedObject(guard);
        settings.FindProperty("safePoints").arraySize = 0;
        settings.ApplyModifiedPropertiesWithoutUndo();
        SetPuzzleState(PuzzleState.Rewarded);
        inventory.AddItem(item);

        Assert.That(UseItem().Handled, Is.False);
        Assert.That(inventory.GetQuantity(item), Is.EqualTo(1));
        Assert.That(placement.IsPlaced, Is.False);
        Assert.That(assembled.activeSelf, Is.False);
        Assert.That(flowProgress.GetFlag(flowDefinition, placedFlag), Is.False);
    }

    private void SetPuzzleState(PuzzleState state)
    {
        PuzzleState previous = puzzle.State;
        SerializedObject settings = new SerializedObject(puzzle);
        settings.FindProperty("state").enumValueIndex = (int)state;
        settings.ApplyModifiedPropertiesWithoutUndo();
        EventBus.Publish(new PuzzleStateChangedEvent(puzzle, previous, state));
    }

    [Test]
    public void RestoredOccupiedLadder_DefersAppearanceAndDoorAccessUntilThePlayerClears()
    {
        WorldObjectActivationGuard guard = new SerializedObject(placement)
            .FindProperty("placementGuard").objectReferenceValue as WorldObjectActivationGuard;
        CharacterController character = actor.gameObject.AddComponent<CharacterController>();
        actor.gameObject.tag = "Player";
        character.radius = 0.13f;
        character.height = 0.3f;
        character.center = new Vector3(0f, 0.15f, 0f);
        actor.position = guard.transform.position;
        SerializedObject settings = new SerializedObject(guard);
        settings.FindProperty("safePoints").arraySize = 0;
        settings.ApplyModifiedPropertiesWithoutUndo();
        SetPuzzleState(PuzzleState.Rewarded);
        GameServices.PuzzleProgress.SavePlacement("attic_ladder_world", "ladder", "installed");
        placement.RefreshState();
        Assert.That(placement.IsPlaced, Is.True, "Deferred restoration must preserve saved placement.");
        Assert.That(assembled.activeSelf, Is.False);
        Assert.That(flowProgress.GetFlag(flowDefinition, placedFlag), Is.False);
        actor.position = guard.transform.position + Vector3.left * 2f;
        placement.RefreshState();
        Assert.That(assembled.activeSelf, Is.True);
        Assert.That(flowProgress.GetFlag(flowDefinition, placedFlag), Is.True);
    }

    private static Object SwapService(string name, Object value)
    {
        FieldInfo field = typeof(GameServices).GetField(name, BindingFlags.Static | BindingFlags.NonPublic);
        Object previous = field.GetValue(null) as Object;
        field.SetValue(null, value);
        return previous;
    }

    private void InvokeLifecycle(string method)
    {
        typeof(ChapterOneLadderPlacement).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(placement, null);
    }
}
