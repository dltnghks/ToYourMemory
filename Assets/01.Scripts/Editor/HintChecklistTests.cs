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

    [SetUp]
    public void SetUp()
    {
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
        flow.MarkPuzzleMilestoneCompleted("attic_mirror", MirrorPuzzlePopup.CleaningMilestoneId);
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
        flow.MarkPuzzleMilestoneCompleted("attic_mirror", MirrorPuzzlePopup.CleaningMilestoneId);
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
        flow.MarkPuzzleMilestoneCompleted("attic_mirror", MirrorPuzzlePopup.CleaningMilestoneId);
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
        flow.MarkPuzzleMilestoneCompleted("attic_mirror", MirrorPuzzlePopup.CleaningMilestoneId);
        flow.MarkPuzzleMilestoneCompleted("attic_mirror", MirrorPuzzlePopup.CleaningMilestoneId);
        Assert.That(notifications, Is.EqualTo(1));
        Assert.That(flow.WasPuzzleMilestoneCompleted("attic_mirror", MirrorPuzzlePopup.ReflectionMilestoneId), Is.False);
        EventBus.Unsubscribe(handler);
    }

    [Test]
    public void Mirror_RecordsCleaningAndTargetReflectionSeparately_AndRestoresCleaning()
    {
        GameObject controllerRoot = new GameObject("MirrorController");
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
        FieldInfo phase = typeof(MirrorPuzzlePopup).GetField("phase", PrivateInstance);
        phase.SetValue(popup, Enum.Parse(phase.FieldType, "Cleaning"));
        typeof(MirrorPuzzlePopup).GetMethod("HandleStainCleaned", PrivateInstance).Invoke(popup, new object[] { null });
        Assert.That(flow.WasPuzzleMilestoneCompleted("attic_mirror", MirrorPuzzlePopup.CleaningMilestoneId), Is.True);
        popup.OnDrag(new PointerEventData(null) { delta = new Vector2(10f, 0f) });
        Assert.That(flow.WasPuzzleMilestoneCompleted("attic_mirror", MirrorPuzzlePopup.ReflectionMilestoneId), Is.False);
        popup.OnDrag(new PointerEventData(null) { delta = new Vector2(200f, 0f) });
        Assert.That(flow.WasPuzzleMilestoneCompleted("attic_mirror", MirrorPuzzlePopup.ReflectionMilestoneId), Is.True);
        GameObject stainRoot = new GameObject("RestoredStain");
        stainRoot.transform.SetParent(popup.transform);
        MirrorStainTarget stain = stainRoot.AddComponent<MirrorStainTarget>();
        typeof(MirrorPuzzlePopup).GetField("stains", PrivateInstance).SetValue(popup, new[] { stain });
        popup.InitializePuzzle(controller);
        Assert.That(stainRoot.activeSelf, Is.False);
        Assert.That(popup.IsRotating, Is.True);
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
    public void AutoHint_UsesAppliedValues_AndKeepsChecksPendingWhileHidden()
    {
        InGameMenu menu = CreateMenu(out HintChecklist view);
        Assert.That(view.gameObject.activeSelf, Is.False);
        settings.BeginEdit().Game.AutoHint = true;
        AcquireDuster();
        NotifySettingsApplied();
        Assert.That(view.gameObject.activeSelf, Is.False);
        Assert.That(settings.Current.Game.AutoHint, Is.False);
        Assert.That(flow.WasChecklistEntryPresented(definition, definition.Pages[0].Entries[1]), Is.False);
        settings.Current.Game.AutoHint = true;
        NotifySettingsApplied();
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
