using System.Reflection;
using NUnit.Framework;
using StarterAssets;
using Unity.Cinemachine;
using UnityEditor;
using UnityEngine;

public sealed class PuzzleTestLauncherTests
{
    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
    private GameObject rig;
    private PuzzleTestLauncher launcher;
    private ThirdPersonController movement;
    private CharacterController character;
    private CinemachineCamera followCamera;
    private CinemachineThirdPersonFollow follow;
    private Camera outputCamera;

    [SetUp]
    public void SetUp()
    {
        rig = new GameObject("PuzzleTestRig");
        rig.transform.position = new Vector3(3000f, 3000f, 3000f);
        GameObject actor = CreateChild("Actor", rig.transform);
        character = actor.AddComponent<CharacterController>();
        movement = actor.AddComponent<ThirdPersonController>();
        GameObject target = CreateChild("CameraTarget", actor.transform);
        GameObject cameraObject = CreateChild("FollowCamera", rig.transform);
        followCamera = cameraObject.AddComponent<CinemachineCamera>();
        followCamera.Follow = target.transform;
        follow = cameraObject.AddComponent<CinemachineThirdPersonFollow>();
        follow.CameraDistance = 3.5f;
        Quaternion rotation = Quaternion.Euler(45f, 45f, 0f);
        Vector3 position = actor.transform.position + new Vector3(-2f, 3f, -2f);
        followCamera.ForceCameraPosition(position, rotation);
        outputCamera = CreateChild("OutputCamera", rig.transform).AddComponent<Camera>();
        outputCamera.transform.SetPositionAndRotation(position, rotation);
        launcher = rig.AddComponent<PuzzleTestLauncher>();
        SetField("puzzleTestPlayer", rig);
        SetField("movementController", movement);
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(rig);
    }

    [TestCase(true)]
    [TestCase(false)]
    public void Teleport_KeepsTheRigCameraPoseAndZoom(bool characterEnabled)
    {
        character.enabled = characterEnabled;
        Vector3 rigPosition = rig.transform.position;
        Vector3 actorPosition = movement.transform.position;
        Vector3 cameraPosition = outputCamera.transform.position;
        Quaternion cameraRotation = outputCamera.transform.rotation;
        Vector3 virtualPosition = followCamera.State.RawPosition;
        Vector3 delta = new Vector3(-40f, 1f, 6f);
        Camera cameraBeforeTeleport = outputCamera;

        Teleport(actorPosition + delta);

        Assert.That(Vector3.Distance(movement.transform.position, actorPosition + delta), Is.LessThan(0.001f));
        Assert.That(rig.transform.position, Is.EqualTo(rigPosition), "Only the actor should move within the existing rig.");
        Assert.That(Vector3.Distance(outputCamera.transform.position, cameraPosition + delta), Is.LessThan(0.001f));
        Assert.That(Quaternion.Angle(outputCamera.transform.rotation, cameraRotation), Is.LessThan(0.001f));
        Assert.That(Vector3.Distance(followCamera.State.RawPosition, virtualPosition + delta), Is.LessThan(0.001f),
            "Cinemachine follow history must move with a teleport.");
        Assert.That(follow.CameraDistance, Is.EqualTo(3.5f));
        Assert.That(rig.GetComponentInChildren<Camera>(), Is.SameAs(cameraBeforeTeleport));
        Assert.That(character.enabled, Is.EqualTo(characterEnabled));
    }

    [Test]
    public void Teleport_DoesNotWarpACameraFollowingAnotherTarget()
    {
        GameObject otherTarget = CreateChild("OtherTarget", rig.transform);
        followCamera.Follow = otherTarget.transform;
        Vector3 position = followCamera.transform.position;

        Teleport(movement.transform.position + Vector3.right * 30f);

        Assert.That(followCamera.transform.position, Is.EqualTo(position));
    }

    [Test]
    public void Reset_EnablesARewardedPuzzleForAnotherPlay()
    {
        GameObject puzzleObject = CreateChild("Puzzle", rig.transform);
        PuzzleController puzzle = puzzleObject.AddComponent<PuzzleController>();
        puzzle.enabled = false;
        SerializedObject puzzleSettings = new SerializedObject(puzzle);
        puzzleSettings.FindProperty("state").enumValueIndex = (int)PuzzleState.Rewarded;
        puzzleSettings.ApplyModifiedPropertiesWithoutUndo();

        SerializedObject settings = new SerializedObject(launcher);
        SerializedProperty entries = settings.FindProperty("puzzleEntries");
        entries.arraySize = 1;
        entries.GetArrayElementAtIndex(0).FindPropertyRelative("puzzleController").objectReferenceValue = puzzle;
        settings.ApplyModifiedPropertiesWithoutUndo();
        System.Array configuredEntries = (System.Array)typeof(PuzzleTestLauncher)
            .GetField("puzzleEntries", PrivateInstance).GetValue(launcher);

        typeof(PuzzleTestLauncher).GetMethod("ResetPuzzle", BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, new object[] { configuredEntries.GetValue(0) });

        Assert.That(puzzle.enabled, Is.True);
        Assert.That(puzzle.State, Is.EqualTo(PuzzleState.Available));
    }

    [Test]
    public void InitialSetup_DoesNotRegrantSpentToolsOrClearInventoryForAnotherLauncher()
    {
        InventoryManager inventory = rig.AddComponent<InventoryManager>();
        AlbumCollection album = rig.AddComponent<AlbumCollection>();
        PuzzleProgressManager progress = rig.AddComponent<PuzzleProgressManager>();
        ItemDefinition tool = ScriptableObject.CreateInstance<ItemDefinition>();
        ItemDefinition acquiredItem = ScriptableObject.CreateInstance<ItemDefinition>();
        try
        {
            SetField("testItems", new ItemDefinition[] { tool });
            InitializeTestState(launcher, inventory, album, progress);
            Assert.That(inventory.GetQuantity(tool), Is.EqualTo(1));
            inventory.RemoveItem(tool);
            inventory.AddItem(acquiredItem, 3);

            PuzzleTestLauncher anotherLauncher = CreateChild("AnotherLauncher", rig.transform)
                .AddComponent<PuzzleTestLauncher>();
            typeof(PuzzleTestLauncher).GetField("testItems", PrivateInstance)
                .SetValue(anotherLauncher, new ItemDefinition[] { tool });
            InitializeTestState(anotherLauncher, inventory, album, progress);

            Assert.That(inventory.GetQuantity(tool), Is.Zero);
            Assert.That(inventory.GetQuantity(acquiredItem), Is.EqualTo(3));
        }
        finally
        {
            Object.DestroyImmediate(tool);
            Object.DestroyImmediate(acquiredItem);
        }
    }

    [Test]
    public void InitialSetup_GrantsToolsAgainForANewInventorySession()
    {
        InventoryManager firstInventory = rig.AddComponent<InventoryManager>();
        InventoryManager secondInventory = CreateChild("NewSession", rig.transform).AddComponent<InventoryManager>();
        AlbumCollection album = rig.AddComponent<AlbumCollection>();
        PuzzleProgressManager progress = rig.AddComponent<PuzzleProgressManager>();
        ItemDefinition tool = ScriptableObject.CreateInstance<ItemDefinition>();
        try
        {
            SetField("testItems", new ItemDefinition[] { tool });
            InitializeTestState(launcher, firstInventory, album, progress);
            firstInventory.RemoveItem(tool);

            InitializeTestState(launcher, secondInventory, album, progress);

            Assert.That(firstInventory.GetQuantity(tool), Is.Zero);
            Assert.That(secondInventory.GetQuantity(tool), Is.EqualTo(1));
        }
        finally
        {
            Object.DestroyImmediate(tool);
        }
    }

    [Test]
    public void PuzzleSelection_PreservesInventoryAcrossRepeatedSelections()
    {
        InventoryManager inventory = rig.AddComponent<InventoryManager>();
        AlbumCollection album = rig.AddComponent<AlbumCollection>();
        PuzzleProgressManager progress = rig.AddComponent<PuzzleProgressManager>();
        ItemDefinition tool = ScriptableObject.CreateInstance<ItemDefinition>();
        ItemDefinition acquiredItem = ScriptableObject.CreateInstance<ItemDefinition>();
        try
        {
            SetField("testItems", new ItemDefinition[] { tool });
            InitializeTestState(launcher, inventory, album, progress);
            inventory.RemoveItem(tool);
            inventory.AddItem(acquiredItem, 3);

            GameObject puzzleObject = CreateChild("Puzzle", rig.transform);
            PuzzleController puzzle = puzzleObject.AddComponent<PuzzleController>();
            PuzzleInteractable interaction = puzzleObject.AddComponent<PuzzleInteractable>();
            Transform spawn = CreateChild("Spawn", rig.transform).transform;
            SerializedObject settings = new SerializedObject(launcher);
            SerializedProperty entries = settings.FindProperty("puzzleEntries");
            entries.arraySize = 1;
            SerializedProperty entry = entries.GetArrayElementAtIndex(0);
            entry.FindPropertyRelative("puzzleController").objectReferenceValue = puzzle;
            entry.FindPropertyRelative("puzzleInteractable").objectReferenceValue = interaction;
            entry.FindPropertyRelative("playerSpawnPoint").objectReferenceValue = spawn;
            settings.ApplyModifiedPropertiesWithoutUndo();

            for (int i = 0; i < 2; i++)
            {
                System.Collections.IEnumerator transition = (System.Collections.IEnumerator)typeof(PuzzleTestLauncher)
                    .GetMethod("SwitchTest", PrivateInstance).Invoke(launcher, new object[] { 0, false });
                Assert.That(transition.MoveNext(), Is.False, "No popup is open, so selection should finish immediately.");
            }

            Assert.That(puzzle.State, Is.EqualTo(PuzzleState.Available));
            Assert.That(inventory.GetQuantity(tool), Is.Zero);
            Assert.That(inventory.GetQuantity(acquiredItem), Is.EqualTo(3));
        }
        finally
        {
            Object.DestroyImmediate(tool);
            Object.DestroyImmediate(acquiredItem);
        }
    }

    private static void InitializeTestState(PuzzleTestLauncher target, InventoryManager inventory,
        AlbumCollection album, PuzzleProgressManager progress)
    {
        typeof(PuzzleTestLauncher).GetMethod("InitializeTestState", PrivateInstance)
            .Invoke(target, new object[] { inventory, album, progress });
    }

    private void Teleport(Vector3 position)
    {
        typeof(PuzzleTestLauncher).GetMethod("TeleportPlayer", PrivateInstance)
            .Invoke(launcher, new object[] { position });
    }

    private void SetField(string name, object value)
    {
        typeof(PuzzleTestLauncher).GetField(name, PrivateInstance).SetValue(launcher, value);
    }

    private static GameObject CreateChild(string name, Transform parent)
    {
        GameObject child = new GameObject(name);
        child.transform.SetParent(parent, false);
        return child;
    }
}

