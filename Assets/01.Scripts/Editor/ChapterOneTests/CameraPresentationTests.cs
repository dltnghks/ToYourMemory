using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Unity.Cinemachine;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

[Category("CH1")]
public sealed class CameraPresentationTests
{
    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
    private readonly Dictionary<FieldInfo, object> savedFields = new Dictionary<FieldInfo, object>();
    private Dictionary<Type, Delegate> subscribers;
    private Dictionary<Type, Delegate> savedSubscribers;
    private GameObject root;
    private GameManager game;
    private CameraFocusPresentation focus;
    private CameraPresentationDirector director;
    private PuzzleController puzzle;
    private PuzzleCameraPresentation cue;
    private PuzzleInteractable interaction;
    private Transform target;
    private Transform pose;
    private Transform sebastian;
    private DialogueGroupAsset dialogue;
    private float previousTimeScale;
    private TestRunner runner;

    [SetUp]
    public void SetUp()
    {
        previousTimeScale = Time.timeScale;
        foreach (FieldInfo field in typeof(GameServices).GetFields(BindingFlags.Static | BindingFlags.NonPublic))
        {
            SaveAndSet(field, null);
        }
        SaveAndSet(typeof(GameManager).GetField("<Instance>k__BackingField", BindingFlags.Static | BindingFlags.NonPublic), null);
        SaveAndSet(typeof(PuzzleController).GetField("activePuzzle", BindingFlags.Static | BindingFlags.NonPublic), null);
        SaveAndSet(typeof(PuzzleController).GetField("pendingPuzzle", BindingFlags.Static | BindingFlags.NonPublic), null);
        subscribers = (Dictionary<Type, Delegate>)typeof(EventBus).GetField("Subscribers", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
        savedSubscribers = new Dictionary<Type, Delegate>(subscribers);
        subscribers.Clear();

        root = new GameObject("CameraPresentationTests");
        root.transform.position = Vector3.one * 6000f;
        GameObject managerObject = Child("InactiveManager");
        managerObject.SetActive(false);
        game = managerObject.AddComponent<GameManager>();
        typeof(GameManager).GetField("<Instance>k__BackingField", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, game);
        game.SetState(GameState.Playing);

        GameObject cameraObject = Child("Camera");
        cameraObject.AddComponent<CinemachineCamera>();
        focus = cameraObject.AddComponent<CameraFocusPresentation>();
        director = root.AddComponent<CameraPresentationDirector>();
        Set(director, "focusCamera", focus);
        sebastian = Child("Sebastian").transform;
        Set(director, "sebastian", sebastian);
        Invoke(director, "OnEnable");

        GameObject prop = Child("Puzzle");
        puzzle = prop.AddComponent<PuzzleController>();
        runner = new TestRunner();
        Set(puzzle, "runner", runner);
        cue = prop.AddComponent<PuzzleCameraPresentation>();
        interaction = prop.AddComponent<PuzzleInteractable>();
        interaction.SetPuzzleController(puzzle);
        target = Child("Focus").transform;
        pose = Child("Pose").transform;
        pose.position += Vector3.back;
        Set(cue, "cameraPose", pose);
        Set(cue, "focusTarget", target);
        Set(cue, "director", director);
        dialogue = ScriptableObject.CreateInstance<DialogueGroupAsset>();
        Set(director, "featuredDialogues", new[] { dialogue });
    }

    [TearDown]
    public void TearDown()
    {
        Invoke(cue, "OnDisable");
        Invoke(director, "OnDisable");
        Object.DestroyImmediate(root);
        Object.DestroyImmediate(dialogue);
        subscribers.Clear();
        foreach (KeyValuePair<Type, Delegate> pair in savedSubscribers)
        {
            subscribers.Add(pair.Key, pair.Value);
        }
        foreach (KeyValuePair<FieldInfo, object> pair in savedFields)
        {
            pair.Key.SetValue(null, pair.Value);
        }
        savedFields.Clear();
        Time.timeScale = previousTimeScale;
    }

    [Test]
    public void Entry_PreviewsBeforeOpeningAndRestoresPlayingOnClose()
    {
        interaction.PointerInteract(null);
        Assert.That(puzzle.IsPuzzleOpen, Is.False);
        Assert.That(game.CurrentState, Is.EqualTo(GameState.Cutscene));
        Tick(0.5f);
        Assert.That(puzzle.IsPuzzleOpen, Is.True);
        Assert.That(game.CurrentState, Is.EqualTo(GameState.Puzzle));

        puzzle.ClosePuzzle();
        Invoke(cue, "Update");
        Assert.That(game.CurrentState, Is.EqualTo(GameState.Cutscene));
        Tick(0.4f);

        Assert.That(game.CurrentState, Is.EqualTo(GameState.Playing));
        Assert.That(director.IsPresenting, Is.False);
        Assert.That(focus.Weight, Is.Zero);
    }

    [Test]
    public void Reentry_DoesNotRepeatThePreview()
    {
        interaction.PointerInteract(null);
        Tick(0.5f);
        puzzle.ClosePuzzle();
        Invoke(cue, "Update");
        Tick(0.4f);
        interaction.PointerInteract(null);
        Assert.That(puzzle.IsPuzzleOpen, Is.True);
        Assert.That(director.IsPresenting, Is.False);
    }

    [Test]
    public void DirectRequest_UsesTheSamePreviewAndReportsActualOpenOnce()
    {
        int callbacks = 0;
        bool success = false;
        Assert.That(puzzle.RequestOpenPuzzle(null, opened => { callbacks++; success = opened; }), Is.True);
        Assert.That(puzzle.IsOpenPending, Is.True);
        Assert.That(puzzle.IsPuzzleOpen, Is.False);
        Assert.That(callbacks, Is.Zero);
        Assert.That(puzzle.RequestOpenPuzzle(null), Is.False, "A pending request must not duplicate entry.");
        Assert.That(puzzle.OpenPuzzle(null), Is.False, "Immediate entry must not bypass a reserved preview.");
        Tick(0.5f);
        Assert.That(callbacks, Is.EqualTo(1));
        Assert.That(success, Is.True);
        Assert.That(puzzle.IsOpenPending, Is.False);
        Assert.That(puzzle.IsPuzzleOpen, Is.True);
        Assert.That(runner.Opens, Is.EqualTo(1));
    }

    [Test]
    public void OtherPuzzle_CannotOpenWhileAPreviewIsReserved()
    {
        puzzle.RequestOpenPuzzle(null);
        PuzzleController other = Child("OtherPuzzle").AddComponent<PuzzleController>();
        Set(other, "runner", new TestRunner());
        Assert.That(other.CanOpenPuzzle(null), Is.False);
        Assert.That(other.RequestOpenPuzzle(null), Is.False);
        Assert.That(other.OpenPuzzle(null), Is.False);
        Assert.That(other.IsPuzzleOpen, Is.False);
    }

    [Test]
    public void ClosePendingRequest_CancelsCallbackAndReleasesTheReservation()
    {
        int callbacks = 0;
        puzzle.RequestOpenPuzzle(null, opened => { callbacks++; Assert.That(opened, Is.False); });
        puzzle.ClosePuzzle();
        Tick(0.5f);
        Assert.That(callbacks, Is.EqualTo(1));
        Assert.That(runner.Opens, Is.Zero);
        Assert.That(puzzle.IsOpenPending, Is.False);
        Assert.That(director.IsPresenting, Is.False);
        Assert.That(game.CurrentState, Is.EqualTo(GameState.Playing));
        Assert.That(puzzle.RequestOpenPuzzle(null), Is.True, "Cancellation must permit another entry attempt.");
    }

    [Test]
    public void RequirementsChangingDuringPreview_AreRecheckedBeforeOpening()
    {
        bool? success = null;
        puzzle.RequestOpenPuzzle(null, opened => success = opened);
        puzzle.SetLocked();
        Tick(0.5f);
        Tick(0.4f);
        Assert.That(success, Is.False);
        Assert.That(runner.Opens, Is.Zero);
        Assert.That(puzzle.IsOpenPending, Is.False);
        Assert.That(game.CurrentState, Is.EqualTo(GameState.Playing));
    }

    [Test]
    public void SequenceSubcontroller_UsesItsParentPresentation()
    {
        GameObject child = Child("SequenceController");
        child.transform.SetParent(cue.transform, false);
        PuzzleController nested = child.AddComponent<PuzzleController>();
        TestRunner nestedRunner = new TestRunner();
        Set(nested, "runner", nestedRunner);
        Assert.That(nested.RequestOpenPuzzle(null), Is.True);
        Assert.That(director.IsOwnedBy(cue), Is.True);
        Tick(0.5f);
        Assert.That(nested.IsPuzzleOpen, Is.True);
        Assert.That(nestedRunner.Opens, Is.EqualTo(1));
        nested.ClosePuzzle();
    }

    [TestCase(false)]
    [TestCase(true)]
    public void AutoSequence_OpensNextPuzzleDuringCameraReturnWithoutKeepingTheInputLock(bool cameraUpdateBeforeSequence)
    {
        GameObject child = Child("NextSequencePuzzle");
        child.transform.SetParent(cue.transform, false);
        PuzzleController next = child.AddComponent<PuzzleController>();
        Set(next, "runner", new TestRunner());
        PuzzleSequenceController sequence = cue.gameObject.AddComponent<PuzzleSequenceController>();
        Set(sequence, "puzzleInteractable", interaction);

        interaction.PointerInteract(null);
        Tick(0.5f);
        Assert.That(puzzle.IsPuzzleOpen, Is.True);
        IEnumerator transition = (IEnumerator)typeof(PuzzleSequenceController)
            .GetMethod("TransitionToNextPuzzle", PrivateInstance)
            .Invoke(sequence, new object[] { puzzle, next, null, true });
        Assert.That(transition.MoveNext(), Is.True);
        puzzle.ClosePuzzle();
        if (cameraUpdateBeforeSequence)
        {
            Invoke(cue, "Update");
        }

        Assert.That(transition.MoveNext(), Is.False);
        Assert.That(next.IsPuzzleOpen, Is.True);
        Assert.That(game.CurrentState, Is.EqualTo(GameState.Puzzle));
        Assert.That(typeof(PuzzleController).GetField("stateBeforePuzzle", PrivateInstance).GetValue(next), Is.EqualTo(GameState.Playing));
        Assert.That(director.IsPresenting, Is.True, "The normal camera return blend continues during the next popup.");
        Tick(0.4f);
        Assert.That(game.CurrentState, Is.EqualTo(GameState.Puzzle));
        next.ClosePuzzle();
        Assert.That(game.CurrentState, Is.EqualTo(GameState.Playing));
        Assert.That(director.IsPresenting, Is.False);
    }

    [Test]
    public void SequenceHandoff_DoesNotCancelAnotherCameraOwner()
    {
        GameObject otherOwner = Child("OtherCameraOwner");
        Assert.That(director.TryFocus(otherOwner, pose.position, target, 45f), Is.True);
        Assert.That(game.CurrentState, Is.EqualTo(GameState.Cutscene));

        cue.PrepareForNextPuzzle(puzzle);

        Assert.That(director.IsOwnedBy(otherOwner), Is.True);
        Assert.That(game.CurrentState, Is.EqualTo(GameState.Cutscene));
    }

    [Test]
    public void SequenceHandoff_DoesNotOverrideExternalPause()
    {
        interaction.PointerInteract(null);
        Tick(0.5f);
        puzzle.ClosePuzzle();
        Invoke(cue, "Update");
        game.SetState(GameState.Paused);

        cue.PrepareForNextPuzzle(puzzle);

        Assert.That(game.CurrentState, Is.EqualTo(GameState.Paused));
        Assert.That(Time.timeScale, Is.Zero);
        Assert.That(director.IsOwnedBy(cue), Is.True);
        game.SetState(GameState.Cutscene);
        Tick(0.4f);
        Assert.That(game.CurrentState, Is.EqualTo(GameState.Playing), "The camera must still release its own lock after an external pause ends.");
    }

    [TestCase(PuzzleState.Solved)]
    [TestCase(PuzzleState.Completed)]
    [TestCase(PuzzleState.Rewarded)]
    public void CompletionWithoutEntry_DoesNotMoveCamera(PuzzleState state)
    {
        game.SetState(GameState.Paused);
        Set(puzzle, "state", state);
        EventBus.Publish(new PuzzleStateChangedEvent(puzzle, PuzzleState.Available, state));
        Invoke(cue, "Update");
        Assert.That(director.IsPresenting, Is.False);
        game.SetState(GameState.Playing);
        Invoke(cue, "Update");
        Tick(1f);
        Assert.That(director.IsPresenting, Is.False, "Completion must not queue a zoom after UI closes.");
        Assert.That(focus.Weight, Is.Zero);
        Assert.That(game.CurrentState, Is.EqualTo(GameState.Playing));
    }

    [Test]
    public void CompletionAfterClosing_DoesNotStartAnotherPreview()
    {
        interaction.PointerInteract(null);
        Tick(0.5f);
        puzzle.ClosePuzzle();
        Invoke(cue, "Update");
        Tick(0.4f);
        puzzle.CompletePuzzle();
        Invoke(cue, "Update");
        Tick(1f);
        Assert.That(director.IsPresenting, Is.False);
        Assert.That(focus.Weight, Is.Zero);
    }

    [Test]
    public void LockedPuzzle_DoesNotStartACameraOrConsumeTheClick()
    {
        puzzle.SetLocked();
        Assert.That(cue.TryPresentEntry(puzzle, null, () => Assert.Fail("Must not open.")), Is.False);
        Assert.That(director.IsPresenting, Is.False);
        Assert.That(game.CurrentState, Is.EqualTo(GameState.Playing));
    }

    [Test]
    public void RepeatedClicksDuringEntry_OpenOnlyOnce()
    {
        interaction.PointerInteract(null);
        interaction.PointerInteract(null);
        Tick(0.5f);
        Assert.That(runner.Opens, Is.EqualTo(1));
    }

    [Test]
    public void FailedOpen_ReturnsAndAllowsAnotherPreview()
    {
        runner.AcceptOpen = false;
        interaction.PointerInteract(null);
        Tick(0.5f);
        Tick(0.4f);
        Assert.That(director.IsPresenting, Is.False);
        Assert.That(game.CurrentState, Is.EqualTo(GameState.Playing));
        runner.AcceptOpen = true;
        interaction.PointerInteract(null);
        Assert.That(director.IsPresenting, Is.True);
        Tick(0.5f);
        Assert.That(puzzle.IsPuzzleOpen, Is.True);
    }

    [Test]
    public void Completion_ClosesWithoutARevealHold()
    {
        interaction.PointerInteract(null);
        Tick(0.5f);
        puzzle.CompletePuzzle();
        Invoke(cue, "Update");
        Assert.That(puzzle.IsPuzzleOpen, Is.True);
        Assert.That(game.CurrentState, Is.EqualTo(GameState.Puzzle));
        puzzle.ClosePuzzle();
        Invoke(cue, "Update");
        Assert.That(game.CurrentState, Is.EqualTo(GameState.Cutscene));
        Tick(0.1f);
        Assert.That(focus.Weight, Is.LessThan(1f), "Closing must begin the normal return without a completion hold.");
        Tick(0.3f);
        Assert.That(director.IsPresenting, Is.False);
        Assert.That(game.CurrentState, Is.EqualTo(GameState.Playing));
        Invoke(cue, "Update");
        Assert.That(director.IsPresenting, Is.False, "Completion must not start another zoom.");
    }

    [Test]
    public void CompletionDuringDialogue_DoesNotReplaceDialogueFocus()
    {
        EventBus.Publish(new DialogueStartedEvent(7, dialogue));
        Tick(0.5f);
        puzzle.CompletePuzzle();
        Invoke(cue, "Update");
        Assert.That(director.IsOwnedBy(director), Is.True);
        EventBus.Publish(new DialogueEndedEvent(7, dialogue, DialogueEndReason.Completed));
        Tick(0.4f);
        Invoke(cue, "Update");
        Assert.That(director.IsPresenting, Is.False);
        Assert.That(focus.Weight, Is.Zero);
    }

    [TestCase(PuzzleState.Solved)]
    [TestCase(PuzzleState.Completed)]
    [TestCase(PuzzleState.Rewarded)]
    public void RestoredCompletion_DoesNotReplayAReveal(PuzzleState state)
    {
        Set(puzzle, "state", state);
        Invoke(cue, "Update");
        Assert.That(director.IsPresenting, Is.False);
    }

    [Test]
    public void DisableDuringPreview_CancelsCallbackAndReleasesInput()
    {
        interaction.PointerInteract(null);
        Invoke(cue, "OnDisable");
        Tick(1f);
        Assert.That(runner.Opens, Is.Zero);
        Assert.That(puzzle.IsOpenPending, Is.False);
        Assert.That(game.CurrentState, Is.EqualTo(GameState.Playing));
        Assert.That(focus.Weight, Is.Zero);
    }

    [Test]
    public void PauseOwnedByAnotherSystem_IsNotOverwrittenOnCancellation()
    {
        interaction.PointerInteract(null);
        game.SetState(GameState.Paused);
        director.Cancel(cue);
        Assert.That(game.CurrentState, Is.EqualTo(GameState.Paused));
        Assert.That(Time.timeScale, Is.Zero);
    }

    [Test]
    public void DestroyedRequester_ReleasesEvenBeforeTheFirstRenderedFrame()
    {
        GameObject requester = Child("TransientOwner");
        director.TryFocus(requester, pose.position, target, 45f);
        Object.DestroyImmediate(requester);
        Invoke(director, "Update");
        Assert.That(game.CurrentState, Is.EqualTo(GameState.Playing));
        Assert.That(director.IsPresenting, Is.False);
    }

    [Test]
    public void DisabledCamera_ReleasesPresentationInput()
    {
        director.TryFocus(cue, pose.position, target, 45f);
        focus.enabled = false;
        Invoke(director, "Update");
        Assert.That(game.CurrentState, Is.EqualTo(GameState.Playing));
        Assert.That(director.IsPresenting, Is.False);
        Assert.That(focus.Weight, Is.Zero);
    }

    [Test]
    public void FeaturedDialogue_MatchesSessionAndDoesNotReplay()
    {
        EventBus.Publish(new DialogueStartedEvent(7, dialogue));
        Assert.That(director.IsOwnedBy(director), Is.True);
        Tick(0.5f);
        EventBus.Publish(new DialogueEndedEvent(8, dialogue, DialogueEndReason.Completed));
        Assert.That(director.IsPresenting, Is.True);
        EventBus.Publish(new DialogueEndedEvent(7, dialogue, DialogueEndReason.Completed));
        Tick(0.4f);
        Assert.That(director.IsPresenting, Is.False);
        EventBus.Publish(new DialogueStartedEvent(9, dialogue));
        Assert.That(director.IsPresenting, Is.False);
    }

    [Test]
    public void FeaturedDialogue_UsesAuthoredCameraPoseAndLensEvenWithNearbyPlayer()
    {
        Transform player = Child("NearbyPlayer").transform;
        player.position = sebastian.position + new Vector3(0.2f, 0f, 0.1f);
        Set(director, "player", player);
        pose.position = root.transform.position + new Vector3(3f, 2f, -4f);
        pose.rotation = Quaternion.Euler(12f, 37f, 24f);
        Camera authoredCamera = pose.gameObject.AddComponent<Camera>();
        authoredCamera.fieldOfView = 83f;
        authoredCamera.enabled = false;
        Set(director, "dialogueCameraPose", pose);

        EventBus.Publish(new DialogueStartedEvent(11, dialogue));
        Tick(0.5f);

        Assert.That(director.IsOwnedBy(director), Is.True);
        Assert.That(authoredCamera.enabled, Is.False, "The authored camera is a pose and lens reference.");
        Assert.That(Vector3.Distance(focus.Position, pose.position), Is.LessThan(0.001f));
        Assert.That(focus.FocusTarget, Is.Not.Null);
        Vector3 focusOffset = focus.FocusTarget.position - pose.position;
        Assert.That(Vector3.Angle(focusOffset, pose.forward), Is.LessThan(0.1f));
        Assert.That(focusOffset.magnitude, Is.GreaterThanOrEqualTo(Vector3.Distance(pose.position, sebastian.position) - 0.13f),
            "The focus segment must reach the subject so it can detect intervening walls.");
        Assert.That(Vector3.Distance(focus.UpDirection, pose.up), Is.LessThan(0.001f));
        Assert.That(focus.FieldOfView, Is.EqualTo(83f).Within(0.001f));

        CameraState state = CameraState.Default;
        state.RawPosition = root.transform.position + Vector3.back * 2f;
        CameraState shot = Evaluate(state);
        Assert.That(Vector3.Distance(shot.GetFinalPosition(), pose.position), Is.LessThan(0.002f));
        Assert.That(Quaternion.Angle(shot.GetFinalOrientation(), pose.rotation), Is.LessThan(0.1f));
        Assert.That(shot.Lens.FieldOfView, Is.EqualTo(83f).Within(0.001f));
    }

    [Test]
    public void FeaturedDialogue_AuthoredPoseAvoidsWallBetweenCameraAndSubject()
    {
        pose.position = root.transform.position + Vector3.back * 4f;
        pose.rotation = Quaternion.identity;
        Set(director, "dialogueCameraPose", pose);
        GameObject wallObject = new GameObject("DialogueWall");
        try
        {
            BoxCollider wall = wallObject.AddComponent<BoxCollider>();
            wall.transform.position = pose.position + Vector3.forward * 2.5f;
            wall.size = new Vector3(2f, 2f, 0.1f);
            Physics.SyncTransforms();

            EventBus.Publish(new DialogueStartedEvent(13, dialogue));
            Tick(0.5f);

            CameraState state = CameraState.Default;
            state.RawPosition = pose.position;
            CameraState shot = Evaluate(state);
            Assert.That(shot.GetFinalPosition().z, Is.GreaterThan(wall.bounds.max.z + 0.03f),
                "The wall must remain behind the focused camera, even when it is more than one metre from the authored pose.");
            Assert.That(Vector3.Angle(shot.GetFinalOrientation() * Vector3.forward, pose.forward), Is.LessThan(0.1f));
        }
        finally
        {
            Object.DestroyImmediate(wallObject);
        }
    }

    [Test]
    public void FeaturedDialogue_UsesExplicitTargetAndFallbackLensForTransformPose()
    {
        pose.position = root.transform.position + new Vector3(2f, 1f, -3f);
        pose.rotation = Quaternion.Euler(5f, 25f, 15f);
        target.position = root.transform.position + new Vector3(-1f, 1.5f, 2f);
        Assert.That(pose.GetComponent<Camera>(), Is.Null);
        Set(director, "dialogueCameraPose", pose);
        Set(director, "dialogueFocusTarget", target);
        Set(director, "dialogueFieldOfView", 53f);

        EventBus.Publish(new DialogueStartedEvent(12, dialogue));
        Tick(0.5f);

        Assert.That(director.IsOwnedBy(director), Is.True);
        Assert.That(focus.FocusTarget, Is.SameAs(target));
        Assert.That(Vector3.Distance(focus.Position, pose.position), Is.LessThan(0.001f));
        Assert.That(Vector3.Distance(focus.UpDirection, pose.up), Is.LessThan(0.001f));
        Assert.That(focus.FieldOfView, Is.EqualTo(53f).Within(0.001f));

        CameraState state = CameraState.Default;
        state.RawPosition = root.transform.position + Vector3.back * 2f;
        CameraState shot = Evaluate(state);
        Vector3 expectedDirection = (target.position - pose.position).normalized;
        Assert.That(Vector3.Angle(shot.GetFinalOrientation() * Vector3.forward, expectedDirection), Is.LessThan(0.1f));
        Assert.That(shot.Lens.FieldOfView, Is.EqualTo(53f).Within(0.001f));
    }

    [TestCase(DialogueEndReason.Interrupted)]
    [TestCase(DialogueEndReason.Cancelled)]
    public void InterruptedDialogue_ImmediatelyReleasesItsCameraAndInput(DialogueEndReason reason)
    {
        EventBus.Publish(new DialogueStartedEvent(3, dialogue));
        Tick(0.2f);
        EventBus.Publish(new DialogueEndedEvent(3, dialogue, reason));
        Assert.That(focus.Weight, Is.Zero);
        Assert.That(game.CurrentState, Is.EqualTo(GameState.Playing));
    }

    [Test]
    public void DialoguePreemptsEntry_WithoutOpeningAPuzzleBehindTheConversation()
    {
        interaction.PointerInteract(null);
        EventBus.Publish(new DialogueStartedEvent(3, dialogue));
        Tick(0.5f);
        Invoke(cue, "Update");
        Assert.That(runner.Opens, Is.Zero);
        Assert.That(puzzle.IsOpenPending, Is.False);
        Assert.That(director.IsOwnedBy(director), Is.True);
    }

    [Test]
    public void FinalPoseAndLens_ReturnToTheUnmodifiedGameplayState()
    {
        CameraState original = CameraState.Default;
        original.RawPosition = root.transform.position + new Vector3(0f, 0f, -3f);
        original.RawOrientation = Quaternion.Euler(15f, 32f, 0f);
        original.Lens.FieldOfView = 60f;
        director.TryFocus(cue, pose.position, target, 42f);
        Tick(0.5f);
        CameraState shot = Evaluate(original);
        Assert.That(Vector3.Distance(shot.GetFinalPosition(), pose.position), Is.LessThan(0.001f));
        Assert.That(shot.Lens.FieldOfView, Is.EqualTo(42f));
        director.ReturnToGameplay(cue);
        Tick(0.4f);
        CameraState restored = Evaluate(original);
        Assert.That(restored.GetFinalPosition(), Is.EqualTo(original.GetFinalPosition()));
        Assert.That(restored.GetFinalOrientation(), Is.EqualTo(original.GetFinalOrientation()));
        Assert.That(restored.Lens.FieldOfView, Is.EqualTo(60f));
    }

    [Test]
    public void FocusBlend_DoesNotPlaceTheCameraBehindASolidWall()
    {
        BoxCollider wall = Child("Wall").AddComponent<BoxCollider>();
        wall.transform.position = target.position + Vector3.back * 0.5f;
        wall.size = new Vector3(2f, 2f, 0.1f);
        Physics.SyncTransforms();
        director.TryFocus(cue, pose.position, target, 42f);
        Tick(0.5f);
        CameraState state = CameraState.Default;
        state.RawPosition = target.position + Vector3.back * 3f;
        CameraState shot = Evaluate(state);
        Assert.That(shot.GetFinalPosition().z, Is.GreaterThan(wall.bounds.max.z + 0.03f));
    }

    [Test]
    public void AuthoredPrefabs_WireBothPuzzlesAndFeaturedDialogues()
    {
        GameObject map = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/04.Prefabs/Chapter01/CH01_Map.prefab");
        foreach (string name in new[] { "Mirror", "MusicBox" })
        {
            PuzzleCameraPresentation authored = map.transform.Find("Gameplay/" + name).GetComponent<PuzzleCameraPresentation>();
            Assert.That(authored, Is.Not.Null);
            SerializedObject data = new SerializedObject(authored);
            foreach (string field in new[] { "cameraPose", "focusTarget" })
            {
                Assert.That(data.FindProperty(field).objectReferenceValue, Is.Not.Null, name + ": " + field);
            }
        }
        GameObject playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/04.Prefabs/Chapter01/CH01_Player.prefab");
        CameraPresentationDirector authoredDirector = playerPrefab.GetComponent<CameraPresentationDirector>();
        SerializedObject directorData = new SerializedObject(authoredDirector);
        Assert.That(directorData.FindProperty("featuredDialogues").arraySize, Is.EqualTo(4));
        foreach (string field in new[] { "focusCamera", "player", "sebastian" })
        {
            Assert.That(directorData.FindProperty(field).objectReferenceValue, Is.Not.Null, field);
        }
        CinemachineExtension[] extensions = playerPrefab.GetComponentInChildren<CinemachineCamera>(true).GetComponents<CinemachineExtension>();
        Assert.That(extensions.OfType<CameraFocusPresentation>().Count(), Is.EqualTo(1));
        Assert.That(extensions.OfType<CameraMinimumDistanceResolver>().Count(), Is.EqualTo(1));
    }

    [Test]
    public void AuthoredMap_AllThirteenPuzzleControllersHaveAValidPresentation()
    {
        GameObject map = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/04.Prefabs/Chapter01/CH01_Map.prefab");
        PuzzleController[] puzzles = map.GetComponentsInChildren<PuzzleController>(true);
        Assert.That(puzzles.Length, Is.EqualTo(13));
        Assert.That(map.GetComponentsInChildren<PuzzleCameraPresentation>(true).Length, Is.EqualTo(10));
        foreach (PuzzleController controller in puzzles)
        {
            PuzzleCameraPresentation presentation = controller.GetComponentInParent<PuzzleCameraPresentation>(true);
            Assert.That(presentation, Is.Not.Null, controller.PuzzleId);
            SerializedObject data = new SerializedObject(presentation);
            Transform pose = data.FindProperty("cameraPose").objectReferenceValue as Transform;
            Transform target = data.FindProperty("focusTarget").objectReferenceValue as Transform;
            Assert.That(pose, Is.Not.Null, controller.PuzzleId);
            Assert.That(target, Is.Not.Null, controller.PuzzleId);
            Assert.That(Vector3.Distance(pose.position, target.position), Is.GreaterThan(0.3f), controller.PuzzleId);
        }

        foreach (PuzzleCameraPresentation presentation in map.GetComponentsInChildren<PuzzleCameraPresentation>(true))
        {
            Assert.That(presentation.transform.Find("CameraPresentation").Cast<Transform>().Select(child => child.name),
                Is.EquivalentTo(new[] { "CameraPose", "Focus" }), "Only first-entry markers should remain.");
        }
    }

    [TestCase("HeightChart")]
    [TestCase("Polaroid")]
    public void WallMountedFocus_IsOffsetIntoTheRoomInsteadOfInsideTheBackingWall(string name)
    {
        GameObject map = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/04.Prefabs/Chapter01/CH01_Map.prefab");
        Transform owner = map.transform.Find("Gameplay/" + name);
        Transform pose = owner.Find("CameraPresentation/CameraPose");
        Transform target = owner.Find("CameraPresentation/Focus");
        Renderer[] visible = owner.GetComponentsInChildren<Renderer>(true).Where(renderer => renderer.gameObject.activeSelf).ToArray();
        Vector3 visualCenter = visible.Aggregate(Vector3.zero, (sum, renderer) => sum + renderer.bounds.center) / visible.Length;
        Vector3 intoRoom = (pose.position - target.position).normalized;
        Assert.That(Vector3.Dot(target.position - visualCenter, intoRoom), Is.GreaterThan(0.08f),
            "A boom cast starting inside the backing wall would collapse the camera onto its aim point.");
    }

    private CameraState Evaluate(CameraState original)
    {
        object[] arguments = { focus.GetComponent<CinemachineCamera>(), CinemachineCore.Stage.Finalize, original, 0.016f };
        typeof(CameraFocusPresentation).GetMethod("PostPipelineStageCallback", PrivateInstance).Invoke(focus, arguments);
        return (CameraState)arguments[2];
    }

    private void Tick(float seconds) => Invoke(director, "Tick", seconds);
    private static void Set(object instance, string field, object value) => instance.GetType().GetField(field, PrivateInstance).SetValue(instance, value);
    private static void Invoke(object instance, string method, params object[] args) => instance.GetType().GetMethod(method, PrivateInstance).Invoke(instance, args);

    private GameObject Child(string name)
    {
        GameObject child = new GameObject(name);
        child.transform.SetParent(root.transform, false);
        return child;
    }

    private void SaveAndSet(FieldInfo field, object value)
    {
        savedFields.Add(field, field.GetValue(null));
        field.SetValue(null, value);
    }

    private sealed class TestRunner : IPuzzleRunner
    {
        public int Opens { get; private set; }
        public bool AcceptOpen { get; set; } = true;
        public bool CanOpen(PuzzleContext context) => true;
        public bool Open(PuzzleContext context)
        {
            Opens++;
            return AcceptOpen;
        }
        public void Close(PuzzleContext context) => context.Controller.NotifyRunnerClosed(this);
    }
}
