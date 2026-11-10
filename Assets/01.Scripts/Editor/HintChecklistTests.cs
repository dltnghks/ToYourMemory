using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using DG.Tweening;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;

public sealed class HintChecklistTests
{
    private const string DefinitionPath = "Assets/08.ScriptableObjects/UI/Hint/Chapter1HintChecklist.asset";
    private const string PuzzleFolder = "Assets/08.ScriptableObjects/Core/ChapterContent/Attic/Puzzle/";
    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
    private GameObject root;
    private PuzzleProgressManager puzzles;
    private FlowProgressManager flow;
    private SettingsManager settings;
    private HintChecklistDefinition definition;
    private Dictionary<Type, Delegate> subscribers;
    private Dictionary<Type, Delegate> savedSubscribers;
    private readonly Dictionary<FieldInfo, object> savedServices = new Dictionary<FieldInfo, object>();
    private GameManager previousGameManager;
    private float previousTimeScale;

    [SetUp]
    public void SetUp()
    {
        previousTimeScale = Time.timeScale;
        FieldInfo instance = typeof(GameManager).GetField("<Instance>k__BackingField", BindingFlags.Static | BindingFlags.NonPublic);
        previousGameManager = (GameManager)instance.GetValue(null);
        instance.SetValue(null, null);
        subscribers = (Dictionary<Type, Delegate>)typeof(EventBus)
            .GetField("Subscribers", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
        savedSubscribers = new Dictionary<Type, Delegate>(subscribers);
        subscribers.Clear();
        foreach (FieldInfo field in typeof(GameServices).GetFields(BindingFlags.Static | BindingFlags.NonPublic))
        {
            savedServices.Add(field, field.GetValue(null));
            field.SetValue(null, null);
        }

        root = new GameObject("HintChecklistTests");
        puzzles = root.AddComponent<PuzzleProgressManager>();
        flow = root.AddComponent<FlowProgressManager>();
        SetService("puzzleProgress", puzzles);
        SetService("flowProgress", flow);
        SetService("inventory", root.AddComponent<InventoryManager>());
        SetService("ui", CreateInactiveService<UIManager>());
        SetService("dialogue", CreateInactiveService<DialogueManager>());
        SetService("sceneFlow", CreateInactiveService<SceneFlowManager>());
        SetService("save", CreateInactiveService<SaveManager>());
        settings = CreateInactiveService<SettingsManager>();
        SettingsData defaults = SettingsData.CreateDefault();
        defaults.Game.AutoHint = false;
        typeof(SettingsManager).GetField("currentSettings", PrivateInstance).SetValue(settings, defaults);
        typeof(SettingsManager).GetField("workingSettings", PrivateInstance).SetValue(settings, defaults.Clone());
        typeof(SettingsManager).GetField("initialized", PrivateInstance).SetValue(settings, true);
        SetService("settings", settings);
        Invoke(flow, "OnDisable");
        Invoke(flow, "OnEnable");
        definition = AssetDatabase.LoadAssetAtPath<HintChecklistDefinition>(DefinitionPath);
        Assert.That(definition, Is.Not.Null);
    }

    [TearDown]
    public void TearDown()
    {
        try
        {
            if (root != null)
            {
                foreach (HintChecklist view in root.GetComponentsInChildren<HintChecklist>(true))
                {
                    view.DisposeProgressTracking();
                }
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
        finally
        {
            subscribers.Clear();
            foreach (KeyValuePair<Type, Delegate> pair in savedSubscribers)
            {
                subscribers.Add(pair.Key, pair.Value);
            }
            foreach (KeyValuePair<FieldInfo, object> pair in savedServices)
            {
                pair.Key.SetValue(null, pair.Value);
            }
            savedServices.Clear();
            typeof(GameManager).GetField("<Instance>k__BackingField", BindingFlags.Static | BindingFlags.NonPublic)
                .SetValue(null, previousGameManager);
            Time.timeScale = previousTimeScale;
        }
    }

    [Test]
    public void Pages_AdvanceOnlyWhenEveryEntryIsCompleted_AndRetainFinalPage()
    {
        Assert.That(definition.Pages.Select(page => page.Entries.Count), Is.EqualTo(new[] { 2, 4, 3, 3 }));
        CompletePuzzle("Attic_Curtains");
        AssertPage(0);
        AcquireDuster();
        AssertPage(1);
        FinishDialogue("ch01.room.curtain");
        CompletePuzzle("Attic_HeightChart");
        CompletePuzzle("Attic_Clutter");
        AssertPage(1);
        CompletePuzzle("Attic_Ladder");
        AssertPage(2);
        CompletePuzzle("Attic_MirrorCleaning");
        flow.MarkPuzzleMilestoneCompleted("attic_mirror", MirrorPuzzlePopup.ReflectionMilestoneId);
        AssertPage(2);
        CompletePuzzle("Attic_MusicBox");
        AssertPage(3);
        CompletePuzzle("Attic_Polaroid");
        FinishDialogue("ch01.room.repair_suit");
        Assert.That(definition.Pages[3].IsCompleted(puzzles, flow, null), Is.False);
        CompletePuzzle("Attic_Door");
        AssertPage(3);
        Assert.That(definition.Pages[3].IsCompleted(puzzles, flow, null), Is.True);
    }

    [Test]
    public void ClutterObjective_UsesTheRequestedWordingAndKeepsItsSaveIdentity()
    {
        HintChecklistEntry entry = definition.Pages.SelectMany(page => page.Entries)
            .Single(candidate => candidate.EntryId == "5fb1e851de254fb7bf76b9a806ff74a9");
        Assert.That(entry.Text, Is.EqualTo("마일로의 물건 정리해주기"));
    }

    [Test]
    public void LaterPageCompletedEarly_IsRememberedWithoutSkippingUnfinishedEarlierPages()
    {
        CompletePuzzle("Attic_Polaroid");
        CompletePuzzle("Attic_Door");
        FinishDialogue("ch01.room.repair_suit");
        AssertPage(0);
        Assert.That(definition.Pages[3].IsCompleted(puzzles, flow, null), Is.True);
        FinishFirstTwoPages();
        AssertPage(2);
        CompletePuzzle("Attic_MusicBox");
        CompletePuzzle("Attic_MirrorCleaning");
        flow.MarkPuzzleMilestoneCompleted("attic_mirror", MirrorPuzzlePopup.ReflectionMilestoneId);
        AssertPage(3);
        Assert.That(definition.Pages[3].IsCompleted(puzzles, flow, null), Is.True);
    }

    [Test]
    public void InterruptedOrIncorrectDialogue_DoesNotCompleteTheEntry()
    {
        FinishFirstTwoPages();
        DialogueGroupAsset gift = Dialogue("ch01.room.repair_suit");
        EventBus.Publish(new DialogueEndedEvent(1, gift, DialogueEndReason.Interrupted));
        Assert.That(flow.WasDialogueCompleted(gift), Is.False);
        FinishDialogue("ch01.room.repair_suit_fail");
        Assert.That(definition.Pages[3].Entries[1].IsCompleted(puzzles, flow, null), Is.False);
        EventBus.Publish(new DialogueFinishedEvent(gift));
        Assert.That(definition.Pages[3].Entries[1].IsCompleted(puzzles, flow, null), Is.True);
    }

    [Test]
    public void HiddenChecklist_RefreshesFromRecordedProgress_AndClearsUnusedRows()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/04.Prefabs/UI/InGame/Hint/HintChecklist.prefab");
        HintChecklist view = UnityEngine.Object.Instantiate(prefab, root.transform).GetComponent<HintChecklist>();
        Invoke(view, "OnDisable");
        Invoke(view, "OnEnable");
        view.ConfigureChapter(ChapterId.Attic);
        Assert.That(view.DisplayedPageNumber, Is.EqualTo(1));
        Assert.That(view.GetComponentsInChildren<HintChecklistItem>().Length, Is.EqualTo(2));
        view.gameObject.SetActive(false);
        CompletePuzzle("Attic_Curtains");
        AcquireDuster();
        view.gameObject.SetActive(true);
        Invoke(view, "OnDisable");
        Invoke(view, "OnEnable");
        Assert.That(view.DisplayedPageNumber, Is.EqualTo(1));
        view.SetExpanded(true, false);
        FinishPresentation(view);
        Assert.That(view.DisplayedPageNumber, Is.EqualTo(2));
        Assert.That(view.GetComponentsInChildren<HintChecklistItem>().Length, Is.EqualTo(4));
        FinishFirstTwoPages();
        Invoke(view, "RefreshChecklist");
        FinishPresentation(view);
        Assert.That(view.DisplayedPageNumber, Is.EqualTo(3));
        Assert.That(view.GetComponentsInChildren<HintChecklistItem>().Length, Is.EqualTo(3));
        view.ConfigureChapter(ChapterId.Stairs);
        Assert.That(view.gameObject.activeSelf, Is.False);
    }

    [Test]
    public void AcquiredItemHistory_SurvivesConsumption_AndNewGameClearsAllConditions()
    {
        AcquireDuster();
        Assert.That(definition.Pages[0].Entries[1].IsCompleted(puzzles, flow, null), Is.True);
        FinishFirstTwoPages();
        CompletePuzzle("Attic_MirrorCleaning");
        puzzles.ClearAll();
        flow.ClearAll();
        AssertPage(0);
        Assert.That(definition.Pages.SelectMany(page => page.Entries)
            .Any(entry => entry.IsCompleted(puzzles, flow, null)), Is.False);
    }

    [Test]
    public void RealPuzzleCompletionAndInventoryEvents_WaitUntilTheChecklistIsOpened()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/04.Prefabs/UI/InGame/Hint/HintChecklist.prefab");
        HintChecklist view = UnityEngine.Object.Instantiate(prefab, root.transform).GetComponent<HintChecklist>();
        Invoke(view, "OnDisable");
        Invoke(view, "OnEnable");
        GameObject controllerRoot = new GameObject("CurtainController");
        controllerRoot.transform.SetParent(root.transform);
        PuzzleController controller = controllerRoot.AddComponent<PuzzleController>();
        SerializedObject controllerData = new SerializedObject(controller);
        controllerData.FindProperty("definition").objectReferenceValue = Puzzle("Attic_Curtains");
        controllerData.ApplyModifiedPropertiesWithoutUndo();
        Assert.That(controller.CompletePuzzle(), Is.True);
        HintChecklistItem[] rows = view.GetComponentsInChildren<HintChecklistItem>();
        Assert.That(view.DisplayedPageNumber, Is.EqualTo(1));
        Assert.That(rows[0].transform.Find("Checkmark").gameObject.activeSelf, Is.False);
        Assert.That(rows[1].transform.Find("Checkmark").gameObject.activeSelf, Is.False);
        ItemDefinition duster = AssetDatabase.LoadAssetAtPath<ItemDefinition>(
            "Assets/08.ScriptableObjects/Core/ChapterContent/Attic/Inventory/Attic_Duster.asset");
        GameServices.Inventory.AddItem(duster);
        Assert.That(view.DisplayedPageNumber, Is.EqualTo(1));
        Assert.That(flow.WasChecklistEntryPresented(definition, definition.Pages[0].Entries[0]), Is.False);
        view.SetExpanded(true, false);
        FinishPresentation(view);
        Assert.That(view.DisplayedPageNumber, Is.EqualTo(2));
        Assert.That(view.GetComponentsInChildren<HintChecklistItem>().Length, Is.EqualTo(4));
    }

    [Test]
    public void DuplicateMilestone_IsRecordedOnce()
    {
        int notifications = 0;
        Action<FlowProgressChangedEvent> handler = data => notifications++;
        EventBus.Subscribe(handler);
        flow.MarkPuzzleMilestoneCompleted("attic_mirror_cleaning", MirrorCleaningPuzzlePopup.CleaningMilestoneId);
        flow.MarkPuzzleMilestoneCompleted("attic_mirror_cleaning", MirrorCleaningPuzzlePopup.CleaningMilestoneId);
        Assert.That(notifications, Is.EqualTo(1));
        Assert.That(flow.WasPuzzleMilestoneCompleted("attic_mirror", MirrorPuzzlePopup.ReflectionMilestoneId), Is.False);
        EventBus.Unsubscribe(handler);
    }

    [Test]
    public void Mirror_ControllersCompleteCleaningAndRotationSeparately_AndRestoreCompletedViews()
    {
        GameObject cleaningControllerRoot = new GameObject("CleaningController");
        cleaningControllerRoot.transform.SetParent(root.transform);
        PuzzleController cleaningController = cleaningControllerRoot.AddComponent<PuzzleController>();
        SerializedObject cleaningData = new SerializedObject(cleaningController);
        cleaningData.FindProperty("definition").objectReferenceValue = Puzzle("Attic_MirrorCleaning");
        cleaningData.FindProperty("state").enumValueIndex = (int)PuzzleState.InProgress;
        cleaningData.ApplyModifiedPropertiesWithoutUndo();
        GameObject cleaningRoot = new GameObject("CleaningPopup", typeof(RectTransform));
        cleaningRoot.transform.SetParent(root.transform);
        MirrorCleaningPuzzlePopup cleaning = cleaningRoot.AddComponent<MirrorCleaningPuzzlePopup>();
        ItemDefinition item = AssetDatabase.LoadAssetAtPath<ItemDefinition>(
            "Assets/08.ScriptableObjects/Core/ChapterContent/Attic/Inventory/Attic_Duster.asset");
        MirrorStainTarget[] stains = new MirrorStainTarget[2];
        for (int i = 0; i < stains.Length; i++)
        {
            GameObject stainRoot = new GameObject("Stain" + i);
            stainRoot.transform.SetParent(cleaningRoot.transform);
            stains[i] = stainRoot.AddComponent<MirrorStainTarget>();
            SerializedObject stainData = new SerializedObject(stains[i]);
            stainData.FindProperty("acceptedItem").objectReferenceValue = item;
            stainData.ApplyModifiedPropertiesWithoutUndo();
        }

        SerializedObject cleaningPopupData = new SerializedObject(cleaning);
        SerializedProperty stainArray = cleaningPopupData.FindProperty("stains");
        stainArray.arraySize = stains.Length;
        for (int i = 0; i < stains.Length; i++)
        {
            stainArray.GetArrayElementAtIndex(i).objectReferenceValue = stains[i];
        }
        cleaningPopupData.ApplyModifiedPropertiesWithoutUndo();
        Invoke(cleaning, "Awake");
        cleaning.InitializePuzzle(cleaningController);
        Assert.That(stains[0].UseItem(item), Is.True);
        Assert.That(cleaningController.State, Is.EqualTo(PuzzleState.InProgress));
        Assert.That(stains[1].UseItem(item), Is.True);
        Assert.That(cleaningController.State, Is.EqualTo(PuzzleState.Completed));
        Assert.That(definition.Pages[2].Entries[0].IsCompleted(puzzles, flow, null), Is.True);
        Assert.That(definition.Pages[2].Entries[1].IsCompleted(puzzles, flow, null), Is.False);

        GameObject controllerRoot = new GameObject("RotationController");
        controllerRoot.transform.SetParent(root.transform);
        PuzzleController controller = controllerRoot.AddComponent<PuzzleController>();
        SerializedObject controllerData = new SerializedObject(controller);
        controllerData.FindProperty("definition").objectReferenceValue = Puzzle("Attic_Mirror");
        controllerData.FindProperty("state").enumValueIndex = (int)PuzzleState.InProgress;
        controllerData.ApplyModifiedPropertiesWithoutUndo();
        GameObject popupRoot = new GameObject("MirrorPopup", typeof(RectTransform));
        popupRoot.transform.SetParent(root.transform);
        MirrorPuzzlePopup popup = popupRoot.AddComponent<MirrorPuzzlePopup>();
        popup.InitializePuzzle(controller);
        popup.OnBeginDrag(new PointerEventData(null));
        popup.OnDrag(null);
        popup.OnDrag(new PointerEventData(null) { delta = new Vector2(0f, 10f) });
        Assert.That(definition.Pages[2].Entries[1].IsCompleted(puzzles, flow, null), Is.False);
        int rotationNotifications = 0;
        Action<FlowProgressChangedEvent> rotationHandler = _ => rotationNotifications++;
        EventBus.Subscribe(rotationHandler);
        popup.OnDrag(new PointerEventData(null) { delta = new Vector2(10f, 0f) });
        Assert.That(controller.State, Is.EqualTo(PuzzleState.InProgress));
        Assert.That(flow.WasPuzzleMilestoneCompleted("attic_mirror", MirrorPuzzlePopup.ReflectionMilestoneId), Is.True);
        Assert.That(definition.Pages[2].Entries[1].IsCompleted(puzzles, flow, null), Is.True);
        popup.OnDrag(new PointerEventData(null) { delta = new Vector2(10f, 0f) });
        Assert.That(rotationNotifications, Is.EqualTo(1));
        EventBus.Unsubscribe(rotationHandler);
        popup.OnDrag(new PointerEventData(null) { delta = new Vector2(200f, 0f) });
        Assert.That(flow.WasPuzzleMilestoneCompleted("attic_mirror", MirrorPuzzlePopup.ReflectionMilestoneId), Is.True);
        Assert.That(controller.State, Is.EqualTo(PuzzleState.Completed));
        Assert.That(definition.Pages[2].Entries[1].IsCompleted(puzzles, flow, null), Is.True);
        foreach (MirrorStainTarget stain in stains)
        {
            stain.gameObject.SetActive(true);
        }
        cleaning.InitializePuzzle(cleaningController);
        Assert.That(stains.All(stain => !stain.gameObject.activeSelf), Is.True);
        popup.InitializePuzzle(controller);
        Assert.That(popup.IsRotating, Is.False);
        Assert.That((float)typeof(MirrorPuzzlePopup).GetField("currentYaw", PrivateInstance).GetValue(popup), Is.EqualTo(45f));
    }

    private void FinishFirstTwoPages()
    {
        CompletePuzzle("Attic_Curtains");
        AcquireDuster();
        FinishDialogue("ch01.room.curtain");
        CompletePuzzle("Attic_HeightChart");
        CompletePuzzle("Attic_Clutter");
        CompletePuzzle("Attic_Ladder");
    }

    [Test]
    public void PresentedChecks_PersistWhenTheViewIsRecreated_AndResetWithNewGame()
    {
        HintChecklistEntry entry = definition.Pages[0].Entries[0];
        flow.MarkChecklistEntryPresented(definition, entry);
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/04.Prefabs/UI/InGame/Hint/HintChecklist.prefab");
        HintChecklist view = UnityEngine.Object.Instantiate(prefab, root.transform).GetComponent<HintChecklist>();
        Invoke(view, "OnDisable");
        Invoke(view, "OnEnable");
        Assert.That(view.GetComponentsInChildren<HintChecklistItem>()[0].transform.Find("Checkmark").gameObject.activeSelf, Is.True);
        puzzles.ClearAll();
        flow.ClearAll();
        Assert.That(view.GetComponentsInChildren<HintChecklistItem>()[0].transform.Find("Checkmark").gameObject.activeSelf, Is.False);
        Assert.That(flow.WasChecklistEntryPresented(definition, entry), Is.False);
    }

    [Test]
    public void PresentationPage_RequiresEveryCheckToBeShownInOrder()
    {
        foreach (HintChecklistEntry entry in definition.Pages[1].Entries)
        {
            flow.MarkChecklistEntryPresented(definition, entry);
        }
        Assert.That(definition.GetPresentedPageIndex(flow), Is.EqualTo(0));
        flow.MarkChecklistEntryPresented(definition, definition.Pages[0].Entries[0]);
        Assert.That(definition.GetPresentedPageIndex(flow), Is.EqualTo(0));
        flow.MarkChecklistEntryPresented(definition, definition.Pages[0].Entries[1]);
        Assert.That(definition.GetPresentedPageIndex(flow), Is.EqualTo(2));
    }

    [Test]
    public void ClosingDuringTheAnimation_LeavesUnfinishedChecksPending()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/04.Prefabs/UI/InGame/Hint/HintChecklist.prefab");
        HintChecklist view = UnityEngine.Object.Instantiate(prefab, root.transform).GetComponent<HintChecklist>();
        Invoke(view, "OnDisable");
        Invoke(view, "OnEnable");
        CompletePuzzle("Attic_Curtains");
        AcquireDuster();
        Assert.That(view.DisplayedPageNumber, Is.EqualTo(1));
        if (Application.isPlaying)
        {
            view.SetExpanded(true, false);
            Sequence sequence = (Sequence)typeof(HintChecklist).GetField("completionSequence", PrivateInstance).GetValue(view);
            sequence.Goto(0.1f, false);
            Assert.That(view.DisplayedPageNumber, Is.EqualTo(1));
            Assert.That(flow.WasChecklistEntryPresented(definition, definition.Pages[0].Entries[0]), Is.False);
            view.SetExpanded(false, false);
            Assert.That(view.IsPresentingCompletion, Is.False);
            Assert.That(view.GetComponentsInChildren<HintChecklistItem>()[0].transform.Find("Checkmark").gameObject.activeSelf, Is.False);
        }
        view.SetExpanded(true, false);
        FinishPresentation(view);
        Assert.That(view.DisplayedPageNumber, Is.EqualTo(2));
    }

    [Test]
    public void CompletionWhileOpen_IsPresented_AndFinalPageIsKept()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/04.Prefabs/UI/InGame/Hint/HintChecklist.prefab");
        HintChecklist view = UnityEngine.Object.Instantiate(prefab, root.transform).GetComponent<HintChecklist>();
        Invoke(view, "OnDisable");
        Invoke(view, "OnEnable");
        view.SetExpanded(true, false);
        AcquireDuster();
        FinishPresentation(view);
        Assert.That(flow.WasChecklistEntryPresented(definition, definition.Pages[0].Entries[1]), Is.True);
        Assert.That(view.DisplayedPageNumber, Is.EqualTo(1));
        foreach (HintChecklistPage page in definition.Pages.Take(3))
        {
            foreach (HintChecklistEntry entry in page.Entries)
            {
                flow.MarkChecklistEntryPresented(definition, entry);
            }
        }
        CompletePuzzle("Attic_Polaroid");
        CompletePuzzle("Attic_Door");
        FinishDialogue("ch01.room.repair_suit");
        FinishPresentation(view);
        Assert.That(view.DisplayedPageNumber, Is.EqualTo(4));
        Assert.That(view.GetComponentsInChildren<HintChecklistItem>().All(row => row.transform.Find("Checkmark").gameObject.activeSelf), Is.True);
        view.SetExpanded(false, false);
        view.SetExpanded(true, false);
        Assert.That(view.IsPresentingCompletion, Is.False);
    }

    private static void FinishPresentation(HintChecklist view)
    {
        int remaining = 12;
        while (view.IsPresentingCompletion && remaining-- > 0)
        {
            Sequence sequence = (Sequence)typeof(HintChecklist).GetField("completionSequence", PrivateInstance).GetValue(view);
            sequence.Complete(true);
        }
        Assert.That(view.IsPresentingCompletion, Is.False);
    }

    [Test]
    public void FreshChapter_InitiallyOpensAndStaysOpenUntilTheTabIsClicked()
    {
        settings.Current.Game.AutoHint = true;
        HintChecklist view = CreateChecklist();
        view.ConfigureChapter(ChapterId.Attic);
        FlushPresentationRequests(view);

        Assert.That(view.IsExpanded, Is.True, "The initial checklist must appear without waiting for a completion.");
        Assert.That(view.DisplayedPageNumber, Is.EqualTo(1));
        ExpireAutomaticHold(view);
        Assert.That(view.IsExpanded, Is.True, "The initial opening must not use the completion notification timer.");

        AcquireDuster();
        FinishPresentation(view);
        ExpireAutomaticHold(view);
        Assert.That(flow.WasChecklistEntryPresented(definition, definition.Pages[0].Entries[1]), Is.True);
        Assert.That(view.IsExpanded, Is.True, "Completing a goal must not close the initial opening.");

        UnityEngine.UI.Button tab = (UnityEngine.UI.Button)new SerializedObject(view)
            .FindProperty("toggleButton").objectReferenceValue;
        Assert.That(tab.IsInteractable(), Is.True);
        tab.onClick.Invoke();
        Assert.That(view.IsExpanded, Is.False);
        view.ConfigureChapter(ChapterId.Attic);
        view.gameObject.SetActive(false);
        Invoke(view, "OnDisable");
        view.gameObject.SetActive(true);
        Invoke(view, "OnEnable");
        FlushPresentationRequests(view);
        Assert.That(view.IsExpanded, Is.False, "Closing once must survive a temporary hide and re-enable.");
    }

    [Test]
    public void FreshChapter_DialogueDefersInitialOpenAndTemporaryHideRestoresIt()
    {
        settings.Current.Game.AutoHint = true;
        DialogueManager dialogue = GameServices.Dialogue;
        typeof(DialogueManager).GetField("currentGroup", PrivateInstance).SetValue(dialogue, Dialogue("ch01.room.curtain"));
        HintChecklist view = CreateChecklist();
        view.ConfigureChapter(ChapterId.Attic);
        FlushPresentationRequests(view);
        Assert.That(view.IsExpanded, Is.False);

        AcquireDuster();
        typeof(DialogueManager).GetField("currentGroup", PrivateInstance).SetValue(dialogue, null);
        EventBus.Publish(new DialogueEndedEvent(1, Dialogue("ch01.room.curtain"), DialogueEndReason.Completed));
        FlushPresentationRequests(view);
        FinishPresentation(view);
        ExpireAutomaticHold(view);
        Assert.That(view.IsExpanded, Is.True);
        Assert.That(flow.WasChecklistEntryPresented(definition, definition.Pages[0].Entries[1]), Is.True);

        view.gameObject.SetActive(false);
        Invoke(view, "OnDisable");
        view.gameObject.SetActive(true);
        Invoke(view, "OnEnable");
        FlushPresentationRequests(view);
        Assert.That(view.IsExpanded, Is.True, "A dialogue or popup hiding the menu must preserve initial ownership.");
    }

    [Test]
    public void FreshChapter_AutoHintOffDoesNotQueueTheInitialOpen()
    {
        HintChecklist view = CreateChecklist();
        view.ConfigureChapter(ChapterId.Attic, false);
        Assert.That(view.gameObject.activeSelf, Is.False);

        settings.Current.Game.AutoHint = true;
        view.ConfigureChapter(ChapterId.Attic, true);
        FlushPresentationRequests(view);
        Assert.That(view.gameObject.activeInHierarchy, Is.True);
        Assert.That(view.IsExpanded, Is.False);
    }

    [TestCase(false)]
    [TestCase(true)]
    public void FreshChapter_ExistingCompletionOrPresentedCheckSkipsInitialOpen(bool alreadyPresented)
    {
        settings.Current.Game.AutoHint = true;
        if (alreadyPresented)
        {
            flow.MarkChecklistEntryPresented(definition, definition.Pages[1].Entries[0]);
        }
        else
        {
            AcquireDuster();
        }

        HintChecklist view = CreateChecklist();
        view.ConfigureChapter(ChapterId.Attic);
        FlushPresentationRequests(view);
        Assert.That(view.IsExpanded, Is.False);
    }

    [Test]
    public void FreshChapter_LoadGameAndSessionRestoreDoNotOpenTheChecklist()
    {
        settings.Current.Game.AutoHint = true;
        typeof(SceneFlowManager).GetField("<EntryMode>k__BackingField", PrivateInstance)
            .SetValue(GameServices.SceneFlow, ChapterEntryMode.LoadGame);
        HintChecklist view = CreateChecklist();
        view.ConfigureChapter(ChapterId.Attic);
        FlushPresentationRequests(view);
        Assert.That(view.IsExpanded, Is.False);

        typeof(SceneFlowManager).GetField("<EntryMode>k__BackingField", PrivateInstance)
            .SetValue(GameServices.SceneFlow, ChapterEntryMode.Travel);
        EventBus.Publish(new SessionRestoredEvent());
        view.ConfigureChapter(ChapterId.Attic);
        FlushPresentationRequests(view);
        Assert.That(view.IsExpanded, Is.False, "A restored save must remain collapsed even if its checklist is empty.");
    }

    [Test]
    public void FreshChapter_ActiveSaveRestoreCancelsPendingInitialOpen()
    {
        settings.Current.Game.AutoHint = true;
        typeof(SaveManager).GetField("<IsRestoring>k__BackingField", PrivateInstance).SetValue(GameServices.Save, true);
        HintChecklist view = CreateChecklist();
        view.ConfigureChapter(ChapterId.Attic);
        FlushPresentationRequests(view);
        Assert.That(view.IsExpanded, Is.False);

        typeof(SaveManager).GetField("<IsRestoring>k__BackingField", PrivateInstance).SetValue(GameServices.Save, false);
        EventBus.Publish(new SessionRestoredEvent());
        view.ConfigureChapter(ChapterId.Attic);
        FlushPresentationRequests(view);
        Assert.That(view.IsExpanded, Is.False);
    }

    [Test]
    public void FreshChapter_SessionRestoreCancelsAnAlreadyQueuedInitialOpen()
    {
        settings.Current.Game.AutoHint = true;
        HintChecklist view = CreateChecklist();
        view.ConfigureChapter(ChapterId.Attic);
        typeof(SaveManager).GetField("<IsRestoring>k__BackingField", PrivateInstance).SetValue(GameServices.Save, true);
        FlushPresentationRequests(view);
        Assert.That(view.IsExpanded, Is.False);

        typeof(SaveManager).GetField("<IsRestoring>k__BackingField", PrivateInstance).SetValue(GameServices.Save, false);
        EventBus.Publish(new SessionRestoredEvent());
        view.ConfigureChapter(ChapterId.Attic);
        FlushPresentationRequests(view);
        Assert.That(view.IsExpanded, Is.False, "A pending first opening must not leak into a restored session.");
    }

    [Test]
    public void FreshChapter_TravelDoesNotReopenAfterDismissalButNewGameResetDoes()
    {
        settings.Current.Game.AutoHint = true;
        HintChecklist view = CreateChecklist();
        view.ConfigureChapter(ChapterId.Attic);
        FlushPresentationRequests(view);
        Assert.That(view.IsExpanded, Is.True);
        view.SetExpanded(false, false);

        EventBus.Publish(new ChapterLoadRequestedEvent(ChapterId.Stairs, SceneId.Chapter02Stairs, "Chap_02"));
        view.ConfigureChapter(ChapterId.Stairs);
        view.ConfigureChapter(ChapterId.Attic);
        FlushPresentationRequests(view);
        Assert.That(view.IsExpanded, Is.False, "Visiting the chapter again must not repeat the first opening.");

        puzzles.ClearAll();
        flow.ClearAll();
        view.ConfigureChapter(ChapterId.Attic);
        FlushPresentationRequests(view);
        Assert.That(view.IsExpanded, Is.True, "A new game progress reset must allow the first opening again.");
    }

    [Test]
    public void FreshChapter_NewGameLoadRearmsOpeningAfterOldChapterWasReconfigured()
    {
        settings.Current.Game.AutoHint = true;
        HintChecklist view = CreateChecklist();
        view.ConfigureChapter(ChapterId.Attic);
        FlushPresentationRequests(view);
        Assert.That(view.IsExpanded, Is.True);
        view.SetExpanded(false, false);

        flow.ClearAll();
        view.ConfigureChapter(ChapterId.Attic);
        EventBus.Publish(new ChapterLoadRequestedEvent(
            ChapterId.Attic, SceneId.Chapter01Attic, "Chap_01", ChapterEntryMode.NewGame));
        view.ConfigureChapter(ChapterId.Attic);
        FlushPresentationRequests(view);

        Assert.That(view.IsExpanded, Is.True,
            "Starting a new game from the current chapter must show its fresh checklist.");
    }

    [Test]
    public void FreshChapter_InitialOpeningWaitsForThePopupToClose()
    {
        settings.Current.Game.AutoHint = true;
        UIManager ui = GameServices.UI;
        List<UIPopupBase> popups = (List<UIPopupBase>)typeof(UIManager).GetField("popupStack", PrivateInstance).GetValue(ui);
        popups.Add(null);
        HintChecklist view = CreateChecklist();
        view.ConfigureChapter(ChapterId.Attic);
        FlushPresentationRequests(view);
        Assert.That(view.IsExpanded, Is.False);

        popups.Clear();
        EventBus.Publish(new PopupStackChangedEvent(ui));
        FlushPresentationRequests(view);
        Assert.That(view.IsExpanded, Is.True);
    }

    [Test]
    public void FreshChapter_ActiveSceneChangeDoesNotDiscardThePendingInitialOpen()
    {
        settings.Current.Game.AutoHint = true;
        HintChecklist view = CreateChecklist();
        view.ConfigureChapter(ChapterId.Attic);

        // The presenter may configure the new chapter before the checklist receives
        // the same activeSceneChanged notification.
        UnityEngine.SceneManagement.Scene scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        typeof(HintChecklist).GetMethod("HandleActiveSceneChanged", PrivateInstance)
            .Invoke(view, new object[] { scene, scene });
        FlushPresentationRequests(view);
        Assert.That(view.IsExpanded, Is.True);
    }

    [Test]
    public void FreshChapter_DisablingAndReenablingAutoHintDoesNotReopenThePanel()
    {
        settings.Current.Game.AutoHint = true;
        InGameMenu menu = CreateMenu(out HintChecklist view);
        FlushPresentationRequests(view);
        Assert.That(view.IsExpanded, Is.True);

        settings.Current.Game.AutoHint = false;
        NotifySettingsApplied();
        Assert.That(view.gameObject.activeSelf, Is.False);
        if (!Application.isPlaying)
        {
            // Edit Mode does not invoke this runtime component's disable callback.
            Invoke(view, "OnDisable");
        }
        settings.Current.Game.AutoHint = true;
        NotifySettingsApplied();
        if (!Application.isPlaying)
        {
            Invoke(view, "OnEnable");
        }
        FlushPresentationRequests(view);
        Assert.That(view.gameObject.activeInHierarchy, Is.True);
        Assert.That(view.IsExpanded, Is.False);
    }

    [Test]
    public void AutomaticCompletion_OpensChecksAndClosesWithoutPausingGameplay()
    {
        settings.Current.Game.AutoHint = true;
        HintChecklist view = CreateChecklist();
        AcquireDuster();
        Assert.That(view.IsExpanded, Is.False, "Collect changes until the next frame so simultaneous goals form one batch.");
        FlushPresentationRequests(view);
        Assert.That(view.IsExpanded, Is.True);
        FinishPresentation(view);
        Assert.That(flow.WasChecklistEntryPresented(definition, definition.Pages[0].Entries[1]), Is.True);
        Assert.That(view.IsExpanded, Is.True, "Leave the completed check visible before closing.");
        ExpireAutomaticHold(view);
        Assert.That(view.IsExpanded, Is.False);
        FlushPresentationRequests(view);
        Assert.That(view.IsExpanded, Is.False, "Presented checks must not reopen the panel.");
        Assert.That(Time.timeScale, Is.EqualTo(previousTimeScale));
    }

    [Test]
    public void CompletionInManuallyOpenedPanel_DoesNotAutoCloseIt()
    {
        settings.Current.Game.AutoHint = true;
        HintChecklist view = CreateChecklist();
        view.SetExpanded(true, false);
        AcquireDuster();
        FinishPresentation(view);
        ExpireAutomaticHold(view);
        Assert.That(view.IsExpanded, Is.True);
        Assert.That(flow.WasChecklistEntryPresented(definition, definition.Pages[0].Entries[1]), Is.True);
    }

    [TestCase(GameState.Puzzle)]
    [TestCase(GameState.Cutscene)]
    [TestCase(GameState.Paused)]
    public void CompletionDuringOtherStates_WaitsForPlaying(GameState state)
    {
        settings.Current.Game.AutoHint = true;
        GameManager game = CreateInactiveService<GameManager>();
        typeof(GameManager).GetField("<Instance>k__BackingField", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, game);
        game.SetState(state);
        HintChecklist view = CreateChecklist();
        AcquireDuster();
        FlushPresentationRequests(view);
        Assert.That(view.IsExpanded, Is.False);
        Assert.That(flow.WasChecklistEntryPresented(definition, definition.Pages[0].Entries[1]), Is.False);
        game.SetState(GameState.Playing);
        FlushPresentationRequests(view);
        FinishPresentation(view);
        Assert.That(view.IsExpanded, Is.True);
        Assert.That(game.CurrentState, Is.EqualTo(GameState.Playing));
    }

    [Test]
    public void CompletionWhileParentIsHidden_IsRetainedUntilDialogueEnds()
    {
        settings.Current.Game.AutoHint = true;
        DialogueManager dialogue = CreateInactiveService<DialogueManager>();
        SetService("dialogue", dialogue);
        typeof(DialogueManager).GetField("currentGroup", PrivateInstance).SetValue(dialogue, Dialogue("ch01.room.curtain"));
        HintChecklist view = CreateChecklist();
        view.gameObject.SetActive(false);
        Invoke(view, "OnDisable");
        AcquireDuster();
        view.gameObject.SetActive(true);
        Invoke(view, "OnEnable");
        FlushPresentationRequests(view);
        Assert.That(view.IsExpanded, Is.False);
        typeof(DialogueManager).GetField("currentGroup", PrivateInstance).SetValue(dialogue, null);
        EventBus.Publish(new DialogueEndedEvent(1, Dialogue("ch01.room.curtain"), DialogueEndReason.Completed));
        FlushPresentationRequests(view);
        FinishPresentation(view);
        Assert.That(view.IsExpanded, Is.True);
        Assert.That(flow.WasChecklistEntryPresented(definition, definition.Pages[0].Entries[1]), Is.True);
    }

    [Test]
    public void SeveralGoalsCompletedTogether_AreCheckedInOneOpening()
    {
        settings.Current.Game.AutoHint = true;
        HintChecklist view = CreateChecklist();
        CompletePuzzle("Attic_Curtains");
        AcquireDuster();
        FlushPresentationRequests(view);
        FinishPresentation(view);
        Assert.That(view.DisplayedPageNumber, Is.EqualTo(2));
        Assert.That(definition.Pages[0].Entries.All(entry => flow.WasChecklistEntryPresented(definition, entry)), Is.True);
        Assert.That(view.IsExpanded, Is.True);
        ExpireAutomaticHold(view);
        FlushPresentationRequests(view);
        Assert.That(view.IsExpanded, Is.False);
    }

    [Test]
    public void ManualDismissal_DoesNotImmediatelyReopen()
    {
        settings.Current.Game.AutoHint = true;
        HintChecklist view = CreateChecklist();
        AcquireDuster();
        FlushPresentationRequests(view);
        view.SetExpanded(false, false);
        FlushPresentationRequests(view);
        Assert.That(view.IsExpanded, Is.False);
    }

    [Test]
    public void OpenPopup_DefersChecksUntilItCloses()
    {
        settings.Current.Game.AutoHint = true;
        UIManager ui = CreateInactiveService<UIManager>();
        SetService("ui", ui);
        List<UIPopupBase> popups = (List<UIPopupBase>)typeof(UIManager).GetField("popupStack", PrivateInstance).GetValue(ui);
        popups.Add(null);
        HintChecklist view = CreateChecklist();
        AcquireDuster();
        FlushPresentationRequests(view);
        Assert.That(view.IsExpanded, Is.False);
        Assert.That(flow.WasChecklistEntryPresented(definition, definition.Pages[0].Entries[1]), Is.False);
        popups.Clear();
        EventBus.Publish(new PopupStackChangedEvent(ui));
        FlushPresentationRequests(view);
        FinishPresentation(view);
        Assert.That(view.IsExpanded, Is.True);
        Assert.That(flow.WasChecklistEntryPresented(definition, definition.Pages[0].Entries[1]), Is.True);
    }

    [Test]
    public void ManualPanelHiddenDuringCompletion_ReopensWithoutAutomaticClosing()
    {
        settings.Current.Game.AutoHint = true;
        HintChecklist view = CreateChecklist();
        view.SetExpanded(true, false);
        view.gameObject.SetActive(false);
        Invoke(view, "OnDisable");
        AcquireDuster();
        view.gameObject.SetActive(true);
        Invoke(view, "OnEnable");
        FlushPresentationRequests(view);
        FinishPresentation(view);
        ExpireAutomaticHold(view);
        Assert.That(view.IsExpanded, Is.True);
    }

    [Test]
    public void AutomaticHintsOff_DoesNotQueueAnOldGoalWhenEnabledAgain()
    {
        HintChecklist view = CreateChecklist();
        AcquireDuster();
        FlushPresentationRequests(view);
        Assert.That(view.IsExpanded, Is.False);
        settings.Current.Game.AutoHint = true;
        view.ConfigureChapter(ChapterId.Attic);
        FlushPresentationRequests(view);
        Assert.That(view.IsExpanded, Is.False);
        view.SetExpanded(true, false);
        FinishPresentation(view);
        Assert.That(flow.WasChecklistEntryPresented(definition, definition.Pages[0].Entries[1]), Is.True);
    }

    [Test]
    public void AlreadyCompletedProgressAndSessionRestore_DoNotQueueAutomaticOpening()
    {
        settings.Current.Game.AutoHint = true;
        AcquireDuster();
        HintChecklist view = CreateChecklist();
        FlushPresentationRequests(view);
        Assert.That(view.IsExpanded, Is.False);
        CompletePuzzle("Attic_Curtains");
        EventBus.Publish(new SessionRestoredEvent());
        FlushPresentationRequests(view);
        Assert.That(view.IsExpanded, Is.False);
    }

    [Test]
    public void Reenable_DoesNotDuplicateTracking_AndDestroyUnsubscribes()
    {
        HintChecklist view = CreateChecklist();
        for (int i = 0; i < 3; i++)
        {
            Invoke(view, "OnDisable");
            Invoke(view, "OnEnable");
        }
        Assert.That(subscribers[typeof(FlowProgressChangedEvent)].GetInvocationList().Count(handler => handler.Target == view), Is.EqualTo(1));
        Assert.That(subscribers[typeof(PuzzleStateChangedEvent)].GetInvocationList().Count(handler => handler.Target == view), Is.EqualTo(1));
        if (!Application.isPlaying)
        {
            // Edit Mode does not invoke this runtime component's destruction callback.
            Invoke(view, "OnDestroy");
        }
        UnityEngine.Object.DestroyImmediate(view.gameObject);
        Assert.That(subscribers.Values.SelectMany(handlers => handlers.GetInvocationList()).Any(handler => ReferenceEquals(handler.Target, view)), Is.False);
    }

    private HintChecklist CreateChecklist()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/04.Prefabs/UI/InGame/Hint/HintChecklist.prefab");
        HintChecklist view = UnityEngine.Object.Instantiate(prefab, root.transform).GetComponent<HintChecklist>();
        Invoke(view, "OnDisable");
        Invoke(view, "OnEnable");
        foreach (HintChecklistItem item in view.GetComponentsInChildren<HintChecklistItem>(true))
        {
            typeof(HintChecklistItem).GetField("checkSoundId", PrivateInstance).SetValue(item, SoundId.None);
        }
        return view;
    }

    private static void ExpireAutomaticHold(HintChecklist view)
    {
        FlushPresentationRequests(view);
        Tween close = (Tween)typeof(HintChecklist).GetField("automaticCloseTween", PrivateInstance).GetValue(view);
        close?.Complete(true);
    }

    private static void FlushPresentationRequests(HintChecklist view)
    {
        int remaining = 12;
        Tween refresh;
        while ((refresh = (Tween)typeof(HintChecklist).GetField("presentationRefreshTween", PrivateInstance).GetValue(view)) != null && remaining-- > 0)
        {
            refresh.Complete(true);
        }
        Assert.That(remaining, Is.GreaterThan(0), "Each event batch must finish without recurring refreshes.");
    }

    [Test]
    public void AutoHint_OffHidesTheEntireChecklist_AndOnRestoresItCollapsed()
    {
        settings.Current.Game.AutoHint = true;
        InGameMenu menu = CreateMenu(out HintChecklist view);
        Assert.That(view.gameObject.activeInHierarchy, Is.True);
        view.SetExpanded(true, false);
        settings.Current.Game.AutoHint = false;
        NotifySettingsApplied();
        Assert.That(view.gameObject.activeSelf, Is.False);
        Assert.That(view.GetComponentsInChildren<UnityEngine.UI.Button>(true)
            .All(button => !button.gameObject.activeInHierarchy), Is.True);
        Invoke(view, "OnDisable");
        settings.Current.Game.AutoHint = true;
        NotifySettingsApplied();
        Assert.That(view.gameObject.activeInHierarchy, Is.True);
        Assert.That(view.IsExpanded, Is.False);
    }

    [Test]
    public void AutoHint_PreviewsValues_AndKeepsChecksPendingWhileHidden()
    {
        InGameMenu menu = CreateMenu(out HintChecklist view);
        Assert.That(view.gameObject.activeSelf, Is.False);
        settings.BeginEdit().Game.AutoHint = true;
        AcquireDuster();
        NotifySettingsApplied();
        Assert.That(view.gameObject.activeSelf, Is.False);
        Assert.That(settings.Current.Game.AutoHint, Is.False);
        Assert.That(flow.WasChecklistEntryPresented(definition, definition.Pages[0].Entries[1]), Is.False);
        settings.PreviewSettings();
        Assert.That(settings.Current.Game.AutoHint, Is.False);
        Assert.That(settings.Runtime.Game.AutoHint, Is.True);
        Assert.That(view.gameObject.activeInHierarchy, Is.True);
        Assert.That(view.IsExpanded, Is.False);
        Assert.That(flow.WasChecklistEntryPresented(definition, definition.Pages[0].Entries[1]), Is.False);
        view.SetExpanded(true, false);
        FinishPresentation(view);
        Assert.That(flow.WasChecklistEntryPresented(definition, definition.Pages[0].Entries[1]), Is.True);
    }

    [Test]
    public void AutoHint_OnDoesNotDisplayChecklistInOtherChapters()
    {
        settings.Current.Game.AutoHint = true;
        InGameMenu menu = CreateMenu(out HintChecklist view);
        menu.SetHintChapter(ChapterId.Stairs);
        Assert.That(view.gameObject.activeSelf, Is.False);
        settings.Current.Game.AutoHint = false;
        NotifySettingsApplied();
        settings.Current.Game.AutoHint = true;
        NotifySettingsApplied();
        Assert.That(view.gameObject.activeSelf, Is.False);
        menu.SetHintChapter(ChapterId.Attic);
        Assert.That(view.gameObject.activeInHierarchy, Is.True);
    }

    [Test]
    public void AutoHint_MenuReenableUsesLatestSettings_AndDoesNotDuplicateSubscription()
    {
        settings.Current.Game.AutoHint = true;
        InGameMenu menu = CreateMenu(out HintChecklist view);
        menu.Hide();
        Invoke(menu, "OnDisable");
        Assert.That(typeof(SettingsManager).GetField("SettingsApplied", PrivateInstance).GetValue(settings), Is.Null);
        settings.Current.Game.AutoHint = false;
        menu.Show();
        Invoke(menu, "OnDisable");
        Invoke(menu, "OnEnable");
        Assert.That(view.gameObject.activeSelf, Is.False);
        Action handlers = (Action)typeof(SettingsManager).GetField("SettingsApplied", PrivateInstance).GetValue(settings);
        Assert.That(handlers.GetInvocationList().Length, Is.EqualTo(1));
    }

    private InGameMenu CreateMenu(out HintChecklist view)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/UI/InGame/InGameMenu.prefab");
        InGameMenu menu = UnityEngine.Object.Instantiate(prefab, root.transform).GetComponent<InGameMenu>();
        Invoke(menu, "Awake");
        menu.Show();
        Invoke(menu, "OnDisable");
        Invoke(menu, "OnEnable");
        menu.SetHintChapter(ChapterId.Attic);
        view = menu.GetComponentInChildren<HintChecklist>(true);
        return menu;
    }

    private T CreateInactiveService<T>() where T : Component
    {
        GameObject serviceRoot = new GameObject(typeof(T).Name);
        serviceRoot.transform.SetParent(root.transform);
        serviceRoot.SetActive(false);
        return serviceRoot.AddComponent<T>();
    }

    private void NotifySettingsApplied()
    {
        Action handlers = (Action)typeof(SettingsManager).GetField("SettingsApplied", PrivateInstance).GetValue(settings);
        handlers?.Invoke();
    }

    private void AssertPage(int index)
    {
        Assert.That(definition.GetCurrentPageIndex(puzzles, flow, null), Is.EqualTo(index));
    }

    private void CompletePuzzle(string name)
    {
        puzzles.SetState(Puzzle(name).PuzzleId, PuzzleState.Rewarded);
    }

    private static PuzzleDefinition Puzzle(string name)
    {
        return AssetDatabase.LoadAssetAtPath<PuzzleDefinition>(PuzzleFolder + name + ".asset");
    }

    private static DialogueGroupAsset Dialogue(string id)
    {
        return AssetDatabase.FindAssets("t:DialogueGroupAsset")
            .Select(guid => AssetDatabase.LoadAssetAtPath<DialogueGroupAsset>(AssetDatabase.GUIDToAssetPath(guid)))
            .Single(group => group.GroupId == id);
    }

    private static void FinishDialogue(string id)
    {
        EventBus.Publish(new DialogueFinishedEvent(Dialogue(id)));
    }

    private static void AcquireDuster()
    {
        ItemDefinition item = AssetDatabase.LoadAssetAtPath<ItemDefinition>(
            "Assets/08.ScriptableObjects/Core/ChapterContent/Attic/Inventory/Attic_Duster.asset");
        EventBus.Publish(new ItemAcquiredEvent(item, 1));
    }

    private static void SetService(string field, Component value)
    {
        typeof(GameServices).GetField(field, BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, value);
    }

    private static void Invoke(MonoBehaviour component, string method)
    {
        component.GetType().GetMethod(method, PrivateInstance).Invoke(component, null);
    }
}
