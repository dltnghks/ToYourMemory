using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public sealed class DoorPuzzleReentryTests
{
    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
    private const BindingFlags PrivateStatic = BindingFlags.Static | BindingFlags.NonPublic;
    private readonly Dictionary<FieldInfo, object> services = new Dictionary<FieldInfo, object>();
    private Dictionary<Type, Delegate> subscribers;
    private Dictionary<Type, Delegate> previousSubscribers;
    private object previousActivePuzzle;
    private Scene scene;
    private GameObject root;
    private InventoryManager inventory;
    private PuzzleProgressManager progress;
    private PuzzleDefinition definition;
    private PuzzleController controller;
    private DoorPuzzlePopup popup;
    private ItemDefinition knob;
    private ItemDefinition driver;

    [SetUp]
    public void SetUp()
    {
        Assert.That(EditorApplication.isPlaying, Is.False);
        foreach (FieldInfo field in typeof(GameServices).GetFields(PrivateStatic))
        {
            services.Add(field, field.GetValue(null));
            field.SetValue(null, null);
        }

        FieldInfo activePuzzle = typeof(PuzzleController).GetField("activePuzzle", PrivateStatic);
        previousActivePuzzle = activePuzzle.GetValue(null);
        activePuzzle.SetValue(null, null);
        subscribers = (Dictionary<Type, Delegate>)typeof(EventBus).GetField("Subscribers", PrivateStatic).GetValue(null);
        previousSubscribers = new Dictionary<Type, Delegate>(subscribers);
        subscribers.Clear();
        scene = EditorSceneManager.NewPreviewScene();
        root = new GameObject("DoorPuzzleReentryTests");
        SceneManager.MoveGameObjectToScene(root, scene);
        inventory = root.AddComponent<InventoryManager>();
        progress = root.AddComponent<PuzzleProgressManager>();
        typeof(GameServices).GetField("inventory", PrivateStatic).SetValue(null, inventory);
        typeof(GameServices).GetField("puzzleProgress", PrivateStatic).SetValue(null, progress);
        definition = Object.Instantiate(AssetDatabase.LoadAssetAtPath<PuzzleDefinition>(
            "Assets/08.ScriptableObjects/Core/ChapterContent/Attic/Puzzle/Attic_Door.asset"));
        knob = new SerializedObject(definition.PopupPrefab).FindProperty("doorknobItem").objectReferenceValue as ItemDefinition;
        driver = AssetDatabase.LoadAssetAtPath<ItemDefinition>(
            "Assets/08.ScriptableObjects/Core/ChapterContent/Attic/Inventory/Attic_Driver.asset");
        Assert.That(driver, Is.Not.Null);
        GameObject popupHost = new GameObject("InactivePopupHost");
        popupHost.transform.SetParent(root.transform);
        popupHost.SetActive(false);
        popup = (DoorPuzzlePopup)Object.Instantiate(definition.PopupPrefab, popupHost.transform);
        Invoke(popup, "Awake");
        foreach (DoorKnobPoint point in popup.GetComponentsInChildren<DoorKnobPoint>(true))
        {
            Invoke(point, "Awake");
        }

        controller = CreateController();
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(root);
        Object.DestroyImmediate(definition);
        if (scene.IsValid())
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }

        typeof(PuzzleController).GetField("activePuzzle", PrivateStatic).SetValue(null, previousActivePuzzle);
        subscribers.Clear();
        foreach (KeyValuePair<Type, Delegate> pair in previousSubscribers)
        {
            subscribers.Add(pair.Key, pair.Value);
        }

        foreach (KeyValuePair<FieldInfo, object> pair in services)
        {
            pair.Key.SetValue(null, pair.Value);
        }

        services.Clear();
    }

    [TestCase(false)]
    [TestCase(true)]
    public void ClosingAfterKnobInstallation_AllowsReentryAndPreservesScrews(bool repairOneScrew)
    {
        InstallKnob(repairOneScrew);
        controller.ClosePuzzle();
        Assert.That(controller.State, Is.EqualTo(PuzzleState.Available));
        Assert.That(controller.IsPuzzleOpen, Is.False);
        Assert.That(inventory.HasItem(knob), Is.False);
        Assert.That(controller.CanOpenPuzzle(null), Is.True, "The installed knob must satisfy reentry without another item.");
        Assert.That(controller.OpenPuzzle(null), Is.True);
        Assert.That(controller.State, Is.EqualTo(PuzzleState.InProgress));
        Assert.That(popup.HasDoorknob, Is.True);
        DoorKnobPoint[] points = popup.GetComponentsInChildren<DoorKnobPoint>(true);
        Assert.That(points[0].IsRepaired, Is.EqualTo(repairOneScrew));
        Assert.That(points[1].IsRepaired, Is.False);
        Assert.That(inventory.GetQuantity(knob), Is.Zero);
        controller.ClosePuzzle();
        Assert.That(controller.OpenPuzzle(null), Is.True, "Repeated close and reopen must also work.");
        controller.ClosePuzzle();
    }

    [Test]
    public void KnobRotation_ChangesOnlyAfterBothScrews_AndSurvivesReentry()
    {
        Transform image = popup.GetComponentsInChildren<Transform>(true).Single(t => t.name == "DoorknobImage");
        Transform source = definition.PopupPrefab.GetComponentsInChildren<Transform>(true).Single(t => t.name == "DoorknobImage");
        Quaternion looseRotation = source.localRotation;
        InstallKnob(false);
        Assert.That(Quaternion.Angle(image.localRotation, looseRotation), Is.LessThan(0.01f));
        DoorKnobPoint[] points = popup.GetComponentsInChildren<DoorKnobPoint>(true);
        Assert.That(Invoke(popup, "TryRepairPoint", points[0], driver), Is.True);
        Assert.That(Quaternion.Angle(image.localRotation, looseRotation), Is.LessThan(0.01f));
        controller.ClosePuzzle();
        Assert.That(controller.OpenPuzzle(null), Is.True);
        Assert.That(Quaternion.Angle(image.localRotation, looseRotation), Is.LessThan(0.01f));
        Assert.That(Invoke(popup, "TryRepairPoint", points[1], driver), Is.True);
        Assert.That(Quaternion.Angle(image.localRotation, Quaternion.identity), Is.LessThan(0.01f));
        controller.ClosePuzzle();
        Assert.That(controller.OpenPuzzle(null), Is.True);
        Assert.That(Quaternion.Angle(image.localRotation, Quaternion.identity), Is.LessThan(0.01f));
        controller.ClosePuzzle();
        controller.ResetProgressToAvailable();
        Assert.That(controller.OpenPuzzle(null), Is.True);
        Assert.That(Quaternion.Angle(image.localRotation, looseRotation), Is.LessThan(0.01f));
        controller.ClosePuzzle();
    }

    [Test]
    public void FreshDoor_OpensWithoutKnobAndRequiresInstallationInsidePopup()
    {
        Assert.That(controller.CanOpenPuzzle(null), Is.True);
        Assert.That(controller.OpenPuzzle(null), Is.True);
        Assert.That(popup.HasDoorknob, Is.False);
        DoorKnobPoint point = popup.GetComponentsInChildren<DoorKnobPoint>(true)[0];
        Assert.That(Invoke(popup, "TryRepairPoint", point, driver), Is.False);
        Assert.That(controller.State, Is.EqualTo(PuzzleState.InProgress));
        controller.ClosePuzzle();
    }

    [TestCase("doorknob", "wrong_slot")]
    [TestCase("another_piece", "installed")]
    public void UnrelatedPlacement_DoesNotSatisfyTheKnobRequirement(string piece, string slot)
    {
        SetKnobRequirement(1);
        progress.SavePlacement(controller.PuzzleId, piece, slot);
        Assert.That(controller.CanOpenPuzzle(null), Is.False);
    }

    [Test]
    public void InstalledKnob_DoesNotBypassOtherRequiredItems()
    {
        SetKnobRequirement(1);
        SerializedObject settings = new SerializedObject(definition);
        SerializedProperty requirements = settings.FindProperty("startRequirements");
        requirements.arraySize = 2;
        requirements.GetArrayElementAtIndex(1).FindPropertyRelative("item").objectReferenceValue = driver;
        settings.ApplyModifiedPropertiesWithoutUndo();
        progress.SavePlacement(controller.PuzzleId, DoorPuzzlePopup.DoorknobPlacementId, DoorPuzzlePopup.DoorknobSlotId);
        Assert.That(controller.CanOpenPuzzle(null), Is.False);
        inventory.AddItem(driver);
        Assert.That(controller.CanOpenPuzzle(null), Is.True);
    }

    [Test]
    public void InstalledKnob_SatisfiesOnlyOneRequiredKnob()
    {
        SetKnobRequirement(2);
        progress.SavePlacement(controller.PuzzleId, DoorPuzzlePopup.DoorknobPlacementId, DoorPuzzlePopup.DoorknobSlotId);
        Assert.That(controller.CanOpenPuzzle(null), Is.False);
        inventory.AddItem(knob);
        Assert.That(controller.CanOpenPuzzle(null), Is.True);
    }

    [Test]
    public void InstalledKnob_DoesNotBypassRequirementsForAnotherPopup()
    {
        SetKnobRequirement(1);
        SerializedObject settings = new SerializedObject(definition);
        PuzzleDefinition ladder = AssetDatabase.LoadAssetAtPath<PuzzleDefinition>(
            "Assets/08.ScriptableObjects/Core/ChapterContent/Attic/Puzzle/Attic_Ladder.asset");
        settings.FindProperty("popupPrefab").objectReferenceValue = ladder.PopupPrefab;
        settings.ApplyModifiedPropertiesWithoutUndo();
        progress.SavePlacement(controller.PuzzleId, DoorPuzzlePopup.DoorknobPlacementId, DoorPuzzlePopup.DoorknobSlotId);
        Assert.That(controller.CanOpenPuzzle(null), Is.False);
    }

    [Test]
    public void ResettingProgress_AllowsEntryAndClearsInstalledKnob()
    {
        InstallKnob(true);
        controller.ClosePuzzle();
        controller.ResetProgressToAvailable();
        Assert.That(controller.CanOpenPuzzle(null), Is.True);
        Assert.That(controller.OpenPuzzle(null), Is.True);
        Assert.That(popup.HasDoorknob, Is.False);
        Assert.That(popup.GetComponentsInChildren<DoorKnobPoint>(true)[0].IsRepaired, Is.False);
        Assert.That(inventory.HasItem(knob), Is.False);
        controller.ClosePuzzle();
    }

    [Test]
    public void RestoredInstallation_AllowsReentryAfterJsonRoundTrip()
    {
        InstallKnob(true);
        controller.ClosePuzzle();
        GameSaveData saved = new GameSaveData { puzzles = progress.CaptureState() };
        GameSaveData restored = JsonUtility.FromJson<GameSaveData>(JsonUtility.ToJson(saved));
        progress.ClearAll();
        progress.RestoreState(restored.puzzles);
        controller = CreateController();
        Assert.That(controller.CanOpenPuzzle(null), Is.True);
        Assert.That(controller.OpenPuzzle(null), Is.True);
        Assert.That(popup.HasDoorknob, Is.True);
        Assert.That(popup.GetComponentsInChildren<DoorKnobPoint>(true)[0].IsRepaired, Is.True);
        Assert.That(inventory.HasItem(knob), Is.False);
        controller.ClosePuzzle();
    }

    private void SetKnobRequirement(int quantity)
    {
        SerializedObject settings = new SerializedObject(definition);
        SerializedProperty requirements = settings.FindProperty("startRequirements");
        requirements.arraySize = 1;
        requirements.GetArrayElementAtIndex(0).FindPropertyRelative("item").objectReferenceValue = knob;
        requirements.GetArrayElementAtIndex(0).FindPropertyRelative("quantity").intValue = quantity;
        settings.ApplyModifiedPropertiesWithoutUndo();
    }

    private PuzzleController CreateController()
    {
        GameObject owner = new GameObject("DoorController");
        owner.transform.SetParent(root.transform);
        PuzzleController created = owner.AddComponent<PuzzleController>();
        typeof(PuzzleController).GetField("definition", PrivateInstance).SetValue(created, definition);
        typeof(PuzzleController).GetField("state", PrivateInstance).SetValue(created, PuzzleState.Available);
        typeof(PuzzleController).GetField("runner", PrivateInstance).SetValue(created, new TestRunner(popup));
        return created;
    }

    private void InstallKnob(bool repairOneScrew)
    {
        inventory.AddItem(knob);
        inventory.AddItem(driver);
        Assert.That(controller.OpenPuzzle(null), Is.True);
        Assert.That(Invoke(popup, "InstallDoorknob", knob), Is.True);
        Assert.That(inventory.UseItem(knob), Is.True);
        if (repairOneScrew)
        {
            DoorKnobPoint point = popup.GetComponentsInChildren<DoorKnobPoint>(true)[0];
            Assert.That(Invoke(popup, "TryRepairPoint", point, driver), Is.True);
        }
    }

    private static object Invoke(object target, string method, params object[] arguments)
    {
        return target.GetType().GetMethod(method, PrivateInstance).Invoke(target, arguments);
    }

    private sealed class TestRunner : IPuzzleRunner
    {
        private readonly DoorPuzzlePopup popup;

        public TestRunner(DoorPuzzlePopup popup)
        {
            this.popup = popup;
        }

        public bool CanOpen(PuzzleContext context) => true;

        public bool Open(PuzzleContext context)
        {
            popup.InitializePuzzle(context.Controller);
            return true;
        }

        public void Close(PuzzleContext context)
        {
            context.Controller.NotifyRunnerClosed(this);
        }
    }
}
