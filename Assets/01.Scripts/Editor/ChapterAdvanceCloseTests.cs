using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

[Category("CH1")]
public sealed class ChapterAdvanceCloseTests
{
    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
    private ChapterOneFlowTestFixture fixture;
    private GameManager manager;
    private PuzzleController puzzle;
    private DeferredCloseRunner runner;
    private ChapterDefinition chapter;
    private ChapterDefinition nextChapter;
    private IEnumerator transition;

    [SetUp]
    public void SetUp()
    {
        fixture = new ChapterOneFlowTestFixture();
        manager = fixture.SceneFlow.gameObject.AddComponent<GameManager>();
        typeof(GameManager).GetField("<Instance>k__BackingField", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, manager);
        manager.SetState(GameState.Playing);
        puzzle = fixture.Puzzle("attic_door");
        puzzle.SetAvailable();
        runner = new DeferredCloseRunner();
        typeof(PuzzleController).GetField("runner", PrivateInstance).SetValue(puzzle, runner);
        chapter = ScriptableObject.CreateInstance<ChapterDefinition>();
        nextChapter = ScriptableObject.CreateInstance<ChapterDefinition>();
    }

    [TearDown]
    public void TearDown()
    {
        (transition as System.IDisposable)?.Dispose();
        Object.DestroyImmediate(chapter);
        Object.DestroyImmediate(nextChapter);
        fixture?.Dispose();
    }

    [TestCase(false)]
    [TestCase(true)]
    public void Advance_WaitsForPopupHiddenBeforeCutscene(bool automaticClose)
    {
        SerializedObject definition = new SerializedObject(puzzle.Definition);
        definition.FindProperty("autoClosePopupOnComplete").boolValue = automaticClose;
        definition.ApplyModifiedPropertiesWithoutUndo();
        Assert.That(puzzle.OpenPuzzle(null), Is.True);
        puzzle.CompletePuzzle();
        BeginTransition();
        Assert.That(transition.MoveNext(), Is.True);
        Assert.That(transition.MoveNext(), Is.True);
        Assert.That(transition.Current, Is.Null, "No fade or scene load may start while the puzzle is open.");
        Assert.That(manager.CurrentState, Is.EqualTo(GameState.Puzzle));
        Assert.That(runner.CloseRequested, Is.False);
        puzzle.ClosePuzzle();
        Assert.That(transition.MoveNext(), Is.True);
        Assert.That(transition.Current, Is.Null, "A close request must still wait for the runner's hidden notification.");
        Assert.That(manager.CurrentState, Is.EqualTo(GameState.Puzzle));
        puzzle.NotifyRunnerClosed(runner);
        Assert.That(transition.MoveNext(), Is.True);
        Assert.That(manager.CurrentState, Is.EqualTo(GameState.Cutscene));
        Assert.That(transition.Current, Is.InstanceOf<IEnumerator>());
    }

    [Test]
    public void Advance_WithoutAnOpenPuzzleCanStartTransition()
    {
        BeginTransition();
        Assert.That(transition.MoveNext(), Is.True);
        Assert.That(transition.MoveNext(), Is.True);
        Assert.That(manager.CurrentState, Is.EqualTo(GameState.Cutscene));
    }

    private void BeginTransition()
    {
        transition = (IEnumerator)typeof(SceneFlowManager).GetMethod("AdvanceChapterRoutine", PrivateInstance)
            .Invoke(fixture.SceneFlow, new object[] { chapter, nextChapter, "Chap_02" });
    }

    private sealed class DeferredCloseRunner : IPuzzleRunner
    {
        public bool CloseRequested { get; private set; }
        public bool CanOpen(PuzzleContext context) => true;
        public bool Open(PuzzleContext context) => true;
        public void Close(PuzzleContext context) => CloseRequested = true;
    }
}
