using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public sealed class PuzzleCheckpointTests
{
    private readonly Dictionary<FieldInfo, object> services = new Dictionary<FieldInfo, object>();
    private Dictionary<Type, Delegate> listeners;
    private Dictionary<Type, Delegate> previousListeners;
    private GameObject root;
    private Scene preview;
    private PuzzleProgressManager progress;
    private InventoryManager inventory;
    private SaveAssetCatalog catalog;
    [SetUp]
    public void SetUp()
    {
        Assert.That(EditorApplication.isPlaying, Is.False);
        foreach (FieldInfo field in typeof(GameServices).GetFields(BindingFlags.NonPublic | BindingFlags.Static))
        {
            services.Add(field, field.GetValue(null));
            field.SetValue(null, null);
        }

        listeners = (Dictionary<Type, Delegate>)typeof(EventBus).GetField("Subscribers", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
        previousListeners = new Dictionary<Type, Delegate>(listeners);
        listeners.Clear();
        preview = EditorSceneManager.NewPreviewScene();
        root = new GameObject("PuzzleCheckpointTests");
        root.SetActive(false);
        SceneManager.MoveGameObjectToScene(root, preview);
        progress = root.AddComponent<PuzzleProgressManager>();
        inventory = root.AddComponent<InventoryManager>();
        typeof(GameServices).GetField("puzzleProgress", BindingFlags.NonPublic | BindingFlags.Static).SetValue(null, progress);
        typeof(GameServices).GetField("inventory", BindingFlags.NonPublic | BindingFlags.Static).SetValue(null, inventory);
        catalog = SaveAssetCatalog.GetDefault();
        catalog.Initialize();
    }

    [TearDown]
    public void TearDown()
    {
        if (root != null)
        {
            Object.DestroyImmediate(root);
        }

        if (preview.IsValid())
        {
            EditorSceneManager.ClosePreviewScene(preview);
        }

        listeners.Clear();
        foreach (KeyValuePair<Type, Delegate> pair in previousListeners)
        {
            listeners.Add(pair.Key, pair.Value);
        }

        foreach (KeyValuePair<FieldInfo, object> pair in services)
        {
            pair.Key.SetValue(null, pair.Value);
        }

        services.Clear();
    }

    [Test]
    public void Door_ConsumedKnobAndPartialScrewsSurviveJsonRestore()
    {
        PuzzleController controller = CreateController("attic_door", PuzzleState.InProgress);
        DoorPuzzlePopup popup = CreatePopup<DoorPuzzlePopup>(controller);
        ItemDefinition knob = catalog.GetItem("attic_doorknob");
        ItemDefinition driver = catalog.GetItem("attic_driver");
        inventory.AddItem(knob);
        inventory.AddItem(driver);
        Assert.That(Invoke(popup, "InstallDoorknob", knob), Is.True);
        Assert.That(inventory.UseItem(knob), Is.True);
        DoorKnobPoint[] points = popup.GetComponentsInChildren<DoorKnobPoint>(true);
        Assert.That(points.Length, Is.GreaterThan(1));
        Assert.That(Invoke(popup, "TryRepairPoint", points[0], driver), Is.True);
        progress.SetState(controller.PuzzleId, PuzzleState.Available);
        GameSaveData saved = Snapshot();
        inventory.Clear();
        progress.ClearAll();
        inventory.RestoreState(saved.inventory, catalog);
        progress.RestoreState(saved.puzzles);
        PuzzleController restored = CreateController("attic_door", PuzzleState.Available);
        DoorPuzzlePopup recreated = CreatePopup<DoorPuzzlePopup>(restored);
        DoorKnobPoint[] restoredPoints = recreated.GetComponentsInChildren<DoorKnobPoint>(true);
        Assert.That(inventory.HasItem(knob), Is.False);
        Assert.That(recreated.HasDoorknob, Is.True);
        Assert.That(restoredPoints[0].IsRepaired, Is.True);
        Assert.That(restoredPoints[1].IsRepaired, Is.False);
        popup.InitializePuzzle(restored);
        Assert.That(popup.HasDoorknob && points[0].IsRepaired, Is.True);
        progress.ClearAll();
        popup.InitializePuzzle(CreateController("attic_door", PuzzleState.Available));
        Assert.That(popup.HasDoorknob, Is.False);
        foreach (DoorKnobPoint point in points)
        {
            Assert.That(point.IsRepaired, Is.False);
        }
    }

    [TestCase("attic_heightchart")]
    [TestCase("attic_mirror_cleaning")]
    public void Cleaning_IndividualTargetsRestoreAndCachedPopupResets(string puzzleId)
    {
        PuzzleController controller = CreateController(puzzleId, PuzzleState.InProgress);
        PuzzlePopupBase popup = CreatePopup<PuzzlePopupBase>(controller);
        MonoBehaviour target = puzzleId == "attic_heightchart" ? (MonoBehaviour)popup.GetComponentsInChildren<HeightChartDustTarget>(true)[0] : popup.GetComponentsInChildren<MirrorStainTarget>(true)[0];
        string id = target is HeightChartDustTarget dust ? dust.ProgressId : ((MirrorStainTarget)target).ProgressId;
        ItemDefinition tool = (ItemDefinition)new SerializedObject(target).FindProperty("acceptedItem").objectReferenceValue;
        Assert.That(((IPuzzleItemUseTarget)target).UseItem(tool), Is.True);
        Assert.That(progress.IsTargetCompleted(puzzleId, id), Is.True);
        GameSaveData saved = Snapshot();
        progress.ClearAll();
        popup.InitializePuzzle(CreateController(puzzleId, PuzzleState.Available));
        Assert.That(target.gameObject.activeSelf, Is.True);
        progress.RestoreState(saved.puzzles);
        int replayed = 0;
        EventBus.Subscribe<PuzzleCompletedEvent>(eventData => replayed++);
        EventBus.Subscribe<ItemAcquiredEvent>(eventData => replayed++);
        popup.InitializePuzzle(CreateController(puzzleId, PuzzleState.Available));
        Assert.That(target.gameObject.activeSelf, Is.False);
        Assert.That(replayed, Is.Zero);
        PuzzlePopupBase recreated = CreatePopup<PuzzlePopupBase>(CreateController(puzzleId, PuzzleState.Available));
        MonoBehaviour recreatedTarget = puzzleId == "attic_heightchart" ? (MonoBehaviour)recreated.GetComponentsInChildren<HeightChartDustTarget>(true)[0] : recreated.GetComponentsInChildren<MirrorStainTarget>(true)[0];
        Assert.That(recreatedTarget.gameObject.activeSelf, Is.False);
    }

    [Test]
    public void Pickup_CachedCollectedDusterReappearsForAnEarlierSaveAndNewGame()
    {
        PuzzleController controller = CreateController("attic_curtains", PuzzleState.Solved);
        CurtainPuzzlePopup popup = CreatePopup<CurtainPuzzlePopup>(controller);
        PuzzleItemPickup pickup = popup.GetComponentsInChildren<PuzzleItemPickup>(true)[0];
        Set(pickup, "closePopupAfterPickup", false);
        GameSaveData earlier = Snapshot();
        root.SetActive(true);
        popup.gameObject.SetActive(true);
        pickup.OnPointerClick(null);
        Assert.That(inventory.GetQuantity(catalog.GetItem("attic_duster")), Is.EqualTo(1));
        Assert.That(progress.IsTargetCompleted(controller.PuzzleId, pickup.ProgressId), Is.True);
        Assert.That(pickup.gameObject.activeSelf, Is.False);
        progress.RestoreState(earlier.puzzles);
        inventory.RestoreState(earlier.inventory, catalog);
        popup.InitializePuzzle(CreateController("attic_curtains", PuzzleState.Solved));
        Assert.That(pickup.gameObject.activeSelf, Is.True);
        pickup.OnPointerClick(null);
        Assert.That(inventory.GetQuantity(catalog.GetItem("attic_duster")), Is.EqualTo(1));
        progress.ClearAll();
        inventory.Clear();
        popup.InitializePuzzle(CreateController("attic_curtains", PuzzleState.Available));
        Assert.That(pickup.gameObject.activeSelf, Is.True);
        Assert.That(popup.IsPuzzleSolved, Is.False);
    }

    [Test]
    public void Winder_CachedCompletedHandleDoesNotCarryIntoAnotherSession()
    {
        WinderPuzzlePopup popup = CreatePopup<WinderPuzzlePopup>(CreateController("attic_winder", PuzzleState.Completed));
        Assert.That(Get<bool>(popup, "isHandleConnected"), Is.True);
        progress.ClearAll();
        popup.InitializePuzzle(CreateController("attic_winder", PuzzleState.Available));
        Assert.That(Get<bool>(popup, "isHandleConnected"), Is.False);
        Assert.That(Get<int>(popup, "currentSide"), Is.Zero);
    }

    [TestCase("piece")]
    [TestCase("slot")]
    [TestCase("screw")]
    [TestCase("cut")]
    [TestCase("seam")]
    [TestCase("target")]
    public void InvalidPuzzleTargetIdsAreRejected(string kind)
    {
        GameSaveData data = SaveSystemTests.CreateData();
        GameSaveData.PuzzleProgress puzzle = new GameSaveData.PuzzleProgress{progressKey = kind == "cut" || kind == "seam" ? "attic_repair" : "attic_ladder"};
        data.puzzles.Add(puzzle);
        if (kind == "piece" || kind == "slot")
        {
            PuzzlePopupBase prefab = catalog.GetPuzzle("attic_ladder").PopupPrefab;
            string piece = prefab.GetComponentsInChildren<PlacementPuzzlePiece>(true)[0].PlacementId;
            string slot = prefab.GetComponentsInChildren<PlacementPuzzleSlot>(true)[0].AcceptedPlacementId;
            puzzle.placements.Add(new GameSaveData.Placement{pieceId = kind == "piece" ? "missing_piece" : piece, slotId = kind == "slot" ? "missing_slot" : slot});
        }

        if (kind == "screw")
        {
            puzzle.screws.Add("missing_screw");
        }

        if (kind == "cut")
        {
            puzzle.cuts.Add("missing_cut");
        }

        if (kind == "seam")
        {
            puzzle.seams.Add("missing_seam");
            puzzle.cuts.Add(catalog.GetPuzzle("attic_repair").PopupPrefab.GetComponentsInChildren<RepairCutTarget>(true)[0].ProgressId);
        }

        if (kind == "target")
        {
            puzzle.completedTargets.Add("missing_target");
        }

        Assert.Throws<InvalidOperationException>(() => SaveDataValidator.Validate(data, catalog));
    }

    [TestCase(false)]
    [TestCase(true)]
    public void VersionOneMigration_RecoversOnlyTheConsumedDoorknob(bool stillOwned)
    {
        GameSaveData data = SaveSystemTests.CreateData();
        data.schemaVersion = 1;
        data.acquiredItems.Add("attic_doorknob");
        if (stillOwned)
        {
            data.inventory.Add(new GameSaveData.InventoryItem{itemId = "attic_doorknob", quantity = 1});
        }

        data.puzzles.Add(new GameSaveData.PuzzleProgress{progressKey = "attic_door", state = PuzzleState.Available, completedTargets = null});
        SaveDataMigration.Upgrade(data);
        SaveDataMigration.Upgrade(data);
        SaveDataValidator.Validate(data, catalog);
        Assert.That(data.schemaVersion, Is.EqualTo(GameSaveData.CurrentVersion));
        Assert.That(data.puzzles[0].placements.Count, Is.EqualTo(stillOwned ? 0 : 1));
        Assert.That(data.puzzles[0].completedTargets, Is.Not.Null);
    }

    private GameSaveData Snapshot()
    {
        GameSaveData data = SaveSystemTests.CreateData();
        data.inventory = inventory.CaptureState();
        data.puzzles = progress.CaptureState();
        GameSaveData copied = JsonUtility.FromJson<GameSaveData>(JsonUtility.ToJson(data));
        SaveDataValidator.Validate(copied, catalog);
        return copied;
    }

    private PuzzleController CreateController(string puzzleId, PuzzleState state)
    {
        GameObject child = new GameObject(puzzleId);
        child.transform.SetParent(root.transform);
        PuzzleController controller = child.AddComponent<PuzzleController>();
        Set(controller, "definition", catalog.GetPuzzle(puzzleId));
        Set(controller, "state", state);
        progress.SetState(puzzleId, state);
        return controller;
    }

    private T CreatePopup<T>(PuzzleController controller)
        where T : PuzzlePopupBase
    {
        T popup = Object.Instantiate(controller.Definition.PopupPrefab, root.transform) as T;
        Assert.That(popup, Is.Not.Null);
        foreach (DoorKnobPoint point in popup.GetComponentsInChildren<DoorKnobPoint>(true))
        {
            Invoke(point, "Awake");
        }

        foreach (PuzzleItemPickup pickup in popup.GetComponentsInChildren<PuzzleItemPickup>(true))
        {
            Invoke(pickup, "Awake");
        }

        Invoke(popup, "Awake");
        popup.InitializePuzzle(controller);
        return popup;
    }

    private static object Invoke(object target, string method, params object[] arguments)
    {
        return target.GetType().GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance).Invoke(target, arguments);
    }

    private static void Set(object target, string field, object value)
    {
        target.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(target, value);
    }

    private static T Get<T>(object target, string field)
    {
        return (T)target.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(target);
    }
}
