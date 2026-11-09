using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Object = UnityEngine.Object;

public sealed class InGameInputGateTests
{
    private const BindingFlags PrivateInstance = BindingFlags.NonPublic | BindingFlags.Instance;
    private readonly Dictionary<FieldInfo, object> savedServices = new Dictionary<FieldInfo, object>();
    private Dictionary<Type, Delegate> subscribers;
    private Dictionary<Type, Delegate> savedSubscribers;
    private GameObject root;
    private GameManager game;
    private GameManager previousGame;
    private UIManager ui;
    private DialogueManager dialogue;
    private SceneFlowManager sceneFlow;
    private InGameMenuPresenter presenter;
    private InGameInputGate gate;
    private InGameMenu menu;
    private InventoryPopup inventoryPopup;
    private float previousTimeScale;

    [SetUp]
    public void SetUp()
    {
        previousTimeScale = Time.timeScale;
        previousGame = GameManager.Instance;
        subscribers = (Dictionary<Type, Delegate>)typeof(EventBus)
            .GetField("Subscribers", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
        savedSubscribers = new Dictionary<Type, Delegate>(subscribers);
        subscribers.Clear();
        foreach (FieldInfo field in typeof(GameServices).GetFields(BindingFlags.NonPublic | BindingFlags.Static))
        {
            savedServices.Add(field, field.GetValue(null));
            field.SetValue(null, null);
        }

        root = new GameObject("InGameInputGateTests");
        GameObject stateObject = new GameObject("State");
        stateObject.transform.SetParent(root.transform);
        stateObject.SetActive(false);
        game = stateObject.AddComponent<GameManager>();
        typeof(GameManager).GetField("<Instance>k__BackingField", BindingFlags.NonPublic | BindingFlags.Static)
            .SetValue(null, game);
        dialogue = stateObject.AddComponent<DialogueManager>();
        sceneFlow = stateObject.AddComponent<SceneFlowManager>();
        SetService("dialogue", dialogue);
        SetService("sceneFlow", sceneFlow);
        SetService("resources", root.AddComponent<ResourceManager>());
        SetService("inventory", root.AddComponent<InventoryManager>());
        game.SetState(GameState.Playing);

        GameObject uiObject = new GameObject("UI", typeof(RectTransform), typeof(Canvas));
        uiObject.transform.SetParent(root.transform);
        ui = uiObject.AddComponent<UIManager>();
        SetService("ui", ui);
        SerializedObject uiSettings = new SerializedObject(ui);
        uiSettings.FindProperty("rootCanvas").objectReferenceValue = uiObject.GetComponent<Canvas>();
        uiSettings.FindProperty("sceneRoot").objectReferenceValue = CreateLayer("Scene");
        uiSettings.FindProperty("popupRoot").objectReferenceValue = CreateLayer("Popup");
        uiSettings.FindProperty("overlayRoot").objectReferenceValue = CreateLayer("Overlay");
        uiSettings.FindProperty("dontDestroyOnLoad").boolValue = false;
        uiSettings.ApplyModifiedPropertiesWithoutUndo();

        GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/UI/System/InGameMenuPresenter.prefab");
        presenter = Object.Instantiate(source, root.transform).GetComponent<InGameMenuPresenter>();
        presenter.Initialize(ui);
        gate = presenter.GetComponent<InGameInputGate>();
        Assert.That(gate, Is.Not.Null, "The runtime presenter must include the input gate.");
        menu = (InGameMenu)typeof(InGameMenuPresenter).GetField("menu", PrivateInstance).GetValue(presenter);
        DisablePresentation(menu);
        menu.Hide();
        menu.Show();
        inventoryPopup = ui.GetPopup<InventoryPopup>();
        DisablePresentation(inventoryPopup);
    }

    [TearDown]
    public void TearDown()
    {
        try
        {
            Object.DestroyImmediate(root);
        }
        finally
        {
            typeof(GameManager).GetField("<Instance>k__BackingField", BindingFlags.NonPublic | BindingFlags.Static)
                .SetValue(null, previousGame);
            Time.timeScale = previousTimeScale;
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
    public void R_OpensAndClosesTheInventoryThroughTheMenu()
    {
        Assert.That(gate.TryHandleKey(Key.R), Is.True);
        Assert.That(ui.TopPopup, Is.SameAs(inventoryPopup));
        Assert.That(inventoryPopup.IsOpen, Is.True);
        Assert.That(presenter.IsManagedMenuPopup(inventoryPopup), Is.True);
        Assert.That(gate.TryHandleKey(Key.R), Is.True);
        Assert.That(inventoryPopup.IsOpen, Is.False);
        Assert.That(ui.TopPopup, Is.Null);
    }

    [Test]
    public void KeyboardR_PollingReachesTheInventory()
    {
        object inputManager = typeof(InputSystem).GetField("s_Manager", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
        PropertyInfo playerUpdates = inputManager.GetType().GetProperty("runPlayerUpdatesInEditMode");
        bool previousPlayerUpdates = (bool)playerUpdates.GetValue(inputManager);
        Keyboard previousKeyboard = Keyboard.current;
        Keyboard keyboard = InputSystem.AddDevice<Keyboard>();
        try
        {
            // Edit mode normally uses editor input buffers without player frame press tracking.
            playerUpdates.SetValue(inputManager, true);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.R));
            InputSystem.Update();
            keyboard.MakeCurrent();
            Assert.That(keyboard.rKey.wasPressedThisFrame, Is.True, "The simulated R press must reach the input system.");
            Assert.That(gate.CanUseMenuShortcuts, Is.True);
            typeof(InGameInputGate).GetMethod("Update", PrivateInstance).Invoke(gate, null);
            Assert.That(inventoryPopup.IsOpen, Is.True);
        }
        finally
        {
            playerUpdates.SetValue(inputManager, previousPlayerUpdates);
            InputSystem.RemoveDevice(keyboard);
            if (previousKeyboard != null && previousKeyboard.added)
            {
                previousKeyboard.MakeCurrent();
            }
        }
    }

    [TestCase(GameState.Boot)]
    [TestCase(GameState.Title)]
    [TestCase(GameState.ChapterSelect)]
    [TestCase(GameState.Puzzle)]
    [TestCase(GameState.Cutscene)]
    [TestCase(GameState.Ending)]
    [TestCase(GameState.Paused)]
    public void R_IsBlockedOutsideGameplayAndOwnedMenuPopups(GameState state)
    {
        game.SetState(state);
        Assert.That(gate.TryHandleKey(Key.R), Is.False);
        Assert.That(ui.HasOpenPopup, Is.False);
    }

    [Test]
    public void R_IsBlockedDuringDialogueAndSceneTransition()
    {
        DialogueGroupAsset group = ScriptableObject.CreateInstance<DialogueGroupAsset>();
        try
        {
            typeof(DialogueManager).GetField("currentGroup", PrivateInstance).SetValue(dialogue, group);
            Assert.That(gate.TryHandleKey(Key.R), Is.False);
            typeof(DialogueManager).GetField("currentGroup", PrivateInstance).SetValue(dialogue, null);
            typeof(SceneFlowManager).GetField("<IsLoading>k__BackingField", PrivateInstance).SetValue(sceneFlow, true);
            Assert.That(gate.TryHandleKey(Key.R), Is.False);
            Assert.That(ui.HasOpenPopup, Is.False);
        }
        finally
        {
            typeof(DialogueManager).GetField("currentGroup", PrivateInstance).SetValue(dialogue, null);
            Object.DestroyImmediate(group);
        }
    }

    [Test]
    public void R_CannotOpenBehindOrCloseThroughAnUnownedModal()
    {
        GameObject modalObject = new GameObject("Modal", typeof(RectTransform));
        modalObject.transform.SetParent(root.transform);
        TestModal modal = modalObject.AddComponent<TestModal>();
        modal.Initialize(ui);
        ui.OpenPopup((UIPopupBase)modal);
        Assert.That(gate.TryHandleKey(Key.R), Is.False);
        Assert.That(inventoryPopup.IsOpen, Is.False);
        ui.ClosePopup(modal);

        Assert.That(gate.TryHandleKey(Key.R), Is.True);
        ui.OpenPopup((UIPopupBase)modal);
        Assert.That(gate.TryHandleKey(Key.R), Is.False);
        Assert.That(inventoryPopup.IsOpen, Is.True);
    }

    [Test]
    public void R_RespectsHiddenMenuAndDisabledGate()
    {
        menu.Hide();
        Assert.That(gate.TryHandleKey(Key.R), Is.False);
        menu.Show();
        gate.enabled = false;
        Assert.That(gate.TryHandleKey(Key.R), Is.False);
        Assert.That(ui.HasOpenPopup, Is.False);
    }

    [Test]
    public void UnassignedKey_DoesNotOpenAnyPopup()
    {
        Assert.That(gate.TryHandleKey(Key.F), Is.False);
        Assert.That(ui.HasOpenPopup, Is.False);
    }

    [Test]
    public void R_CanOpenInventoryBeforeAndAfterTheCurtainUnlock()
    {
        GameObject unlockObject = new GameObject("MenuUnlock");
        unlockObject.transform.SetParent(root.transform);
        PuzzleController unlockPuzzle = unlockObject.AddComponent<PuzzleController>();
        PuzzlePresentationGate presentationGate = unlockObject.AddComponent<PuzzlePresentationGate>();
        typeof(PuzzlePresentationGate).GetField("unlockPuzzle", PrivateInstance).SetValue(presentationGate, unlockPuzzle);

        Assert.That(presentationGate.IsUnlocked, Is.False);
        Assert.That(gate.TryHandleKey(Key.R), Is.True);
        Assert.That(inventoryPopup.IsOpen, Is.True);
        Assert.That(gate.TryHandleKey(Key.R), Is.True);
        Assert.That(inventoryPopup.IsOpen, Is.False);
        typeof(PuzzleController).GetField("state", PrivateInstance).SetValue(unlockPuzzle, PuzzleState.Rewarded);
        Assert.That(gate.TryHandleKey(Key.R), Is.True);
        Assert.That(inventoryPopup.IsOpen, Is.True);
    }

    [Test]
    public void R_CannotToggleWhileThePopupIsTransitioning()
    {
        Assert.That(gate.TryHandleKey(Key.R), Is.True);
        FieldInfo presentationState = typeof(UIBase).GetField("<PresentationState>k__BackingField", PrivateInstance);
        presentationState.SetValue(inventoryPopup, UIPresentationState.Entering);
        Assert.That(gate.TryHandleKey(Key.R), Is.False);
        presentationState.SetValue(inventoryPopup, UIPresentationState.Exiting);
        Assert.That(gate.TryHandleKey(Key.R), Is.False);
        presentationState.SetValue(inventoryPopup, UIPresentationState.Visible);
        Assert.That(gate.TryHandleKey(Key.R), Is.True);
    }

    private RectTransform CreateLayer(string name)
    {
        GameObject layer = new GameObject(name, typeof(RectTransform));
        layer.transform.SetParent(ui.transform, false);
        return (RectTransform)layer.transform;
    }

    private static void SetService(string name, object service)
    {
        typeof(GameServices).GetField(name, BindingFlags.NonPublic | BindingFlags.Static).SetValue(null, service);
    }

    private static void DisablePresentation(UIBase view)
    {
        foreach (UIPresentation presentation in view.GetComponentsInChildren<UIPresentation>(true))
        {
            SerializedObject settings = new SerializedObject(presentation);
            settings.FindProperty("preset").objectReferenceValue = null;
            settings.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    private sealed class TestModal : UIPopupBase
    {
    }
}
