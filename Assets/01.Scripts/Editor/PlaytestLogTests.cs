using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed class PlaytestLogTests
{
    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

    [Test]
    public void Session_WritesIndependentJsonLinesWithOrderedIdsAndEscapedKoreanText()
    {
        StringWriter writer = new StringWriter();
        using (PlaytestLogSession session = new PlaytestLogSession(writer, "test-session"))
        {
            Assert.That(session.TryWrite(new PlaytestLogEntry { eventName = "item_acquired", itemId = "ladder", reason = "사다리\n\"획득\"" }), Is.True);
            Assert.That(session.TryWrite(new PlaytestLogEntry { eventName = "test_marker" }), Is.True);
            session.Flush();
            PlaytestLogEntry[] entries = Read(writer);
            Assert.That(entries, Has.Length.EqualTo(2));
            Assert.That(entries.Select(entry => entry.sequence), Is.EqualTo(new long[] { 1, 2 }));
            Assert.That(entries.All(entry => entry.sessionId == "test-session" && entry.schemaVersion == 1), Is.True);
            Assert.That(entries[0].reason, Is.EqualTo("사다리\n\"획득\""));
        }
    }

    [Test]
    public void Session_StopsAtSizeLimitWithoutWritingPartialRecords()
    {
        StringWriter writer = new StringWriter();
        using (PlaytestLogSession session = new PlaytestLogSession(writer, "limited", 1))
        {
            Assert.That(session.TryWrite(new PlaytestLogEntry { eventName = "test_marker" }), Is.False);
            Assert.That(session.IsAccepting, Is.False);
            Assert.That(session.LastError, Does.Contain("size limit"));
            Assert.That(session.TryWrite(new PlaytestLogEntry { eventName = "another" }), Is.False);
            Assert.That(writer.ToString(), Is.Empty);
        }
    }

    [Test]
    public void Session_FileFailureDoesNotEscapeIntoGameplay()
    {
        using (PlaytestLogSession session = new PlaytestLogSession(new FailingWriter(), "failure"))
        {
            Assert.DoesNotThrow(() => session.TryWrite(new PlaytestLogEntry { eventName = "test_marker" }));
            Assert.That(session.IsAccepting, Is.False);
            Assert.That(session.LastError, Is.EqualTo("disk unavailable"));
            Assert.DoesNotThrow(session.Flush);
            Assert.DoesNotThrow(session.Dispose);
        }
    }

    [Test]
    public void Session_TruncatesLargeDiagnosticsAndRejectsWritesAfterDispose()
    {
        StringWriter writer = new StringWriter();
        PlaytestLogSession session = new PlaytestLogSession(writer, "bounded");
        session.TryWrite(new PlaytestLogEntry { eventName = "diagnostic", reason = new string('x', 10000), stackTrace = new string('y', 20000) });
        session.Dispose();
        Assert.That(Read(writer).Single().reason, Has.Length.EqualTo(4000));
        Assert.That(Read(writer).Single().stackTrace, Has.Length.EqualTo(8000));
        Assert.That(session.TryWrite(new PlaytestLogEntry()), Is.False);
    }

    [Test]
    public void Recorder_EnrichesEventsAndMarksDevelopmentAssistanceBeforeFollowingEvents()
    {
        using (RecorderScope scope = new RecorderScope())
        {
            PlaytestLog.Record("test_marker", scope.Root, puzzleId: "attic_ladder");
            PlaytestLog.Record("development_clear", scope.Root, result: "requested", puzzleId: "attic_ladder");
            PlaytestLog.Record("puzzle_state", result: "Rewarded", puzzleId: "attic_ladder");
            PlaytestLogEntry[] entries = scope.Entries;
            Assert.That(entries[0].usedDevelopmentClear, Is.False);
            Assert.That(entries.Skip(1).All(entry => entry.usedDevelopmentClear), Is.True);
            Assert.That(entries.All(entry => entry.hasPlayerPosition && entry.playerPosition == new Vector3(1f, 2f, 3f)), Is.True);
            Assert.That(entries.All(entry => !string.IsNullOrEmpty(entry.utcTime) && entry.elapsedSeconds >= 0d), Is.True);
            Assert.That(entries.Select(entry => entry.sequence), Is.EqualTo(new long[] { 1, 2, 3 }));
            Assert.That(entries[0].source, Is.EqualTo(scope.Root.name));
        }
    }

    [Test]
    public void Recorder_ReopeningPuzzleCountsVisitsAndClosingOnlyLogsOnce()
    {
        using (RecorderScope scope = new RecorderScope())
        {
            PuzzleController puzzle = scope.Root.AddComponent<PuzzleController>();
            PlaytestLog.PuzzleOpened(puzzle);
            PlaytestLog.PuzzleOpened(puzzle);
            PlaytestLog.PuzzleClosed(puzzle);
            PlaytestLog.PuzzleClosed(puzzle);
            PlaytestLog.PuzzleOpened(puzzle);
            PlaytestLog.PuzzleClosed(puzzle);
            PlaytestLogEntry[] entries = scope.Entries;
            Assert.That(entries.Select(entry => entry.eventName), Is.EqualTo(new[] { "puzzle_open", "puzzle_close", "puzzle_open", "puzzle_close" }));
            Assert.That(entries.Where(entry => entry.eventName == "puzzle_open").Select(entry => entry.quantity), Is.EqualTo(new[] { 1, 2 }));
            Assert.That(entries.Where(entry => entry.eventName == "puzzle_close").All(entry => entry.reason == "left_unsolved" && entry.durationSeconds >= 0d), Is.True);
        }
    }

    [Test]
    public void Recorder_BoundsThreadedErrorQueueAndSuppressesRepeatedMessages()
    {
        using (RecorderScope scope = new RecorderScope())
        {
            MethodInfo capture = typeof(PlaytestLogRecorder).GetMethod("HandleDiagnostic", PrivateInstance);
            Task.Run(() =>
            {
                for (int i = 0; i < 1000; i++)
                {
                    capture.Invoke(scope.Recorder, new object[] { "Repeated failure", "stack\nline", LogType.Error });
                }
            }).GetAwaiter().GetResult();
            scope.Invoke("DrainDiagnostics", 256);
            Assert.That(scope.Entries, Has.Length.EqualTo(3));
            Assert.That(scope.Entries.All(entry => entry.eventName == "diagnostic" && entry.severity == "error"), Is.True);
            Assert.That(scope.ReadField<int>("suppressedDiagnostics"), Is.EqualTo(253));
            Assert.That(scope.ReadField<int>("droppedDiagnostics"), Is.EqualTo(744));
        }
    }

    [Test]
    public void Recorder_FinalizesQueuedDiagnosticsAndOpenPuzzlesBeforeUploadAndOnlyEndsOnce()
    {
        using (RecorderScope scope = new RecorderScope())
        {
            PuzzleController puzzle = scope.Root.AddComponent<PuzzleController>();
            PlaytestLog.PuzzleOpened(puzzle);
            scope.Invoke("HandleDiagnostic", "Last failure", "stack", LogType.Error);

            Assert.That(PlaytestLogRecorder.PrepareForQuit(), Is.True);
            PlaytestLog.Record("test_marker", reason: "too_late");
            PlaytestLogRecorder.PrepareForQuit();
            scope.Invoke("OnApplicationQuit");
            scope.Invoke("OnDisable");

            PlaytestLogEntry[] entries = scope.Entries;
            Assert.That(entries.Select(entry => entry.eventName), Is.EqualTo(new[]
            {
                "puzzle_open", "diagnostic", "puzzle_close", "application_quit", "session_end"
            }));
            Assert.That(entries.Last().reason, Is.EqualTo("application_quit"));
            Assert.That(entries.Select(entry => entry.sequence), Is.EqualTo(new long[] { 1, 2, 3, 4, 5 }));
            Assert.That(PlaytestLogRecorder.IsRecording, Is.False);
            Assert.That(scope.ReadField<PlaytestLogSession>("session"), Is.Null);
        }
    }

    [Test]
    public void Recorder_DoesNotReportFinalSaveSuccessAfterAWriteFailure()
    {
        using (RecorderScope scope = new RecorderScope())
        {
            scope.ReadField<PlaytestLogSession>("session").Dispose();
            typeof(PlaytestLogRecorder).GetField("session", PrivateInstance).SetValue(scope.Recorder,
                new PlaytestLogSession(new FailingWriter(), "failed-quit"));
            UnityEngine.TestTools.LogAssert.Expect(LogType.Warning, "[PlaytestLog] Recording stopped: disk unavailable");
            Assert.That(PlaytestLogRecorder.PrepareForQuit(), Is.False);
            Assert.That(PlaytestLogRecorder.PrepareForQuit(), Is.False);
        }
    }

    [Test]
    public void Recorder_LogsInventoryAndPuzzleTransitionsFromExistingEventPayloads()
    {
        using (RecorderScope scope = new RecorderScope())
        {
            ItemDefinition item = AssetDatabase.LoadAssetAtPath<ItemDefinition>(
                "Assets/08.ScriptableObjects/Core/ChapterContent/Attic/Inventory/Attic_Driver.asset");
            Assert.That(item, Is.Not.Null);
            scope.Invoke("HandleItemAcquired", new ItemAcquiredEvent(item, 1, scope.Root));
            scope.Invoke("HandleQuantityChanged", new ItemQuantityChangedEvent(item, 0));
            scope.Invoke("HandleBlocked", new InteractionBlockedEvent("사다리가 필요해"));
            PuzzleController puzzle = scope.Root.AddComponent<PuzzleController>();
            scope.Invoke("HandlePuzzleState", new PuzzleStateChangedEvent(puzzle, PuzzleState.InProgress, PuzzleState.Solved));
            PlaytestLogEntry[] entries = scope.Entries;
            Assert.That(entries[0].eventName, Is.EqualTo("item_acquired"));
            Assert.That(entries[0].itemId, Is.EqualTo(item.ItemId));
            Assert.That(entries[1].quantity, Is.Zero);
            Assert.That(entries[2].reason, Is.EqualTo("사다리가 필요해"));
            Assert.That(entries[2].eventName, Is.EqualTo("interaction_feedback"));
            Assert.That(entries[3].result, Is.EqualTo("Solved"));
            Assert.That(entries[3].reason, Is.EqualTo("InProgress"));
        }
    }

    private static PlaytestLogEntry[] Read(StringWriter writer)
    {
        return writer.ToString().Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(JsonUtility.FromJson<PlaytestLogEntry>).ToArray();
    }

    private sealed class FailingWriter : StringWriter
    {
        public override void WriteLine(string value) => throw new IOException("disk unavailable");
        public override void Flush() => throw new IOException("disk unavailable");
    }

    private sealed class RecorderScope : IDisposable
    {
        private readonly object previousInstance;
        private readonly StringWriter writer = new StringWriter();
        private readonly PlaytestLogSession session;
        private readonly FieldInfo instanceField = typeof(PlaytestLogRecorder).GetField("instance", BindingFlags.NonPublic | BindingFlags.Static);
        public GameObject Root { get; }
        public PlaytestLogRecorder Recorder { get; }
        public PlaytestLogEntry[] Entries => Read(writer);

        public RecorderScope()
        {
            previousInstance = instanceField.GetValue(null);
            Root = new GameObject("PlaytestLogTests");
            Root.SetActive(false);
            Root.transform.position = new Vector3(1f, 2f, 3f);
            Recorder = Root.AddComponent<PlaytestLogRecorder>();
            session = new PlaytestLogSession(writer, "recorder-test");
            Set("session", session);
            Set("startedAt", Time.realtimeSinceStartupAsDouble);
            Set("player", Root.transform);
            Set("focused", true);
            Set("acceptingDiagnostics", true);
            instanceField.SetValue(null, Recorder);
        }

        public void Invoke(string name, params object[] arguments) => typeof(PlaytestLogRecorder).GetMethod(name, PrivateInstance).Invoke(Recorder, arguments);
        public T ReadField<T>(string name) => (T)typeof(PlaytestLogRecorder).GetField(name, PrivateInstance).GetValue(Recorder);
        private void Set(string name, object value) => typeof(PlaytestLogRecorder).GetField(name, PrivateInstance).SetValue(Recorder, value);

        public void Dispose()
        {
            instanceField.SetValue(null, previousInstance);
            session.Dispose();
            Object.DestroyImmediate(Root);
        }
    }
}
