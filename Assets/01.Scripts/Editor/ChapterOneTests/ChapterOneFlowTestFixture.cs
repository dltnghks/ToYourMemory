using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public sealed class ChapterOneFlowTestFixture : IDisposable
{
    public const string ScenePath = "Assets/00.Scenes/Chap_01.unity";
    public const string MapPath = "Assets/04.Prefabs/Chapter01/CH1Map.prefab";
    public const string FlowPath = "Assets/08.ScriptableObjects/Core/Flow/Chapter1FlowDefinition.asset";
    public const string DatabasePath = "Assets/Resources/Data/Dialogue/DialogueDatabase.asset";

    private readonly GlobalStateScope globalState = new GlobalStateScope();
    private readonly List<Object> ownedAssets = new List<Object>();
    private readonly List<MonoBehaviour> listeners = new List<MonoBehaviour>();
    private readonly Dictionary<string, PuzzleController> puzzles = new Dictionary<string, PuzzleController>();
    private readonly Dictionary<string, PuzzleInteractable> interactions = new Dictionary<string, PuzzleInteractable>();
    private readonly List<string> startedDialogues = new List<string>();
    private readonly List<string> blockedMessages = new List<string>();
    private Scene scene;
    private Scene previousActiveScene;
    private bool ownsScene;
    private GameObject root;
    private GameObject actor;
    private BoxCollider ladderSupport;
    private BoxCollider lowerRungSupport;
    private BoxCollider floorSupport;
    private BoxCollider otherSupport;
    private PlayerInput inputGuard;
    private bool disposed;

    public InventoryManager Inventory { get; private set; }
    public PuzzleProgressManager PuzzleProgress { get; private set; }
    public FlowProgressManager FlowProgress { get; private set; }
    public AlbumCollection Album { get; private set; }
    public SceneFlowManager SceneFlow { get; private set; }
    public DialogueManager Dialogue { get; private set; }
    public DialogueDatabase Database { get; private set; }
    public FlowSystem Flow { get; private set; }
    public ChapterOneDialogueFlow ChapterFlow { get; private set; }
    public ChapterOneTestFlowExtension Tutorial { get; private set; }
    public GameObject Sebastian { get; private set; }
    public GameObject SebastianCasualAttire { get; private set; }
    public GameObject SebastianFormalAttire { get; private set; }
    public ItemDefinition InspectedSuit { get; private set; }
    public ItemDefinition Doorknob { get; private set; }
    public ChapterOneLadderPlacement LadderPlacement { get; private set; }
    public IReadOnlyList<string> StartedDialogues => startedDialogues;
    public IReadOnlyList<string> BlockedMessages => blockedMessages;
    public int ChapterCompletedCount { get; private set; }

    public ChapterOneFlowTestFixture()
    {
        string setupStep = "temporary scene";
        try
        {
            Assert.That(EditorApplication.isPlaying, Is.False, "Run CH1 progression tests in Edit Mode.");
            previousActiveScene = SceneManager.GetActiveScene();
            // The Edit Mode runner already provides an untitled scene. Unity cannot create
            // another additive scene while it exists, so use that temporary scene when present.
            scene = Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt)
                .FirstOrDefault(candidate => candidate.isLoaded && string.IsNullOrEmpty(candidate.path));
            if (!scene.IsValid())
            {
                scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                ownsScene = true;
            }

            SceneManager.SetActiveScene(scene);
            root = new GameObject("CH1.ProgressionTests");
            SceneManager.MoveGameObjectToScene(root, scene);
            actor = CreateChild("TestPlayer");
            Sebastian = CreateChild("Sebastian");
            SebastianCasualAttire = CreateChild("CH01_NPC_Sebastian_Casual_Attire");
            SebastianCasualAttire.transform.SetParent(Sebastian.transform);
            SebastianFormalAttire = CreateChild("CH01_NPC_Sebastian_Formal_Attire");
            SebastianFormalAttire.transform.SetParent(Sebastian.transform);
            SebastianFormalAttire.SetActive(false);

            setupStep = "services";
            Inventory = root.AddComponent<InventoryManager>();
            PuzzleProgress = root.AddComponent<PuzzleProgressManager>();
            FlowProgress = root.AddComponent<FlowProgressManager>();
            Album = root.AddComponent<AlbumCollection>();
            SceneFlow = root.AddComponent<SceneFlowManager>();
            Dialogue = root.AddComponent<DialogueManager>();
            ChapterFlow = root.AddComponent<ChapterOneDialogueFlow>();
            Tutorial = root.AddComponent<ChapterOneTestFlowExtension>();
            Tutorial.ChapterFlow = ChapterFlow;
            Flow = root.AddComponent<FlowSystem>();

            GlobalStateScope.SetService("inventory", Inventory);
            GlobalStateScope.SetService("puzzleProgress", PuzzleProgress);
            GlobalStateScope.SetService("flowProgress", FlowProgress);
            GlobalStateScope.SetService("album", Album);
            GlobalStateScope.SetService("sceneFlow", SceneFlow);
            GlobalStateScope.SetService("dialogue", Dialogue);
            GlobalStateScope.SetService("flow", Flow);

            setupStep = "dialogue presentation";
            Database = LoadAsset<DialogueDatabase>(DatabasePath);
            Dialogue.SetDatabase(Database);
            GameObject presenterObject = CreateChild("DialoguePresenter", typeof(RectTransform));
            FixedDialoguePresenter presenter = presenterObject.AddComponent<FixedDialoguePresenter>();
            presenterObject.SetActive(false);
            Dialogue.SetPresenter(presenter);

            setupStep = "input and event isolation";
            // Keep dialogue tests from switching the action map on a PlayerInput in the user's open scene.
            GameObject inputObject = CreateChild("DialogueInputGuard");
            inputObject.SetActive(false);
            inputGuard = inputObject.AddComponent<PlayerInput>();
            PrimeInputGuard();
            EventBus.Subscribe<DialogueEndedEvent>(HandleDialogueEnded);
            EventBus.Subscribe<DialogueStartedEvent>(HandleDialogueStarted);
            EventBus.Subscribe<ChapterCompletedEvent>(HandleChapterCompleted);
            EventBus.Subscribe<InteractionBlockedEvent>(HandleInteractionBlocked);

            setupStep = "map and flow configuration";
            BuildFlowAndMap();
            setupStep = "event listeners";
            ActivateListener(FlowProgress);
            ActivateListener(Dialogue);
            PrimeInputGuard();
            ActivateListener(ChapterFlow);
            ActivateListener(Flow);
            ActivateListener(root.AddComponent<DialogueItemRewardReceiver>());
            foreach (DialogueEventDefinition effect in Database.Events.Where(e => e != null && e.EventType == DialogueEventType.ShowTutorial))
            {
                DialogueEffectBinding binding = CreateChild(effect.EventId).AddComponent<DialogueEffectBinding>();
                binding.Configure(effect, new MonoBehaviour[] { Tutorial });
                ActivateListener(binding);
            }
        }
        catch (Exception exception)
        {
            Dispose();
            throw new InvalidOperationException("CH1 fixture setup failed at " + setupStep + ".", exception);
        }
    }

    public void StartChapter()
    {
        InvokeLifecycle(ChapterFlow, "Start");
        InvokeLifecycle(Flow, "Start");
    }

    public FlowRule Rule(string ruleId)
    {
        FlowRule rule = Flow.Definition.Rules.SingleOrDefault(r => r.RuleId == ruleId);
        Assert.That(rule, Is.Not.Null, "Missing CH1 rule: " + ruleId);
        return rule;
    }

    public PuzzleController Puzzle(string puzzleId)
    {
        Assert.That(puzzles.ContainsKey(puzzleId), Is.True, "Missing map controller: " + puzzleId);
        return puzzles[puzzleId];
    }

    public void ClickPuzzle(string puzzleId)
    {
        interactions[puzzleId].PointerInteract(actor);
    }

    public PuzzleInteractable Interaction(string puzzleId) => interactions[puzzleId];

    public bool CanClickPuzzle(string puzzleId)
    {
        return interactions[puzzleId].CanPointerInteract(actor);
    }

    public void PlaceLadder()
    {
        SeedPuzzleState("attic_ladder", PuzzleState.Rewarded);
        ItemDefinition ladderItem = ReadReference(LadderPlacement, "ladderItem") as ItemDefinition;
        Inventory.AddItem(ladderItem);
        actor.transform.position = interactions["attic_door"].transform.position;
        InventoryItemUseRequest request = new InventoryItemUseRequest(Inventory, ladderItem);
        EventBus.Publish(request);
        Assert.That(request.Handled, Is.True, "The rewarded ladder must be usable at the door.");
        Assert.That(LadderPlacement.IsPlaced, Is.True);
        Assert.That(Inventory.GetQuantity(ladderItem), Is.Zero, "The installed ladder must leave the inventory.");
    }

    public void StandOnLadder()
    {
        Assert.That(LadderPlacement.IsPlaced, Is.True);
        StandOnSupport(ladderSupport);
    }

    public void StandOnFloor()
    {
        StandOnSupport(floorSupport);
    }

    public void StandOnLowerRung()
    {
        StandOnSupport(lowerRungSupport);
    }

    public void StandOnOtherSupport()
    {
        StandOnSupport(otherSupport);
    }

    public void JumpFromSupport()
    {
        CharacterController controller = actor.GetComponent<CharacterController>();
        Assert.That(controller, Is.Not.Null);
        controller.Move(Vector3.up * 0.3f);
        Physics.SyncTransforms();
        Assert.That(controller.isGrounded, Is.False);
    }

    private void StandOnSupport(BoxCollider support)
    {
        Assert.That(support.gameObject.activeInHierarchy, Is.True);
        CharacterController controller = actor.GetComponent<CharacterController>();
        if (controller == null)
        {
            controller = actor.AddComponent<CharacterController>();
            controller.radius = 0.2f;
            controller.height = 1.8f;
            controller.center = new Vector3(0f, 0.9f, 0f);
            controller.skinWidth = 0.02f;
        }

        controller.enabled = false;
        Bounds bounds = support.bounds;
        actor.transform.position = new Vector3(bounds.center.x, bounds.max.y + 0.1f, bounds.center.z);
        controller.enabled = true;
        Physics.SyncTransforms();
        controller.Move(Vector3.down * 0.2f);
        Physics.SyncTransforms();
        Assert.That(controller.isGrounded, Is.True, "The test player must land on the synthetic support.");
    }

    public void CompletePuzzle(string puzzleId)
    {
        PuzzleController puzzle = Puzzle(puzzleId);
        ClickPuzzle(puzzleId);
        Assert.That(puzzle.IsPuzzleOpen, Is.True,
            puzzleId + " cannot be opened. State=" + puzzle.State + ", dialogue=" + (Dialogue.CurrentGroup != null ? Dialogue.CurrentGroup.GroupId : "none"));
        Assert.That(puzzle.State, Is.EqualTo(PuzzleState.InProgress), puzzleId);
        Assert.That(puzzle.SolvePuzzle(), Is.True, puzzleId);
        if (puzzle.State == PuzzleState.Solved)
        {
            if (PuzzleRewardGrantor.HasRewards(puzzle.Definition))
            {
                Assert.That(puzzle.ClaimReward(), Is.True, puzzleId + " reward pickup");
            }
            else
            {
                PuzzleItemPickup pickup = puzzle.Definition.PopupPrefab.GetComponentsInChildren<PuzzleItemPickup>(true).Single();
                SerializedObject settings = new SerializedObject(pickup);
                ItemDefinition item = settings.FindProperty("item").objectReferenceValue as ItemDefinition;
                Assert.That(Inventory.AddItem(item, settings.FindProperty("quantity").intValue), Is.True, puzzleId + " item pickup");
                Assert.That(puzzle.CompletePuzzle(), Is.True, puzzleId);
            }
        }
        Assert.That(puzzle.State == PuzzleState.Completed || puzzle.State == PuzzleState.Rewarded, Is.True, puzzleId);
        puzzle.ClosePuzzle();
    }

    public void ClickSebastian()
    {
        ChapterOneSebastianInteractable interactable = Sebastian.GetComponent<ChapterOneSebastianInteractable>();
        Assert.That(interactable, Is.Not.Null);
        Assert.That(interactable.CanPointerInteract(actor), Is.True, "Sebastian must be visible and ready to interact.");
        interactable.PointerInteract(actor);
    }

    public void FinishDialogue(string groupId)
    {
        Assert.That(Dialogue.CurrentGroup, Is.Not.Null, "Expected dialogue: " + groupId);
        Assert.That(Dialogue.CurrentGroup.GroupId, Is.EqualTo(groupId));
        DialogueGroupAsset group = Dialogue.CurrentGroup;
        int limit = group.Lines.Count * 2 + 4;
        while (Dialogue.CurrentGroup == group && limit-- > 0)
        {
            Dialogue.Advance();
        }

        Assert.That(Dialogue.CurrentGroup, Is.Not.SameAs(group), "Dialogue did not finish: " + groupId);
    }

    public void ConfirmTutorial(string tutorialName)
    {
        Assert.That(Tutorial.PendingTutorial, Is.Not.Null, "Expected tutorial: " + tutorialName);
        Assert.That(Tutorial.PendingTutorial.name, Is.EqualTo(tutorialName));
        Tutorial.ConfirmTutorial();
    }

    public void SeedPuzzleState(string puzzleId, PuzzleState state)
    {
        PuzzleController puzzle = Puzzle(puzzleId);
        SetField(puzzle, "state", state);
        PuzzleProgress.SetState(puzzleId, state);
    }

    public void SeedSuit(bool correct)
    {
        RepairPuzzleDefinition definition = Puzzle("attic_repair").Definition as RepairPuzzleDefinition;
        Assert.That(definition, Is.Not.Null);
        SerializedObject serialized = new SerializedObject(definition);
        FabricType cardigan = (FabricType)serialized.FindProperty("cardiganAnswer").enumValueIndex;
        FabricType necktie = (FabricType)serialized.FindProperty("necktieAnswer").enumValueIndex;
        FabricType pants = (FabricType)serialized.FindProperty("pantsAnswer").enumValueIndex;
        if (!correct)
        {
            cardigan = cardigan == FabricType.Dot ? FabricType.Check : FabricType.Dot;
        }

        RepairedSuitFabricData data = new RepairedSuitFabricData(new Dictionary<string, FabricType>
        {
            { RepairedSuitFabricData.CardiganId, cardigan },
            { RepairedSuitFabricData.NecktieId, necktie },
            { RepairedSuitFabricData.PantsId, pants }
        });
        Inventory.AddItem(InspectedSuit);
        Assert.That(Inventory.SetItemData(InspectedSuit, data), Is.True);
    }

    public void AttachCorrectSuitDataToReward()
    {
        PuzzleController repair = Puzzle("attic_repair");
        ItemDefinition reward = repair.Definition.Rewards.Select(r => r.Item).SingleOrDefault(i => i != null && i.ItemId == "attic_repaired_suit");
        Assert.That(reward, Is.SameAs(InspectedSuit), "Repair reward and Sebastian's inspected item must use the same SO.");
        Assert.That(Inventory.HasItem(reward), Is.True, "Repair completion must grant the suit.");
        SeedSuit(true);
    }

    public static T LoadAsset<T>(string path) where T : Object
    {
        T asset = AssetDatabase.LoadAssetAtPath<T>(path);
        Assert.That(asset, Is.Not.Null, path);
        return asset;
    }

    public static Object ReadReference(Object target, string field)
    {
        SerializedProperty property = new SerializedObject(target).FindProperty(field);
        Assert.That(property, Is.Not.Null, target.name + "." + field);
        return property.objectReferenceValue;
    }

    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;
        try
        {
            EventBus.Unsubscribe<DialogueEndedEvent>(HandleDialogueEnded);
            EventBus.Unsubscribe<DialogueStartedEvent>(HandleDialogueStarted);
            EventBus.Unsubscribe<ChapterCompletedEvent>(HandleChapterCompleted);
            EventBus.Unsubscribe<InteractionBlockedEvent>(HandleInteractionBlocked);
            for (int i = listeners.Count - 1; i >= 0; i--)
            {
                if (listeners[i] != null)
                {
                    InvokeLifecycle(listeners[i], "OnDisable");
                }
            }

            if (root != null)
            {
                Object.DestroyImmediate(root);
            }

            if (scene.IsValid() && scene.isLoaded)
            {
                if (previousActiveScene.IsValid() && previousActiveScene.isLoaded)
                {
                    SceneManager.SetActiveScene(previousActiveScene);
                }

                if (ownsScene)
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }

            foreach (Object asset in ownedAssets)
            {
                Object.DestroyImmediate(asset);
            }
        }
        finally
        {
            globalState.Dispose();
        }
    }

    private void BuildFlowAndMap()
    {
        GameObject map = LoadAsset<GameObject>(MapPath);
        Dictionary<PuzzleDefinition, PuzzleDefinition> definitions = new Dictionary<PuzzleDefinition, PuzzleDefinition>();
        Dictionary<PuzzleController, PuzzleController> controllers = new Dictionary<PuzzleController, PuzzleController>();
        foreach (PuzzleController source in map.GetComponentsInChildren<PuzzleController>(true))
        {
            Assert.That(source.Definition, Is.Not.Null, source.name);
            PuzzleDefinition definition = Object.Instantiate(source.Definition);
            ownedAssets.Add(definition);
            definitions.Add(source.Definition, definition);
            PuzzleController controller = CreateChild(source.name).AddComponent<PuzzleController>();
            SetReference(controller, "definition", definition);
            SetField(controller, "runner", new CompletionInputRunner());
            InvokeLifecycle(controller, "Awake");
            controllers.Add(source, controller);
            puzzles.Add(definition.PuzzleId, controller);
        }

        Dictionary<PuzzleInteractable, PuzzleInteractable> interactables = new Dictionary<PuzzleInteractable, PuzzleInteractable>();
        foreach (PuzzleInteractable source in map.GetComponentsInChildren<PuzzleInteractable>(true))
        {
            PuzzleInteractable local = CreateChild(source.name + ".Interaction").AddComponent<PuzzleInteractable>();
            SetReference(local, "flowObjectDefinition", source.FlowObjectDefinition);
            local.SetPuzzleController(controllers[source.PuzzleController]);
            interactables.Add(source, local);
        }

        foreach (KeyValuePair<PuzzleController, PuzzleController> pair in controllers)
        {
            PuzzleInteractable sourceInteraction = pair.Key.GetComponentInParent<PuzzleInteractable>(true);
            Assert.That(sourceInteraction, Is.Not.Null, pair.Key.name);
            interactions.Add(pair.Value.PuzzleId, interactables[sourceInteraction]);
        }

        FlowDefinition flowDefinition = Object.Instantiate(LoadAsset<FlowDefinition>(FlowPath));
        ownedAssets.Add(flowDefinition);
        SerializedObject serializedFlow = new SerializedObject(flowDefinition);
        SerializedProperty iterator = serializedFlow.GetIterator();
        while (iterator.Next(true))
        {
            if (iterator.propertyType == SerializedPropertyType.ObjectReference &&
                iterator.objectReferenceValue is PuzzleDefinition original && definitions.TryGetValue(original, out PuzzleDefinition local))
            {
                iterator.objectReferenceValue = local;
            }
        }

        serializedFlow.ApplyModifiedPropertiesWithoutUndo();
        SetReference(Flow, "definition", flowDefinition);
        SetReference(Flow, "extensionBehaviour", Tutorial);

        GameObject currentMap = LoadAsset<GameObject>("Assets/04.Prefabs/Chapter01/CH01_Map.prefab");
        ChapterOneLadderPlacement sourcePlacement = currentMap.GetComponentInChildren<ChapterOneLadderPlacement>(true);
        Assert.That(sourcePlacement, Is.Not.Null);
        LadderPlacement = CreateChild("LadderPlacement").AddComponent<ChapterOneLadderPlacement>();
        EditorUtility.CopySerialized(sourcePlacement, LadderPlacement);
        SetReference(LadderPlacement, "ladderPuzzle", puzzles["attic_ladder"]);
        SetReference(LadderPlacement, "brokenParts", CreateChild("LadderDebris"));
        GameObject placedLadder = CreateChild("PlacedLadder");
        placedLadder.transform.position = new Vector3(100f, 1f, 100f);
        ladderSupport = placedLadder.AddComponent<BoxCollider>();
        ladderSupport.size = Vector3.one;
        GameObject lowerRung = new GameObject("LowerRung");
        lowerRung.transform.SetParent(placedLadder.transform, false);
        lowerRung.transform.localPosition = new Vector3(1.5f, -0.5f, 0f);
        lowerRungSupport = lowerRung.AddComponent<BoxCollider>();
        lowerRungSupport.size = new Vector3(1f, 0.2f, 1f);
        GameObject floor = CreateChild("LadderTestFloor");
        floor.transform.position = new Vector3(103f, -0.05f, 100f);
        floorSupport = floor.AddComponent<BoxCollider>();
        floorSupport.size = new Vector3(2f, 0.1f, 2f);
        GameObject other = CreateChild("UnrelatedSupport");
        other.transform.position = new Vector3(106f, 1f, 100f);
        otherSupport = other.AddComponent<BoxCollider>();
        otherSupport.size = Vector3.one;
        SetReference(LadderPlacement, "completeLadder", placedLadder);
        // Flow tests use synthetic geometry; never retain a guard from the prefab asset's scene.
        SetReference(LadderPlacement, "placementGuard", null);
        SetReference(LadderPlacement, "placementAnchor", interactions["attic_door"].transform);
        SetReference(LadderPlacement, "flowDefinition", flowDefinition);
        SetField(LadderPlacement, "playerTransform", actor.transform);
        ActivateListener(LadderPlacement);
        LadderPlacement.RefreshState();

        Scene preview = EditorSceneManager.OpenPreviewScene(ScenePath);
        try
        {
            ChapterOneDialogueFlow source = preview.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<ChapterOneDialogueFlow>(true)).Single();
            EditorUtility.CopySerialized(source, ChapterFlow);
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(preview);
        }

        PuzzleDefinition originalCurtain = ReadReference(ChapterFlow, "curtainPuzzleDefinition") as PuzzleDefinition;
        PuzzleDefinition originalRepair = ReadReference(ChapterFlow, "repairPuzzleDefinition") as PuzzleDefinition;
        SetReference(ChapterFlow, "curtainPuzzleDefinition", definitions[originalCurtain]);
        SetReference(ChapterFlow, "repairPuzzleDefinition", definitions[originalRepair]);
        SetReference(ChapterFlow, "ladderPlacement", LadderPlacement);
        SetReference(ChapterFlow, "sebastian", Sebastian);
        SetReference(ChapterFlow, "sebastianCasualAttire", SebastianCasualAttire);
        SetReference(ChapterFlow, "sebastianFormalAttire", SebastianFormalAttire);
        InspectedSuit = ReadReference(ChapterFlow, "repairedSuitItem") as ItemDefinition;
        Doorknob = ReadReference(ChapterFlow, "doorknobItem") as ItemDefinition;

        foreach (PuzzleSequenceController source in map.GetComponentsInChildren<PuzzleSequenceController>(true))
        {
            PuzzleSequenceController local = CreateChild(source.name + ".Sequence").AddComponent<PuzzleSequenceController>();
            SerializedObject sourceData = new SerializedObject(source);
            SerializedObject localData = new SerializedObject(local);
            SerializedProperty sourcePuzzles = sourceData.FindProperty("puzzles");
            SerializedProperty localPuzzles = localData.FindProperty("puzzles");
            localPuzzles.arraySize = sourcePuzzles.arraySize;
            for (int i = 0; i < sourcePuzzles.arraySize; i++)
            {
                PuzzleController original = sourcePuzzles.GetArrayElementAtIndex(i).objectReferenceValue as PuzzleController;
                localPuzzles.GetArrayElementAtIndex(i).objectReferenceValue = controllers[original];
            }

            PuzzleInteractable originalInteraction = sourceData.FindProperty("puzzleInteractable").objectReferenceValue as PuzzleInteractable;
            localData.FindProperty("puzzleInteractable").objectReferenceValue = interactables[originalInteraction];
            localData.FindProperty("autoOpenNextPuzzle").boolValue = sourceData.FindProperty("autoOpenNextPuzzle").boolValue;
            localData.ApplyModifiedPropertiesWithoutUndo();
            ActivateListener(local);
            InvokeLifecycle(local, "Start");
        }
    }

    private GameObject CreateChild(string name, params Type[] components)
    {
        GameObject child = new GameObject(name, components);
        child.transform.SetParent(root.transform);
        return child;
    }

    private void ActivateListener(MonoBehaviour component)
    {
        InvokeLifecycle(component, "OnDisable");
        InvokeLifecycle(component, "OnEnable");
        listeners.Add(component);
    }

    private void PrimeInputGuard()
    {
        SetField(Dialogue, "dialoguePlayerInput", inputGuard);
    }

    private void HandleDialogueEnded(DialogueEndedEvent eventData)
    {
        PrimeInputGuard();
    }

    private void HandleDialogueStarted(DialogueStartedEvent eventData)
    {
        startedDialogues.Add(eventData.Group.GroupId);
    }

    private void HandleChapterCompleted(ChapterCompletedEvent eventData)
    {
        if (eventData.ChapterId == ChapterId.Attic)
        {
            ChapterCompletedCount++;
        }
    }

    private void HandleInteractionBlocked(InteractionBlockedEvent eventData)
    {
        blockedMessages.Add(eventData.Message);
    }

    private static void SetReference(Object target, string name, Object value)
    {
        SerializedObject serialized = new SerializedObject(target);
        SerializedProperty property = serialized.FindProperty(name);
        Assert.That(property, Is.Not.Null, target.name + "." + name);
        property.objectReferenceValue = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetField(object target, string name, object value)
    {
        FieldInfo field = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.That(field, Is.Not.Null, target.GetType().Name + "." + name);
        field.SetValue(target, value);
    }

    private static void InvokeLifecycle(MonoBehaviour target, string name)
    {
        MethodInfo method = target.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.That(method, Is.Not.Null, target.GetType().Name + "." + name);
        method.Invoke(target, null);
    }

    private sealed class CompletionInputRunner : IPuzzleRunner
    {
        public bool CanOpen(PuzzleContext context) => true;
        public bool Open(PuzzleContext context) => true;
        public void Close(PuzzleContext context)
        {
            context.Controller.NotifyRunnerClosed(this);
        }
    }

    private sealed class GlobalStateScope : IDisposable
    {
        private readonly Dictionary<FieldInfo, object> savedFields = new Dictionary<FieldInfo, object>();
        private readonly Dictionary<Type, Delegate> subscribers;
        private readonly Dictionary<Type, Delegate> savedSubscribers;
        private readonly float timeScale = Time.timeScale;

        public GlobalStateScope()
        {
            foreach (FieldInfo field in typeof(GameServices).GetFields(BindingFlags.Static | BindingFlags.NonPublic))
            {
                savedFields.Add(field, field.GetValue(null));
                field.SetValue(null, null);
            }

            SaveAndClear(typeof(GameManager), "<Instance>k__BackingField");
            SaveAndClear(typeof(DialogueManager), "<Instance>k__BackingField");
            SaveAndClear(typeof(PuzzleController), "activePuzzle");
            FieldInfo subscriberField = typeof(EventBus).GetField("Subscribers", BindingFlags.Static | BindingFlags.NonPublic);
            subscribers = (Dictionary<Type, Delegate>)subscriberField.GetValue(null);
            savedSubscribers = new Dictionary<Type, Delegate>(subscribers);
            subscribers.Clear();
        }

        public static void SetService(string field, Component component)
        {
            typeof(GameServices).GetField(field, BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, component);
        }

        public void Dispose()
        {
            subscribers.Clear();
            foreach (KeyValuePair<Type, Delegate> pair in savedSubscribers)
            {
                subscribers.Add(pair.Key, pair.Value);
            }

            foreach (KeyValuePair<FieldInfo, object> pair in savedFields)
            {
                pair.Key.SetValue(null, pair.Value);
            }

            Time.timeScale = timeScale;
        }

        private void SaveAndClear(Type type, string name)
        {
            FieldInfo field = type.GetField(name, BindingFlags.Static | BindingFlags.NonPublic);
            savedFields.Add(field, field.GetValue(null));
            field.SetValue(null, null);
        }
    }
}
