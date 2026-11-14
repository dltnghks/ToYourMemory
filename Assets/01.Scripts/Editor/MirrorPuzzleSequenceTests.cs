using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public sealed class MirrorPuzzleSequenceTests
{
    private const string PuzzleFolder = "Assets/08.ScriptableObjects/Core/ChapterContent/Attic/Puzzle/";
    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
    private ChapterOneFlowTestFixture fixture;
    private GameObject root;
    private PuzzleController cleaning;
    private PuzzleController rotation;
    private PuzzleInteractable interaction;
    private PuzzleSequenceController sequence;

    [SetUp]
    public void SetUp()
    {
        fixture = new ChapterOneFlowTestFixture();
        root = new GameObject("MirrorSequenceTests");
        cleaning = CreateController("Cleaning", "Attic_MirrorCleaning");
        rotation = CreateController("Rotation", "Attic_Mirror");
        interaction = root.AddComponent<PuzzleInteractable>();
        interaction.SetPuzzleController(cleaning);
        sequence = root.AddComponent<PuzzleSequenceController>();
        SerializedObject data = new SerializedObject(sequence);
        SerializedProperty controllers = data.FindProperty("puzzles");
        controllers.arraySize = 2;
        controllers.GetArrayElementAtIndex(0).objectReferenceValue = cleaning;
        controllers.GetArrayElementAtIndex(1).objectReferenceValue = rotation;
        data.FindProperty("puzzleInteractable").objectReferenceValue = interaction;
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(root);
        fixture?.Dispose();
    }

    [Test]
    public void FreshSequence_OpensCleaningAndKeepsRotationLocked()
    {
        InvokeStart();

        Assert.That(interaction.PuzzleController, Is.SameAs(cleaning));
        Assert.That(cleaning.State, Is.EqualTo(PuzzleState.Available));
        Assert.That(rotation.State, Is.EqualTo(PuzzleState.Locked));
    }

    [TestCase(PuzzleState.Completed)]
    [TestCase(PuzzleState.Rewarded)]
    public void SavedCleaningCompletion_ResumesAtRotation(PuzzleState state)
    {
        fixture.PuzzleProgress.SetState(cleaning.PuzzleId, state);
        Invoke(cleaning, "Awake");

        InvokeStart();

        Assert.That(interaction.PuzzleController, Is.SameAs(rotation));
        Assert.That(rotation.State, Is.EqualTo(PuzzleState.Available));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void Transition_ClosesCleaningBeforeOpeningRotationAndPreservesActor(bool openNext)
    {
        InvokeStart();
        GameObject actor = fixture.Sebastian;
        Assert.That(cleaning.OpenPuzzle(actor), Is.True);
        Assert.That(cleaning.ActiveActor, Is.SameAs(actor));
        Assert.That(cleaning.CompletePuzzle(), Is.True);
        IEnumerator transition = (IEnumerator)typeof(PuzzleSequenceController)
            .GetMethod("TransitionToNextPuzzle", PrivateInstance)
            .Invoke(sequence, new object[] { cleaning, rotation, actor, openNext });

        Assert.That(transition.MoveNext(), Is.True);
        Assert.That(rotation.IsPuzzleOpen, Is.False);
        Assert.That(transition.MoveNext(), Is.True);
        Assert.That(cleaning.IsPuzzleOpen, Is.True, "The sequence must respect automatic close timing.");
        cleaning.ClosePuzzle();
        Assert.That(transition.MoveNext(), Is.False);

        Assert.That(cleaning.IsPuzzleOpen, Is.False);
        Assert.That(interaction.PuzzleController, Is.SameAs(rotation));
        Assert.That(rotation.IsPuzzleOpen, Is.EqualTo(openNext));
        Assert.That(rotation.ActiveActor, Is.EqualTo(openNext ? actor : null));

        if (!openNext)
        {
            interaction.PointerInteract(actor);
            Assert.That(rotation.IsPuzzleOpen, Is.True);
            Assert.That(rotation.ActiveActor, Is.SameAs(actor));
        }
    }

    [Test]
    public void AuthoredMaps_UseTwoControllersAndSeparatePopupContent()
    {
        foreach (string path in new[] { "Assets/04.Prefabs/Chapter01/CH01_Map.prefab" })
        {
            GameObject map = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            PuzzleController controller = map.GetComponentsInChildren<PuzzleController>(true)
                .Single(p => p.PuzzleId == "attic_mirror_cleaning");
            PuzzleInteractable interactable = controller.GetComponentInParent<PuzzleInteractable>(true);
            Assert.That(interactable.PuzzleController, Is.SameAs(controller));
            PuzzleSequenceController authoredSequence = interactable.GetComponent<PuzzleSequenceController>();
            SerializedObject data = new SerializedObject(authoredSequence);
            SerializedProperty controllers = data.FindProperty("puzzles");
            Assert.That(controllers.arraySize, Is.EqualTo(2));
            Assert.That(controllers.GetArrayElementAtIndex(0).objectReferenceValue, Is.SameAs(controller));
            PuzzleController finalController = controllers.GetArrayElementAtIndex(1).objectReferenceValue as PuzzleController;
            Assert.That(finalController.PuzzleId, Is.EqualTo("attic_mirror"));
            Assert.That(data.FindProperty("autoOpenNextPuzzle").boolValue, Is.True);
            Assert.That(controller.Definition.AutoClosePopupOnComplete, Is.True);
            Assert.That(controller.Definition.Rewards, Is.Empty);
            Assert.That(controller.Definition.PopupPrefab, Is.TypeOf<MirrorCleaningPuzzlePopup>());
            Assert.That(finalController.Definition.PopupPrefab, Is.TypeOf<MirrorPuzzlePopup>());
            Assert.That(controller.Definition.PopupPrefab.GetComponentsInChildren<Camera>(true), Is.Empty);
            Assert.That(finalController.Definition.PopupPrefab.GetComponentsInChildren<MirrorStainTarget>(true), Is.Empty);
            Assert.That(finalController.Definition.PopupPrefab.GetComponent<PuzzleItemUseController>(), Is.Null);
        }
    }

    private PuzzleController CreateController(string name, string definition)
    {
        GameObject child = new GameObject(name);
        child.transform.SetParent(root.transform);
        PuzzleController controller = child.AddComponent<PuzzleController>();
        SerializedObject data = new SerializedObject(controller);
        data.FindProperty("definition").objectReferenceValue = AssetDatabase.LoadAssetAtPath<PuzzleDefinition>(PuzzleFolder + definition + ".asset");
        data.ApplyModifiedPropertiesWithoutUndo();
        typeof(PuzzleController).GetField("runner", PrivateInstance).SetValue(controller, new TestRunner());
        Invoke(controller, "Awake");
        return controller;
    }

    private void InvokeStart()
    {
        Invoke(sequence, "Start");
    }

    private static void Invoke(Object target, string method)
    {
        target.GetType().GetMethod(method, PrivateInstance).Invoke(target, null);
    }

    private sealed class TestRunner : IPuzzleRunner
    {
        public bool CanOpen(PuzzleContext context) => true;
        public bool Open(PuzzleContext context) => true;

        public void Close(PuzzleContext context)
        {
            context.Controller.NotifyRunnerClosed(this);
        }
    }
}
