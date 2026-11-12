using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public sealed class MusicBoxFailurePlaybackTests
{
    private const string MusicBoxPath = "Assets/04.Prefabs/Chapter01/Gameplay/Puzzles/CH01_MusicBox.prefab";
    private const string HandlePath = "Assets/08.ScriptableObjects/Core/ChapterContent/Attic/Inventory/attic_winder_handle.asset";
    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
    private const BindingFlags PrivateStatic = BindingFlags.Static | BindingFlags.NonPublic;

    private readonly Dictionary<FieldInfo, object> savedServices = new Dictionary<FieldInfo, object>();
    private Dictionary<Type, Delegate> subscribers;
    private Dictionary<Type, Delegate> savedSubscribers;
    private FieldInfo gameManagerInstance;
    private FieldInfo uiManagerInstance;
    private FieldInfo activePuzzle;
    private FieldInfo pendingPuzzle;
    private object savedGameManager;
    private object savedUiManager;
    private object savedActivePuzzle;
    private object savedPendingPuzzle;
    private GameObject liveCore;
    private bool liveCoreWasActive;
    private bool previousRunInBackground;
    private float previousTimeScale;

    private GameObject root;
    private GameObject musicBox;
    private UIManager ui;
    private InventoryManager inventory;
    private PuzzleProgressManager progress;
    private PuzzleController winder;
    private PuzzleController rhythm;
    private PuzzleInteractable interactable;
    private MusicBoxPuzzlePopup popup;
    private MusicBoxRhythmChart chart;
    private AudioClip silentClip;
    private ItemDefinition handle;
    private Mouse mouse;

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        if (!Application.isPlaying)
        {
            yield return new EnterPlayMode();
        }

        previousRunInBackground = Application.runInBackground;
        previousTimeScale = Time.timeScale;
        Application.runInBackground = true;
        Time.timeScale = 1f;

        GameManager existingManager = GameManager.Instance;
        liveCore = existingManager != null ? existingManager.gameObject : null;
        liveCoreWasActive = liveCore != null && liveCore.activeSelf;
        if (liveCoreWasActive)
        {
            liveCore.SetActive(false);
        }

        foreach (FieldInfo field in typeof(GameServices).GetFields(PrivateStatic))
        {
            savedServices.Add(field, field.GetValue(null));
            field.SetValue(null, null);
        }

        subscribers = (Dictionary<Type, Delegate>)typeof(EventBus).GetField("Subscribers", PrivateStatic).GetValue(null);
        savedSubscribers = new Dictionary<Type, Delegate>(subscribers);
        subscribers.Clear();
        gameManagerInstance = typeof(GameManager).GetField("<Instance>k__BackingField", PrivateStatic);
        uiManagerInstance = typeof(UIManager).GetField("<Instance>k__BackingField", PrivateStatic);
        activePuzzle = typeof(PuzzleController).GetField("activePuzzle", PrivateStatic);
        pendingPuzzle = typeof(PuzzleController).GetField("pendingPuzzle", PrivateStatic);
        savedGameManager = gameManagerInstance.GetValue(null);
        savedUiManager = uiManagerInstance.GetValue(null);
        savedActivePuzzle = activePuzzle.GetValue(null);
        savedPendingPuzzle = pendingPuzzle.GetValue(null);
        gameManagerInstance.SetValue(null, null);
        uiManagerInstance.SetValue(null, null);
        activePuzzle.SetValue(null, null);
        pendingPuzzle.SetValue(null, null);

        root = new GameObject("MusicBoxFailurePlaybackTests");
        root.SetActive(false);
        inventory = root.AddComponent<InventoryManager>();
        progress = root.AddComponent<PuzzleProgressManager>();
        ResourceManager resources = root.AddComponent<ResourceManager>();
        ui = root.AddComponent<UIManager>();
        GameObject canvasObject = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.transform.SetParent(root.transform, false);
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        SetField(ui, "rootCanvas", canvas);
        SetField(ui, "dontDestroyOnLoad", false);
        typeof(GameServices).GetField("inventory", PrivateStatic).SetValue(null, inventory);
        typeof(GameServices).GetField("puzzleProgress", PrivateStatic).SetValue(null, progress);
        typeof(GameServices).GetField("resources", PrivateStatic).SetValue(null, resources);
        typeof(GameServices).GetField("ui", PrivateStatic).SetValue(null, ui);
        root.SetActive(true);

        handle = AssetDatabase.LoadAssetAtPath<ItemDefinition>(HandlePath);
        Assert.That(handle, Is.Not.Null);
        silentClip = AudioClip.Create("MusicBoxFailurePlaybackSilence", 48000 * 10, 1, 48000, false);
        chart = ScriptableObject.CreateInstance<MusicBoxRhythmChart>();
        yield return null;
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        if (mouse != null && mouse.added)
        {
            InputSystem.RemoveDevice(mouse);
        }

        if (root != null)
        {
            Object.DestroyImmediate(root);
        }
        if (chart != null)
        {
            Object.DestroyImmediate(chart);
        }
        if (silentClip != null)
        {
            Object.DestroyImmediate(silentClip);
        }

        if (subscribers != null)
        {
            subscribers.Clear();
            foreach (KeyValuePair<Type, Delegate> pair in savedSubscribers)
            {
                subscribers.Add(pair.Key, pair.Value);
            }
        }
        gameManagerInstance?.SetValue(null, savedGameManager);
        uiManagerInstance?.SetValue(null, savedUiManager);
        activePuzzle?.SetValue(null, savedActivePuzzle);
        pendingPuzzle?.SetValue(null, savedPendingPuzzle);
        foreach (KeyValuePair<FieldInfo, object> pair in savedServices)
        {
            pair.Key.SetValue(null, pair.Value);
        }
        savedServices.Clear();
        if (liveCore != null && liveCoreWasActive)
        {
            liveCore.SetActive(true);
        }
        Time.timeScale = previousTimeScale;
        Application.runInBackground = previousRunInBackground;
        if (Application.isPlaying)
        {
            yield return new ExitPlayMode();
        }
    }

    [UnityTest]
    public IEnumerator TimedMissesAndMouseClicks_RestartAndAllowHandleReassembly()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(MusicBoxPath);
        Assert.That(prefab, Is.Not.Null);
        GameObject holder = new GameObject("MusicBoxHolder");
        holder.transform.SetParent(root.transform, false);
        holder.SetActive(false);
        musicBox = Object.Instantiate(prefab, holder.transform);
        PuzzleController[] controllers = musicBox.GetComponentsInChildren<PuzzleController>(true);
        winder = controllers.Single(controller => controller.PuzzleId == "attic_winder");
        rhythm = controllers.Single(controller => controller.PuzzleId == "attic_musicbox");
        interactable = musicBox.GetComponent<PuzzleInteractable>();
        progress.SetState("attic_winder", PuzzleState.Completed);
        progress.SetState("attic_musicbox", PuzzleState.Available);
        Assert.That(GameServices.PuzzleProgress, Is.SameAs(progress), "The test must own the active progress service.");
        holder.SetActive(true);
        Assert.That(winder.State, Is.EqualTo(PuzzleState.Completed), StateDetails("after Awake"));
        Assert.That(rhythm.State, Is.EqualTo(PuzzleState.Available), StateDetails("after Awake"));
        PuzzleSequenceController sequence = musicBox.GetComponent<PuzzleSequenceController>();
        Assert.That(sequence.isActiveAndEnabled, Is.True, StateDetails("before Start"));
        double deadline = Time.realtimeSinceStartupAsDouble + 4d;
        while (interactable.PuzzleController != rhythm && Time.realtimeSinceStartupAsDouble < deadline)
        {
            EditorApplication.QueuePlayerLoopUpdate();
            yield return null;
        }
        Assert.That(interactable.PuzzleController, Is.SameAs(rhythm), StateDetails("after Start"));

        // A short synthetic chart makes the actual playback coroutine miss three notes.
        ConfigureRhythm(0.2f, 0.4f, 0.6f);
        Assert.That(rhythm.OpenPuzzle(null), Is.True);
        Assert.That(popup.IsRhythmPlaying, Is.True);
        deadline = Time.realtimeSinceStartupAsDouble + 5d;
        while (popup.IsRhythmPlaying && Time.realtimeSinceStartupAsDouble < deadline)
        {
            EditorApplication.QueuePlayerLoopUpdate();
            yield return null;
        }
        AssertImmediateFailure();
        yield return WaitForRhythmToClose();
        yield return ReassembleHandle();

        // A distant chart leaves time to inject three actual Input System mouse presses.
        ConfigureRhythm(6f, 7f, 8f);
        Assert.That(rhythm.OpenPuzzle(null), Is.True);
        Assert.That(popup.IsRhythmPlaying, Is.True);
        mouse = InputSystem.AddDevice<Mouse>();
        for (int i = 0; i < 3; i++)
        {
            MouseState pressed = new MouseState { position = new Vector2(-100f, -100f) };
            InputSystem.QueueStateEvent(mouse, pressed.WithButton(MouseButton.Left));
            deadline = Time.realtimeSinceStartupAsDouble + 2d;
            while (popup.JudgementCount <= i && Time.realtimeSinceStartupAsDouble < deadline)
            {
                EditorApplication.QueuePlayerLoopUpdate();
                yield return null;
            }
            Assert.That(popup.JudgementCount, Is.EqualTo(i + 1));
            Assert.That(popup.LastJudgementWasInput, Is.True);
            InputSystem.QueueStateEvent(mouse, new MouseState { position = new Vector2(-100f, -100f) });
            yield return null;
        }

        AssertImmediateFailure();
        yield return WaitForRhythmToClose();
        yield return ReassembleHandle();
    }

    private void ConfigureRhythm(float first, float second, float third)
    {
        SerializedObject chartData = new SerializedObject(chart);
        chartData.FindProperty("musicClip").objectReferenceValue = silentClip;
        SerializedProperty notes = chartData.FindProperty("noteTimes");
        notes.arraySize = 3;
        notes.GetArrayElementAtIndex(0).floatValue = first;
        notes.GetArrayElementAtIndex(1).floatValue = second;
        notes.GetArrayElementAtIndex(2).floatValue = third;
        chartData.ApplyModifiedPropertiesWithoutUndo();
        popup = (MusicBoxPuzzlePopup)ui.GetPopup(rhythm.Definition.PopupPrefab);
        Assert.That(popup, Is.Not.Null);
        SetField(popup, "rhythmChart", chart);
        SetField(popup, "travelDuration", 0.12f);
        SetField(popup, "hitWindow", 0.04f);
        AudioSource source = (AudioSource)GetField(popup, "musicSource");
        source.clip = silentClip;
    }

    private void AssertImmediateFailure()
    {
        Assert.That(popup.MistakeCount, Is.EqualTo(3));
        Assert.That(popup.IsRhythmPlaying, Is.False);
        Assert.That(popup.PresentationState == UIPresentationState.Exiting ||
            popup.PresentationState == UIPresentationState.Hidden, Is.True,
            "The popup must begin closing in the same frame as the third mistake.");
        Assert.That(winder.State, Is.EqualTo(PuzzleState.Available));
        Assert.That(rhythm.State, Is.EqualTo(PuzzleState.Locked));
        Assert.That(interactable.PuzzleController, Is.SameAs(winder));
        Assert.That(inventory.GetQuantity(handle), Is.EqualTo(1));
    }

    private string StateDetails(string phase)
    {
        bool hasWinder = progress.TryGetState("attic_winder", out PuzzleState savedWinder);
        bool hasRhythm = progress.TryGetState("attic_musicbox", out PuzzleState savedRhythm);
        return phase + ": winder=" + winder.State + ", rhythm=" + rhythm.State +
            ", savedWinder=" + (hasWinder ? savedWinder.ToString() : "missing") +
            ", savedRhythm=" + (hasRhythm ? savedRhythm.ToString() : "missing") +
            ", interaction=" + (interactable.PuzzleController != null ? interactable.PuzzleController.PuzzleId : "null") +
            ", sameService=" + (GameServices.PuzzleProgress == progress);
    }

    private IEnumerator WaitForRhythmToClose()
    {
        double deadline = Time.realtimeSinceStartupAsDouble + 3d;
        while (rhythm.IsPuzzleOpen && Time.realtimeSinceStartupAsDouble < deadline)
        {
            EditorApplication.QueuePlayerLoopUpdate();
            yield return null;
        }
        Assert.That(rhythm.IsPuzzleOpen, Is.False);
        Assert.That(popup.IsOpen, Is.False);
        Assert.That(ui.HasOpenPopup, Is.False);
        Assert.That(winder.CanOpenPuzzle(null), Is.True);
    }

    private IEnumerator ReassembleHandle()
    {
        Assert.That(winder.OpenPuzzle(null), Is.True);
        WinderPuzzlePopup winderPopup = ui.TopPopup as WinderPuzzlePopup;
        Assert.That(winderPopup, Is.Not.Null);
        Assert.That(winder.State, Is.EqualTo(PuzzleState.InProgress));
        SetField(winderPopup, "currentSide", 1);
        PuzzleItemUseController itemUse = winderPopup.GetComponent<PuzzleItemUseController>();
        WinderHandleTarget target = winderPopup.GetComponentsInChildren<WinderHandleTarget>(true).Single();
        Assert.That(itemUse.BeginUse(handle), Is.True);
        Assert.That(target.CanUseItem(handle), Is.True);
        // Drive the completed-use callback directly; the animation timing is outside this test.
        MethodInfo completeUse = typeof(PuzzleItemUseController).GetMethod("CompleteItemUse", PrivateInstance);
        Assert.That(completeUse, Is.Not.Null);
        completeUse.Invoke(itemUse, new object[] { target, handle });
        Assert.That(winder.State, Is.EqualTo(PuzzleState.Completed));
        Assert.That(inventory.GetQuantity(handle), Is.Zero);

        double deadline = Time.realtimeSinceStartupAsDouble + 5d;
        while ((winder.IsPuzzleOpen || interactable.PuzzleController != rhythm) &&
            Time.realtimeSinceStartupAsDouble < deadline)
        {
            EditorApplication.QueuePlayerLoopUpdate();
            yield return null;
        }
        Assert.That(winder.IsPuzzleOpen, Is.False);
        Assert.That(rhythm.State, Is.EqualTo(PuzzleState.Available));
        Assert.That(interactable.PuzzleController, Is.SameAs(rhythm));
    }

    private static void SetField(object target, string name, object value)
    {
        FieldInfo field = target.GetType().GetField(name, PrivateInstance);
        Assert.That(field, Is.Not.Null, target.GetType().Name + "." + name);
        field.SetValue(target, value);
    }

    private static object GetField(object target, string name)
    {
        FieldInfo field = target.GetType().GetField(name, PrivateInstance);
        Assert.That(field, Is.Not.Null, target.GetType().Name + "." + name);
        return field.GetValue(target);
    }
}
