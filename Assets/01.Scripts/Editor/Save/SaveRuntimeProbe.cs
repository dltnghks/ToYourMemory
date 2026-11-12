using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

// A live-Editor integration probe. Its storage is isolated from the player's actual save files.
public static class SaveRuntimeProbe
{
    private static string directory;
    private static Task<SaveResult> operation;
    private static GameSaveData expected;
    private static int acquiredEvents;
    private static int dialogueEvents;
    private static bool subscribed;
    public static void Prepare(string testDirectory, bool resumeExistingFile = false)
    {
        if (!Application.isPlaying)
        {
            throw new InvalidOperationException("Run the save probe in Play Mode.");
        }

        string allowed = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(Application.dataPath), "Temp")) + Path.DirectorySeparatorChar;
        directory = Path.GetFullPath(testDirectory);
        if (!directory.StartsWith(allowed, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Use an isolated project Temp directory.");
        }

        SaveManager manager = GameServices.Save;
        typeof(SaveManager).GetField("storage", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(manager, new SaveFileStorage(directory));
        SerializedObject settings = new SerializedObject(manager);
        settings.FindProperty("autoSave").boolValue = false;
        settings.ApplyModifiedPropertiesWithoutUndo();
        GameServices.Dialogue.Stop();
        GameServices.UI.CloseAllPopups();
        GameServices.Manager.SetState(GameState.Playing);
        if (resumeExistingFile)
        {
            expected = JsonUtility.FromJson<GameSaveData>(new SaveFileStorage(directory).Read(SaveManager.ManualSlot));
            return;
        }

        expected = null;
        operation = null;

        SaveAssetCatalog catalog = SaveAssetCatalog.GetDefault();
        GameServices.Inventory.RestoreState(new List<GameSaveData.InventoryItem>{new GameSaveData.InventoryItem{itemId = "attic_driver", quantity = 1}, new GameSaveData.InventoryItem{itemId = "attic_repaired_suit", quantity = 1, payloadType = "repaired_suit.v1", fabrics = new List<GameSaveData.Fabric>{new GameSaveData.Fabric{garmentId = "Cardigan", fabric = FabricType.Striped}, new GameSaveData.Fabric{garmentId = "Necktie", fabric = FabricType.Dot}, new GameSaveData.Fabric{garmentId = "Pants", fabric = FabricType.Check}}}}, catalog);
        GameServices.PuzzleProgress.SetState("attic_curtains", PuzzleState.Rewarded);
        GameServices.PuzzleProgress.SetState("attic_ladder", PuzzleState.Rewarded);
        GameServices.PuzzleProgress.SavePlacement("attic_ladder_world", "ladder", "installed");
        GameSaveData progress = SaveSystemTests.CreateData();
        GameServices.FlowProgress.CaptureState(progress);
        progress.acquiredItems.Add("attic_duster");
        progress.acquiredItems.Add("attic_doorknob");
        GameServices.FlowProgress.RestoreState(progress, catalog);
        FlowDefinition flow = GameServices.Flow.Definition;
        FlowFlagKey gift = AssetDatabase.LoadAssetAtPath<FlowFlagKey>("Assets/08.ScriptableObjects/Core/Flow/Keys/Ch01_RepairedSuitAcceptedFlag.asset");
        GameServices.FlowProgress.SetFlag(flow, gift, true);
        ChapterSceneBindings bindings = ChapterSceneBindings.FindIn(SceneManager.GetActiveScene());
        foreach (SaveableWorldTransform target in bindings.MovableObjects)
        {
            if (target.name != "Box01")
            {
                continue;
            }

            Rigidbody body = target.GetComponent<Rigidbody>();
            body.position += Vector3.right * 0.05f;
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.Sleep();
        }

        Subscribe();
    }

    public static void BeginSave()
    {
        operation = GameServices.Save.TrySaveAsync(SaveManager.ManualSlot);
    }

    public static void SeedPuzzleCheckpoints()
    {
        SaveAssetCatalog catalog = SaveAssetCatalog.GetDefault();
        DoorPuzzlePopup door = (DoorPuzzlePopup)catalog.GetPuzzle("attic_door").PopupPrefab;
        HeightChartPuzzlePopup height = (HeightChartPuzzlePopup)catalog.GetPuzzle("attic_heightchart").PopupPrefab;
        MirrorCleaningPuzzlePopup mirror = (MirrorCleaningPuzzlePopup)catalog.GetPuzzle("attic_mirror_cleaning").PopupPrefab;
        PuzzleProgressManager progress = GameServices.PuzzleProgress;
        progress.SavePlacement("attic_door", DoorPuzzlePopup.DoorknobPlacementId, DoorPuzzlePopup.DoorknobSlotId);
        progress.SaveScrewProgress("attic_door", door.GetComponentsInChildren<DoorKnobPoint>(true)[0].ProgressId);
        progress.SaveTargetProgress("attic_heightchart", height.GetComponentsInChildren<HeightChartDustTarget>(true)[0].ProgressId);
        progress.SaveTargetProgress("attic_mirror_cleaning", mirror.GetComponentsInChildren<MirrorStainTarget>(true)[0].ProgressId);
        foreach (PuzzleController controller in UnityEngine.Object.FindObjectsByType<PuzzleController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (controller.PuzzleId == "attic_door" || controller.PuzzleId == "attic_heightchart" || controller.PuzzleId == "attic_mirror_cleaning")
            {
                controller.SetAvailable();
            }
        }
    }

    public static object VerifyPuzzleCheckpoints(bool expectCleared = false)
    {
        DoorPuzzlePopup door = null;
        HeightChartPuzzlePopup height = null;
        MirrorCleaningPuzzlePopup mirror = null;
        foreach (PuzzleController controller in UnityEngine.Object.FindObjectsByType<PuzzleController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (controller.PuzzleId != "attic_door" && controller.PuzzleId != "attic_heightchart" && controller.PuzzleId != "attic_mirror_cleaning") { continue; }
            PuzzlePopupBase popup = GameServices.UI.GetPopup(controller.Definition.PopupPrefab);
            popup.InitializePuzzle(controller);
            if (popup is DoorPuzzlePopup doorPopup) { door = doorPopup; }
            if (popup is HeightChartPuzzlePopup heightPopup) { height = heightPopup; }
            if (popup is MirrorCleaningPuzzlePopup mirrorPopup) { mirror = mirrorPopup; }
        }
        DoorKnobPoint[] points = door.GetComponentsInChildren<DoorKnobPoint>(true);
        HeightChartDustTarget[] dust = height.GetComponentsInChildren<HeightChartDustTarget>(true);
        MirrorStainTarget[] stains = mirror.GetComponentsInChildren<MirrorStainTarget>(true);
        bool installed = door.HasDoorknob;
        bool firstScrew = points[0].IsRepaired;
        bool secondScrew = points[1].IsRepaired;
        bool firstDustVisible = dust[0].gameObject.activeSelf;
        bool secondDustVisible = dust[1].gameObject.activeSelf;
        bool firstStainVisible = stains[0].gameObject.activeSelf;
        bool secondStainVisible = stains[1].gameObject.activeSelf;
        bool pass = installed == !expectCleared && firstScrew == !expectCleared && !secondScrew &&
            firstDustVisible == expectCleared && secondDustVisible && firstStainVisible == expectCleared && secondStainVisible;
        return new { installed, firstScrew, secondScrew, firstDustVisible, secondDustVisible, firstStainVisible, secondStainVisible, pass };
    }

    public static void BeginLoad(bool mutate = true)
    {
        expected = expected ?? JsonUtility.FromJson<GameSaveData>(new SaveFileStorage(directory).Read(SaveManager.ManualSlot));
        if (mutate)
        {
            GameServices.Inventory.Clear();
            GameServices.FlowProgress.ClearAll();
            GameServices.PuzzleProgress.ClearAll();
            GameServices.Album.Clear();
        }

        Subscribe();
        acquiredEvents = 0;
        dialogueEvents = 0;
        operation = GameServices.Save.TryLoadAsync(SaveManager.ManualSlot);
    }

    public static object Status()
    {
        ChapterSceneBindings bindings = ChapterSceneBindings.FindIn(SceneManager.GetActiveScene());
        return new
        {
        done = operation != null && operation.IsCompleted, success = operation != null && operation.IsCompleted && operation.Result.Success, message = operation != null && operation.IsCompleted ? operation.Result.Message : null, state = GameServices.Manager.CurrentState.ToString(), canCapture = GameServices.Save.CanCaptureNow, ready = bindings != null && bindings.IsReady, error = bindings != null ? bindings.RestoreError : null, dialogue = GameServices.Dialogue.IsPlaying, popup = GameServices.UI.HasOpenPopup
        }

        ;
    }

    public static object Verify()
    {
        if (operation == null || !operation.IsCompleted || !operation.Result.Success)
        {
            throw new InvalidOperationException("The save/load operation has not succeeded.");
        }

        expected = expected ?? JsonUtility.FromJson<GameSaveData>(new SaveFileStorage(directory).Read(SaveManager.ManualSlot));
        SaveAssetCatalog catalog = SaveAssetCatalog.GetDefault();
        ChapterSceneBindings bindings = ChapterSceneBindings.FindIn(SceneManager.GetActiveScene());
        float largestObjectError = 0f;
        foreach (SaveableWorldTransform target in bindings.MovableObjects)
        {
            GameSaveData.WorldPose current = target.CaptureState();
            foreach (GameSaveData.WorldPose saved in expected.worlds[0].objects)
            {
                if (saved.objectId == current.objectId)
                {
                    largestObjectError = Mathf.Max(largestObjectError, Vector3.Distance(saved.localPosition, current.localPosition));
                }
            }
        }

        bool suitData = GameServices.Inventory.TryGetItemData(catalog.GetItem("attic_repaired_suit"), out RepairedSuitFabricData suit) && suit.Matches(FabricType.Striped, FabricType.Dot, FabricType.Check);
        float playerError = Vector3.Distance(bindings.Player.transform.position, expected.player.position);
        bool curtain = GameServices.PuzzleProgress.TryGetState("attic_curtains", out PuzzleState state) && state == PuzzleState.Rewarded;
        bool installed = GameServices.PuzzleProgress.TryGetPlacement("attic_ladder_world", "ladder", out string slot) && slot == "installed";
        bool history = GameServices.FlowProgress.WasItemAcquired(catalog.GetItem("attic_duster")) && !GameServices.Inventory.HasItem(catalog.GetItem("attic_duster"));
        bool order = GameServices.Inventory.Items.Count == 2 && GameServices.Inventory.Items[0].Item.ItemId == "attic_driver";
        return new
        {
        suitData, curtain, installed, history, order, playerError, largestObjectError, acquiredEvents, dialogueEvents, pass = suitData && curtain && installed && history && order && playerError < 0.1f && largestObjectError < 0.1f && acquiredEvents == 0 && dialogueEvents == 0
        }

        ;
    }

    public static void OpenTitle()
    {
        GameServices.SceneFlow.LoadTitle();
    }

    public static void ClickTitleLoad()
    {
        UITitleScene title = UnityEngine.Object.FindAnyObjectByType<UITitleScene>();
        UnityEngine.UI.Button button = (UnityEngine.UI.Button)typeof(UITitleScene).GetField("loadButton", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(title);
        if (!button.interactable)
        {
            throw new InvalidOperationException("The title Load button is disabled.");
        }

        Subscribe();
        acquiredEvents = 0;
        dialogueEvents = 0;
        button.onClick.Invoke();
    }

    private static void Subscribe()
    {
        if (subscribed)
        {
            return;
        }

        EventBus.Subscribe<ItemAcquiredEvent>(HandleAcquired);
        EventBus.Subscribe<DialogueStartedEvent>(HandleDialogue);
        subscribed = true;
    }

    private static void HandleAcquired(ItemAcquiredEvent data) => acquiredEvents++;
    private static void HandleDialogue(DialogueStartedEvent data) => dialogueEvents++;
}
