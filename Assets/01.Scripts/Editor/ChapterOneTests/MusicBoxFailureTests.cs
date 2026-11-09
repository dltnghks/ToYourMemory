using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

[Category("CH1")]
public sealed class MusicBoxFailureTests
{
    private const string MusicBoxPath = "Assets/04.Prefabs/Chapter01/Gameplay/Puzzles/CH01_MusicBox.prefab";
    private const string HandlePath = "Assets/08.ScriptableObjects/Core/ChapterContent/Attic/Inventory/attic_winder_handle.asset";
    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

    private ChapterOneFlowTestFixture fixture;
    private GameObject musicBox;
    private PuzzleController winder;
    private PuzzleController rhythm;
    private PuzzleInteractable interactable;
    private MusicBoxPuzzlePopup popup;
    private ItemDefinition handle;
    private ItemDefinition rhythmReward;

    [SetUp]
    public void SetUp()
    {
        fixture = new ChapterOneFlowTestFixture();
        fixture.SeedPuzzleState("attic_winder", PuzzleState.Completed);
        fixture.SeedPuzzleState("attic_musicbox", PuzzleState.Available);
        fixture.SeedPuzzleState("attic_heightchart", PuzzleState.Completed);
        handle = ChapterOneFlowTestFixture.LoadAsset<ItemDefinition>(HandlePath);
        CreateMusicBoxFromSavedProgress();

        rhythmReward = rhythm.Definition.Rewards.Single().Item;
        popup = Object.Instantiate(rhythm.Definition.PopupPrefab) as MusicBoxPuzzlePopup;
        Assert.That(popup, Is.Not.Null);
        Invoke(popup, "Awake");
        PopupRunner runner = new PopupRunner(popup);
        SetField(rhythm, "runner", runner);
        Assert.That(interactable.PuzzleController, Is.SameAs(rhythm));
        Assert.That(rhythm.OpenPuzzle(null), Is.True);
        Assert.That(rhythm.State, Is.EqualTo(PuzzleState.InProgress));

        // Edit Mode drives the real judgement methods without starting an audio coroutine.
        SetField(popup, "isPlaying", true);
    }

    [TearDown]
    public void TearDown()
    {
        if (popup != null)
        {
            Object.DestroyImmediate(popup.gameObject);
        }

        if (musicBox != null)
        {
            Object.DestroyImmediate(musicBox);
        }

        fixture?.Dispose();
    }

    [TestCase(false, TestName = "ThirdWrongClick_StopsAndRestartsFromWinder")]
    [TestCase(true, TestName = "ThirdMissedNote_StopsAndRestartsFromWinder")]
    public void ThirdMistake_ClosesImmediatelyAndRestoresWinder(bool lastMistakeIsMissedNote)
    {
        int acquired = 0;
        int rewarded = 0;
        int completed = 0;
        EventBus.Subscribe<ItemAcquiredEvent>(_ => acquired++);
        EventBus.Subscribe<PuzzleRewardedEvent>(_ => rewarded++);
        EventBus.Subscribe<PuzzleCompletedEvent>(_ => completed++);

        WrongClick();
        WrongClick();
        Assert.That(popup.MistakeCount, Is.EqualTo(2));
        Assert.That(popup.IsRhythmPlaying, Is.True);
        Assert.That(rhythm.IsPuzzleOpen, Is.True);
        Assert.That(winder.State, Is.EqualTo(PuzzleState.Completed));
        Assert.That(fixture.Inventory.GetQuantity(handle), Is.Zero);

        if (lastMistakeIsMissedNote)
        {
            AddExpiredNote();
            Assert.DoesNotThrow(() => Invoke(popup, "UpdateActiveNotes"),
                "Stopping playback clears the note list during this update.");
        }
        else
        {
            WrongClick();
        }

        Assert.That(popup.MistakeCount, Is.EqualTo(3));
        Assert.That(popup.IsRhythmPlaying, Is.False);
        Assert.That(popup.gameObject.activeSelf, Is.False);
        Assert.That(rhythm.IsPuzzleOpen, Is.False);
        Assert.That(winder.State, Is.EqualTo(PuzzleState.Available));
        Assert.That(rhythm.State, Is.EqualTo(PuzzleState.Locked));
        Assert.That(interactable.PuzzleController, Is.SameAs(winder));
        Assert.That(fixture.Inventory.GetQuantity(handle), Is.EqualTo(1));
        Assert.That(fixture.Inventory.GetQuantity(rhythmReward), Is.Zero);
        Assert.That(acquired, Is.Zero, "Returning the consumed handle is not a new acquisition.");
        Assert.That(rewarded, Is.Zero);
        Assert.That(completed, Is.Zero);
        Assert.That(fixture.PuzzleProgress.TryGetState("attic_heightchart", out PuzzleState otherState), Is.True);
        Assert.That(otherState, Is.EqualTo(PuzzleState.Completed), "Unrelated puzzle progress must remain intact.");
    }

    [TestCase(0)]
    [TestCase(1)]
    [TestCase(2)]
    public void ClosingBeforeThreeMistakes_PreservesCompletedWinder(int mistakes)
    {
        for (int i = 0; i < mistakes; i++)
        {
            WrongClick();
        }

        Assert.That(popup.IsRhythmPlaying, Is.True);
        popup.Close();

        Assert.That(popup.IsRhythmPlaying, Is.False);
        Assert.That(rhythm.IsPuzzleOpen, Is.False);
        Assert.That(winder.State, Is.EqualTo(PuzzleState.Completed));
        Assert.That(rhythm.State, Is.EqualTo(PuzzleState.Available));
        Assert.That(interactable.PuzzleController, Is.SameAs(rhythm));
        Assert.That(fixture.Inventory.GetQuantity(handle), Is.Zero);
    }

    [Test]
    public void ThirdMistake_WithHandleAlreadyInInventory_DoesNotDuplicateItOrRaiseAcquired()
    {
        Assert.That(fixture.Inventory.AddItem(handle), Is.True);
        int acquired = 0;
        EventBus.Subscribe<ItemAcquiredEvent>(_ => acquired++);

        WrongClick();
        WrongClick();
        WrongClick();

        Assert.That(fixture.Inventory.GetQuantity(handle), Is.EqualTo(1));
        Assert.That(winder.State, Is.EqualTo(PuzzleState.Available));
        Assert.That(rhythm.State, Is.EqualTo(PuzzleState.Locked));
        Assert.That(acquired, Is.Zero);
    }

    [Test]
    public void ThirdMistake_SaveRoundTrip_RestoresWinderAndHandleForRetry()
    {
        WrongClick();
        WrongClick();
        WrongClick();

        GameSaveData save = new GameSaveData
        {
            inventory = fixture.Inventory.CaptureState(),
            puzzles = fixture.PuzzleProgress.CaptureState()
        };
        GameSaveData restored = JsonUtility.FromJson<GameSaveData>(JsonUtility.ToJson(save));
        Object.DestroyImmediate(musicBox);
        musicBox = null;
        fixture.Inventory.Clear();
        fixture.PuzzleProgress.ClearAll();
        fixture.Inventory.RestoreState(restored.inventory, SaveAssetCatalog.GetDefault());
        fixture.PuzzleProgress.RestoreState(restored.puzzles);
        CreateMusicBoxFromSavedProgress();

        Assert.That(fixture.Inventory.GetQuantity(handle), Is.EqualTo(1));
        Assert.That(winder.State, Is.EqualTo(PuzzleState.Available));
        Assert.That(rhythm.State, Is.EqualTo(PuzzleState.Locked));
        Assert.That(interactable.PuzzleController, Is.SameAs(winder));
        SetField(winder, "runner", new NoUiRunner());
        Assert.That(winder.CanOpenPuzzle(null), Is.True, "The restored first stage must be enterable.");
        Assert.That(fixture.PuzzleProgress.TryGetState("attic_heightchart", out PuzzleState otherState), Is.True);
        Assert.That(otherState, Is.EqualTo(PuzzleState.Completed));
    }

    private void CreateMusicBoxFromSavedProgress()
    {
        GameObject prefab = ChapterOneFlowTestFixture.LoadAsset<GameObject>(MusicBoxPath);
        musicBox = Object.Instantiate(prefab);
        PuzzleController[] controllers = musicBox.GetComponentsInChildren<PuzzleController>(true);
        winder = controllers.Single(controller => controller.PuzzleId == "attic_winder");
        rhythm = controllers.Single(controller => controller.PuzzleId == "attic_musicbox");
        Invoke(winder, "Awake");
        Invoke(rhythm, "Awake");
        interactable = musicBox.GetComponent<PuzzleInteractable>();
        PuzzleSequenceController sequence = musicBox.GetComponent<PuzzleSequenceController>();
        Assert.That(interactable, Is.Not.Null);
        Assert.That(sequence, Is.Not.Null);
        Invoke(sequence, "Start");
    }

    private void WrongClick()
    {
        Invoke(popup, "TryHitNote");
    }

    private void AddExpiredNote()
    {
        Type noteType = typeof(MusicBoxPuzzlePopup).GetNestedType("ActiveNote", BindingFlags.NonPublic);
        Assert.That(noteType, Is.Not.Null);
        object activeNote = Activator.CreateInstance(noteType, true);
        MusicBoxRhythmNode node = (MusicBoxRhythmNode)typeof(MusicBoxPuzzlePopup)
            .GetField("node", PrivateInstance).GetValue(popup);
        Assert.That(node, Is.Not.Null);
        node.Show();
        noteType.GetField("HitTime").SetValue(activeNote, 1f);
        noteType.GetField("Node").SetValue(activeNote, node);
        IList activeNotes = (IList)typeof(MusicBoxPuzzlePopup).GetField("activeNotes", PrivateInstance).GetValue(popup);
        activeNotes.Add(activeNote);
        SetField(popup, "elapsedTime", 2f);
        SetField(popup, "exitTravelDuration", 1f);
    }

    private static void SetField(object target, string name, object value)
    {
        FieldInfo field = target.GetType().GetField(name, PrivateInstance);
        Assert.That(field, Is.Not.Null, target.GetType().Name + "." + name);
        field.SetValue(target, value);
    }

    private static void Invoke(object target, string methodName)
    {
        MethodInfo method = target.GetType().GetMethod(methodName, PrivateInstance);
        Assert.That(method, Is.Not.Null, target.GetType().Name + "." + methodName);
        method.Invoke(target, null);
    }

    private sealed class PopupRunner : IPuzzleRunner
    {
        private readonly MusicBoxPuzzlePopup popup;
        private PuzzleController controller;

        public PopupRunner(MusicBoxPuzzlePopup popup)
        {
            this.popup = popup;
        }

        public bool CanOpen(PuzzleContext context) => true;

        public bool Open(PuzzleContext context)
        {
            controller = context.Controller;
            popup.gameObject.SetActive(true);
            popup.InitializePuzzle(controller);
            popup.Hidden += HandleHidden;
            return true;
        }

        public void Close(PuzzleContext context)
        {
            popup.Close();
        }

        private void HandleHidden(PuzzlePopupBase hidden)
        {
            hidden.Hidden -= HandleHidden;
            controller.NotifyRunnerClosed(this);
        }
    }

    private sealed class NoUiRunner : IPuzzleRunner
    {
        public bool CanOpen(PuzzleContext context) => true;
        public bool Open(PuzzleContext context) => true;
        public void Close(PuzzleContext context) => context.Controller.NotifyRunnerClosed(this);
    }
}
