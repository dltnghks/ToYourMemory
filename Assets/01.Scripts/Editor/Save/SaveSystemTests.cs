using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed class SaveSystemTests
{
    private GameObject root;
    private InventoryManager inventory;
    private PuzzleProgressManager puzzles;
    private FlowProgressManager flow;
    private SaveAssetCatalog catalog;
    private Dictionary<Type, Delegate> subscribers;
    private Dictionary<Type, Delegate> previousSubscribers;
    [SetUp]
    public void SetUp()
    {
        subscribers = (Dictionary<Type, Delegate>)typeof(EventBus).GetField("Subscribers", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
        previousSubscribers = new Dictionary<Type, Delegate>(subscribers);
        subscribers.Clear();
        root = new GameObject("SaveSystemTests");
        root.AddComponent<DataRegistry>().Initialize();
        inventory = root.AddComponent<InventoryManager>();
        puzzles = root.AddComponent<PuzzleProgressManager>();
        flow = root.AddComponent<FlowProgressManager>();
        typeof(FlowProgressManager).GetMethod("OnDisable", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(flow, null);
        typeof(FlowProgressManager).GetMethod("OnEnable", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(flow, null);
        catalog = SaveAssetCatalog.GetDefault();
        Assert.That(catalog, Is.Not.Null);
        catalog.Initialize();
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(root);
        subscribers.Clear();
        foreach (KeyValuePair<Type, Delegate> pair in previousSubscribers)
        {
            subscribers.Add(pair.Key, pair.Value);
        }
    }

    [Test]
    public void InventoryRoundTrip_PreservesOrderAndSuitFabricsWithoutAcquisitionEvents()
    {
        ItemDefinition duster = catalog.GetItem("attic_duster");
        ItemDefinition suit = catalog.GetItem("attic_repaired_suit");
        inventory.AddItem(duster);
        inventory.AddItem(suit);
        inventory.SetItemData(suit, new RepairedSuitFabricData(new Dictionary<string, FabricType>{{RepairedSuitFabricData.CardiganId, FabricType.Striped}, {RepairedSuitFabricData.NecktieId, FabricType.Dot}, {RepairedSuitFabricData.PantsId, FabricType.Check}}));
        List<GameSaveData.InventoryItem> snapshot = inventory.CaptureState();
        inventory.Clear();
        int acquired = 0;
        int dirty = 0;
        EventBus.Subscribe<ItemAcquiredEvent>(data => acquired++);
        EventBus.Subscribe<SessionProgressChangedEvent>(data => dirty++);
        inventory.RestoreState(snapshot, catalog);
        Assert.That(inventory.Items[0].Item, Is.SameAs(duster));
        Assert.That(inventory.Items[1].Item, Is.SameAs(suit));
        Assert.That(inventory.TryGetItemData(suit, out RepairedSuitFabricData fabrics), Is.True);
        Assert.That(fabrics.Matches(FabricType.Striped, FabricType.Dot, FabricType.Check), Is.True);
        Assert.That(acquired, Is.Zero);
        Assert.That(dirty, Is.Zero);
    }

    [Test]
    public void InvalidInventoryRestore_DoesNotReplaceCurrentInventory()
    {
        inventory.AddItem(catalog.GetItem("attic_duster"));
        Assert.Throws<InvalidOperationException>(() => inventory.RestoreState(new List<GameSaveData.InventoryItem>{new GameSaveData.InventoryItem{itemId = "attic_driver", quantity = 1}, new GameSaveData.InventoryItem{itemId = "missing_item", quantity = 1}}, catalog));
        Assert.That(inventory.HasItem(catalog.GetItem("attic_duster")), Is.True);
        Assert.That(inventory.HasItem(catalog.GetItem("attic_driver")), Is.False);
    }

    [Test]
    public void PuzzleRoundTrip_PreservesPartialProgressAndWorldLadderPlacement()
    {
        puzzles.SetState("attic_repair", PuzzleState.InProgress);
        puzzles.SavePlacement("attic_repair", "Striped_Cardigan", "Cardigan");
        puzzles.SaveSewProgress("attic_repair", "Cardigan");
        puzzles.SaveScrewProgress("attic_ladder", "screw_01");
        puzzles.SavePlacement("attic_ladder_world", "ladder", "installed");
        List<GameSaveData.PuzzleProgress> data = puzzles.CaptureState();
        puzzles.ClearAll();
        puzzles.RestoreState(data);
        Assert.That(puzzles.TryGetState("attic_repair", out PuzzleState state), Is.True);
        Assert.That(state, Is.EqualTo(PuzzleState.InProgress));
        Assert.That(puzzles.IsSewCompleted("attic_repair", "Cardigan"), Is.True);
        Assert.That(puzzles.IsCutCompleted("attic_repair", "Cardigan"), Is.True);
        Assert.That(puzzles.IsScrewTightened("attic_ladder", "screw_01"), Is.True);
        Assert.That(puzzles.TryGetPlacement("attic_ladder_world", "ladder", out string slot), Is.True);
        Assert.That(slot, Is.EqualTo("installed"));
    }

    [Test]
    public void CapturedPuzzleData_IsIndependentOfSubsequentChanges()
    {
        puzzles.SavePlacement("attic_ladder_world", "ladder", "installed");
        List<GameSaveData.PuzzleProgress> data = puzzles.CaptureState();
        puzzles.RemovePlacement("attic_ladder_world", "ladder");
        Assert.That(data[0].placements[0].slotId, Is.EqualTo("installed"));
    }

    [Test]
    public void FlowRoundTrip_PreservesConsumedItemHistoryAndChecklistPresentation()
    {
        FlowDefinition definition = AssetDatabase.LoadAssetAtPath<FlowDefinition>("Assets/08.ScriptableObjects/Core/Flow/Chapter1FlowDefinition.asset");
        FlowFlagKey flag = AssetDatabase.LoadAssetAtPath<FlowFlagKey>("Assets/08.ScriptableObjects/Core/Flow/Keys/Ch01_RepairedSuitAcceptedFlag.asset");
        HintChecklistDefinition checklist = AssetDatabase.LoadAssetAtPath<HintChecklistDefinition>("Assets/08.ScriptableObjects/UI/Hint/Chapter1HintChecklist.asset");
        DialogueGroupAsset dialogue = AssetDatabase.LoadAssetAtPath<DialogueGroupAsset>("Assets/08.ScriptableObjects/Core/Dialogue/Groups/ch01.room.curtain.asset");
        ItemDefinition doorknob = catalog.GetItem("attic_doorknob");
        inventory.AddItem(doorknob);
        inventory.RemoveItem(doorknob);
        EventBus.Publish(new DialogueFinishedEvent(dialogue));
        flow.MarkExecuted(definition, "ch01.scene.dark");
        flow.SetFlag(definition, flag, true);
        flow.MarkChecklistEntryPresented(checklist, checklist.Pages[0].Entries[0]);
        flow.MarkPuzzleMilestoneCompleted("attic_mirror", "mirror.reflection_viewed");
        GameSaveData data = CreateData();
        flow.CaptureState(data);
        SaveDataValidator.Validate(data, catalog);
        flow.ClearAll();
        int replayed = 0;
        EventBus.Subscribe<DialogueFinishedEvent>(eventData => replayed++);
        EventBus.Subscribe<SessionProgressChangedEvent>(eventData => replayed++);
        flow.RestoreState(data, catalog);
        Assert.That(flow.WasItemAcquired(doorknob), Is.True);
        Assert.That(inventory.HasItem(doorknob), Is.False);
        Assert.That(flow.WasDialogueCompleted(dialogue), Is.True);
        Assert.That(flow.WasExecuted(definition, "ch01.scene.dark"), Is.True);
        Assert.That(flow.GetFlag(definition, flag), Is.True);
        Assert.That(flow.WasChecklistEntryPresented(checklist, checklist.Pages[0].Entries[0]), Is.True);
        Assert.That(flow.WasChecklistEntryPresented(checklist, checklist.Pages[0].Entries[1]), Is.False);
        Assert.That(flow.WasPuzzleMilestoneCompleted("attic_mirror", "mirror.reflection_viewed"), Is.True);
        Assert.That(replayed, Is.Zero);
    }

    [Test]
    public void ChapterAndAlbumRoundTrip_PreservesUnlocksWithoutCompletionEvents()
    {
        SceneFlowManager chapters = root.AddComponent<SceneFlowManager>();
        GameSaveData data = CreateData();
        data.completedChapters.Add(ChapterId.Attic);
        data.visitedChapters.Add(ChapterId.Attic);
        data.advancedChapters.Add(ChapterId.Attic);
        int completed = 0;
        EventBus.Subscribe<ChapterCompletedEvent>(eventData => completed++);
        chapters.RestoreChapterProgress(data);
        Assert.That(chapters.IsChapterCompleted(ChapterId.Attic), Is.True);
        Assert.That(chapters.IsChapterUnlocked(ChapterId.Stairs), Is.True);
        Assert.That(completed, Is.Zero);
        AlbumCollection album = root.AddComponent<AlbumCollection>();
        album.RestoreState(new List<string>{"test_entry"});
        Assert.That(album.CaptureState(), Is.EquivalentTo(new[]{"test_entry"}));
    }

    [TestCase(0)]
    [TestCase(3)]
    public void UnsupportedVersion_IsRejected(int version)
    {
        GameSaveData data = CreateData();
        data.schemaVersion = version;
        Assert.Throws<InvalidOperationException>(() => SaveDataValidator.Validate(data, catalog));
    }

    [Test]
    public void UnknownRequiredId_IsRejected()
    {
        GameSaveData data = CreateData();
        data.acquiredItems.Add("missing_item");
        Assert.Throws<InvalidOperationException>(() => SaveDataValidator.Validate(data, catalog));
    }

    [Test]
    public void InvalidCoordinatesAndDuplicateObjects_AreRejected()
    {
        GameSaveData data = CreateData();
        data.player.position = new Vector3(float.NaN, 0f, 0f);
        Assert.Throws<InvalidOperationException>(() => SaveDataValidator.Validate(data, catalog));
        data.player.position = Vector3.zero;
        data.worlds.Add(new GameSaveData.ChapterWorld{chapterId = ChapterId.Attic, sceneId = SceneId.Chapter01Attic, objects = new List<GameSaveData.WorldPose>{new GameSaveData.WorldPose{objectId = "box"}, new GameSaveData.WorldPose{objectId = "box"}}});
        Assert.Throws<InvalidOperationException>(() => SaveDataValidator.Validate(data, catalog));
    }

    [Test]
    public void JsonRoundTrip_PreservesStateAndRotation()
    {
        GameSaveData data = CreateData();
        data.player.rotation = Quaternion.Euler(0f, 123f, 0f);
        data.puzzles.Add(new GameSaveData.PuzzleProgress{progressKey = "attic_curtains", state = PuzzleState.Solved});
        GameSaveData loaded = JsonUtility.FromJson<GameSaveData>(JsonUtility.ToJson(data));
        SaveDataValidator.Validate(loaded, catalog);
        Assert.That(loaded.puzzles[0].state, Is.EqualTo(PuzzleState.Solved));
        Assert.That(Quaternion.Angle(loaded.player.rotation, data.player.rotation), Is.LessThan(0.01f));
    }

    [Test]
    public void WorldCoordinates_UseAStableReferenceInsteadOfTheObjectName()
    {
        GameObject basis = new GameObject("WorldReference");
        basis.transform.SetParent(root.transform);
        basis.transform.position = new Vector3(5f, 2f, 3f);
        basis.transform.rotation = Quaternion.Euler(0f, 35f, 0f);
        GameObject target = new GameObject("Box");
        target.transform.SetParent(root.transform);
        target.transform.position = new Vector3(8f, 2f, 4f);
        SaveableWorldTransform saveable = target.AddComponent<SaveableWorldTransform>();
        SerializedObject settings = new SerializedObject(saveable);
        settings.FindProperty("objectId").stringValue = "stable_box";
        settings.FindProperty("reference").objectReferenceValue = basis.transform;
        settings.ApplyModifiedPropertiesWithoutUndo();
        GameSaveData.WorldPose pose = saveable.CaptureState();
        target.name = "RenamedBox";
        target.transform.position = Vector3.zero;
        saveable.ApplyState(pose);
        Assert.That(Vector3.Distance(target.transform.position, new Vector3(8f, 2f, 4f)), Is.LessThan(0.001f));
        Assert.That(pose.objectId, Is.EqualTo("stable_box"));
    }

    public static GameSaveData CreateData()
    {
        return new GameSaveData{slotId = SaveManager.ManualSlot, savedAtUtc = DateTime.UtcNow.ToString("O"), currentChapterId = ChapterId.Attic, currentSceneId = SceneId.Chapter01Attic, player = new GameSaveData.PlayerPose{sceneId = SceneId.Chapter01Attic}};
    }

    [Test]
    public void ObstructedPlayerPose_UsesTheSceneFallback()
    {
        GameObject floor = new GameObject("Floor", typeof(BoxCollider));
        floor.transform.SetParent(root.transform);
        BoxCollider floorCollider = floor.GetComponent<BoxCollider>();
        floorCollider.center = new Vector3(0f, -0.25f, 0f);
        floorCollider.size = new Vector3(20f, 0.5f, 20f);
        GameObject obstacle = new GameObject("Obstacle", typeof(BoxCollider));
        obstacle.transform.SetParent(root.transform);
        obstacle.transform.position = new Vector3(4f, 1f, 0f);
        obstacle.GetComponent<BoxCollider>().size = Vector3.one * 2f;
        GameObject playerObject = new GameObject("Player", typeof(CharacterController));
        playerObject.transform.SetParent(root.transform);
        CharacterController player = playerObject.GetComponent<CharacterController>();
        player.height = 2f;
        player.radius = 0.5f;
        player.center = Vector3.up;
        GameObject fallback = new GameObject("Fallback");
        fallback.transform.SetParent(root.transform);
        ChapterSceneBindings bindings = root.AddComponent<ChapterSceneBindings>();
        SerializedObject settings = new SerializedObject(bindings);
        settings.FindProperty("sceneId").intValue = (int)SceneId.Chapter01Attic;
        settings.FindProperty("player").objectReferenceValue = player;
        settings.FindProperty("fallbackSpawn").objectReferenceValue = fallback.transform;
        settings.ApplyModifiedPropertiesWithoutUndo();
        bindings.SetFrozen(true);
        root.GetComponent<ChapterStateRestorer>().ApplyState(bindings, null, new GameSaveData.PlayerPose{sceneId = SceneId.Chapter01Attic, position = new Vector3(4f, 0f, 0f)});
        Assert.That(player.transform.position, Is.EqualTo(Vector3.zero));
        bindings.SetFrozen(false);
    }
}
