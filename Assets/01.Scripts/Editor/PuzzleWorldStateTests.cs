using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public sealed class PuzzleWorldStateTests
{
    private GameObject root;
    private PuzzleController controller;
    private PuzzleWorldState worldState;
    private GameObject before;
    private GameObject after;

    [SetUp]
    public void SetUp()
    {
        root = new GameObject("PuzzleWorldStateTests");
        controller = root.AddComponent<PuzzleController>();
        worldState = root.AddComponent<PuzzleWorldState>();
        before = new GameObject("Before");
        after = new GameObject("After");
        before.transform.SetParent(root.transform);
        after.transform.SetParent(root.transform);
        SerializedObject settings = new SerializedObject(worldState);
        settings.FindProperty("puzzleController").objectReferenceValue = controller;
        SetArray(settings, "beforeCompletionObjects", before);
        SetArray(settings, "afterCompletionObjects", after);
        settings.ApplyModifiedPropertiesWithoutUndo();
        Invoke(worldState, "OnEnable");
        Invoke(worldState, "Start");
    }

    [TearDown]
    public void TearDown()
    {
        Invoke(worldState, "OnDisable");
        Object.DestroyImmediate(root);
    }

    [Test]
    public void CompletionAndReset_SwitchTheWorldObjects()
    {
        Assert.IsTrue(before.activeSelf);
        Assert.IsFalse(after.activeSelf);

        controller.CompletePuzzle();

        Assert.IsFalse(before.activeSelf);
        Assert.IsTrue(after.activeSelf);

        controller.ResetProgressToAvailable();

        Assert.IsTrue(before.activeSelf);
        Assert.IsFalse(after.activeSelf);
    }

    [TestCase(PuzzleState.Solved)]
    [TestCase(PuzzleState.Completed)]
    [TestCase(PuzzleState.Rewarded)]
    public void ExistingCompletion_RestoresTheWorldWithoutAnotherCompletionEvent(PuzzleState state)
    {
        SetState(controller, state);

        worldState.RefreshState();

        Assert.IsFalse(before.activeSelf);
        Assert.IsTrue(after.activeSelf);
    }

    [Test]
    public void SolvedPuzzle_UpdatesItsAppearanceButKeepsInteractionUntilPickup()
    {
        Light interaction = root.AddComponent<Light>();
        SerializedObject settings = new SerializedObject(worldState);
        SetArray(settings, "disableOnCompletion", interaction);
        settings.ApplyModifiedPropertiesWithoutUndo();
        SetState(controller, PuzzleState.Solved);

        worldState.RefreshState();

        Assert.IsFalse(before.activeSelf);
        Assert.IsTrue(after.activeSelf);
        Assert.IsTrue(interaction.enabled);
        controller.CompletePuzzle();
        Assert.IsFalse(interaction.enabled);
    }

    [Test]
    public void RewardPending_KeepsTheObjectUntilTheRewardIsClaimed()
    {
        SerializedObject settings = new SerializedObject(worldState);
        settings.FindProperty("waitForReward").boolValue = true;
        settings.ApplyModifiedPropertiesWithoutUndo();

        controller.CompletePuzzle();

        Assert.IsTrue(before.activeSelf);
        Assert.IsFalse(after.activeSelf);

        SetState(controller, PuzzleState.Rewarded);
        worldState.RefreshState();

        Assert.IsFalse(before.activeSelf);
        Assert.IsTrue(after.activeSelf);
    }

    [Test]
    public void ReenabledObserver_CatchesCompletionWhileItWasDisabled()
    {
        Invoke(worldState, "OnDisable");
        controller.CompletePuzzle();
        Assert.IsTrue(before.activeSelf);

        Invoke(worldState, "OnEnable");

        Assert.IsFalse(before.activeSelf);
        Assert.IsTrue(after.activeSelf);
    }

    [Test]
    public void AnotherPuzzleCompletion_DoesNotChangeThisWorldObject()
    {
        GameObject other = new GameObject("OtherPuzzle");
        try
        {
            other.AddComponent<PuzzleController>().CompletePuzzle();
            Assert.IsTrue(before.activeSelf);
            Assert.IsFalse(after.activeSelf);
        }
        finally
        {
            Object.DestroyImmediate(other);
        }
    }

    [Test]
    public void CompletedPrerequisite_UnlocksTargetsWithoutResettingTheirProgress()
    {
        PuzzleCompletionUnlocks unlocks = root.AddComponent<PuzzleCompletionUnlocks>();
        GameObject targetObject = new GameObject("TargetPuzzle");
        try
        {
            PuzzleController target = targetObject.AddComponent<PuzzleController>();
            SetState(target, PuzzleState.Locked);
            SerializedObject settings = new SerializedObject(unlocks);
            settings.FindProperty("prerequisite").objectReferenceValue = controller;
            SetArray(settings, "puzzles", target);
            settings.ApplyModifiedPropertiesWithoutUndo();
            controller.CompletePuzzle();

            unlocks.RefreshState();
            Assert.AreEqual(PuzzleState.Available, target.State);

            target.CompletePuzzle();
            unlocks.RefreshState();
            Assert.AreEqual(PuzzleState.Completed, target.State);
        }
        finally
        {
            Object.DestroyImmediate(targetObject);
        }
    }

    [Test]
    public void SavedSequenceCompletion_SelectsAndUnlocksTheNextPuzzle()
    {
        GameObject secondObject = new GameObject("SecondPuzzle");
        secondObject.transform.SetParent(root.transform);
        PuzzleController second = secondObject.AddComponent<PuzzleController>();
        PuzzleInteractable interaction = root.AddComponent<PuzzleInteractable>();
        PuzzleSequenceController sequence = root.AddComponent<PuzzleSequenceController>();
        SerializedObject settings = new SerializedObject(sequence);
        SerializedProperty puzzles = settings.FindProperty("puzzles");
        puzzles.arraySize = 2;
        puzzles.GetArrayElementAtIndex(0).objectReferenceValue = controller;
        puzzles.GetArrayElementAtIndex(1).objectReferenceValue = second;
        settings.FindProperty("puzzleInteractable").objectReferenceValue = interaction;
        settings.ApplyModifiedPropertiesWithoutUndo();
        SetState(controller, PuzzleState.Rewarded);
        SetState(second, PuzzleState.Locked);

        Invoke(sequence, "Start");

        Assert.AreEqual(PuzzleState.Available, second.State);
        Assert.AreSame(second, interaction.PuzzleController);
    }

    private static void SetArray(SerializedObject settings, string field, Object value)
    {
        SerializedProperty property = settings.FindProperty(field);
        property.arraySize = 1;
        property.GetArrayElementAtIndex(0).objectReferenceValue = value;
    }

    private static void SetState(PuzzleController puzzle, PuzzleState state)
    {
        SerializedObject settings = new SerializedObject(puzzle);
        settings.FindProperty("state").enumValueIndex = (int)state;
        settings.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void Invoke(object instance, string method)
    {
        instance.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(instance, null);
    }
}
