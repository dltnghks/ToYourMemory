using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using NUnit.Framework;
using UnityEngine;

public sealed class PlaytestLogUploadTests
{
    private string directory;
    private const string SessionId = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";

    [SetUp]
    public void SetUp()
    {
        directory = Path.GetFullPath(Path.Combine("Temp", "PlaytestLogUploadTests", Guid.NewGuid().ToString("N")));
        Directory.CreateDirectory(directory);
    }

    [TearDown]
    public void TearDown()
    {
        string testRoot = Path.GetFullPath(Path.Combine("Temp", "PlaytestLogUploadTests")) + Path.DirectorySeparatorChar;
        if (!directory.StartsWith(testRoot, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Refusing to remove a path outside the test workspace.");
        }
        Directory.Delete(directory, true);
    }

    [TestCase(true, true, false)]
    [TestCase(true, false, false)]
    [TestCase(false, false, false)]
    [TestCase(false, true, true)]
    public void Collection_OnlyPermitsDevelopmentPlayers(bool editor, bool development, bool expected)
    {
        Assert.That(PlaytestLogRecorder.SupportsCollection(editor, development), Is.EqualTo(expected));
    }

    [Test]
    public void Editor_EnsureStartedAndLogCallsDoNotStartCollection()
    {
        Assert.That(Application.isEditor, Is.True);
        string pathBefore = PlaytestLogRecorder.CurrentFilePath;
        PlaytestLogRecorder.EnsureStarted();
        PlaytestLog.Record("test_marker");
        Assert.That(PlaytestLogRecorder.IsRecording, Is.False);
        Assert.That(PlaytestLogRecorder.CurrentFilePath, Is.EqualTo(pathBefore));
    }

    [Test]
    public void Queue_ExcludesEditorReleaseAndLegacyFiles()
    {
        PlaytestLogEntry editor = Entry(1); editor.environment.editor = true;
        Write("00-editor.jsonl", editor);
        PlaytestLogEntry release = Entry(1); release.environment.developmentBuild = false;
        Write("01-release.jsonl", release);
        PlaytestLogEntry legacy = Entry(1); legacy.environment = null;
        Write("02-legacy.jsonl", legacy);
        Write("03-development.jsonl", Entry(1), Entry(2));
        PlaytestLogUploadQueue queue = new PlaytestLogUploadQueue(directory);

        Assert.That(queue.TryReadNextBatch(50, out PlaytestLogUploadQueue.Batch batch), Is.True);

        Assert.That(Path.GetFileName(batch.filePath), Is.EqualTo("03-development.jsonl"));
        Assert.That(batch.entries, Has.Length.EqualTo(2));
    }

    [Test]
    public void Queue_ResumesFromConfirmedBytesAcrossRestartsAndPreservesUnicode()
    {
        Write("log.jsonl", Enumerable.Range(1, 6).Select(Entry).ToArray());
        PlaytestLogUploadQueue queue = new PlaytestLogUploadQueue(directory);
        Assert.That(queue.TryReadNextBatch(2, out PlaytestLogUploadQueue.Batch first), Is.True);
        Assert.That(first.entries.Select(entry => entry.sequence), Is.EqualTo(new long[] { 1, 2 }));
        Assert.That(queue.Confirm(first, Receipt(first)), Is.True);
        PlaytestLogUploadQueue restarted = new PlaytestLogUploadQueue(directory);
        Assert.That(restarted.TryReadNextBatch(2, out PlaytestLogUploadQueue.Batch second), Is.True);
        Assert.That(second.entries.Select(entry => entry.sequence), Is.EqualTo(new long[] { 3, 4 }));
        Assert.That(second.entries[0].reason, Is.EqualTo("사다리 획득\n완료"));
        Assert.That(restarted.Confirm(second, Receipt(second)), Is.True);
        Assert.That(restarted.TryReadNextBatch(50, out PlaytestLogUploadQueue.Batch final), Is.True);
        Assert.That(final.entries.Select(entry => entry.sequence), Is.EqualTo(new long[] { 5, 6 }));
        Assert.That(restarted.Confirm(final, Receipt(final)), Is.True);
        Assert.That(restarted.TryReadNextBatch(50, out _), Is.False);
    }

    [Test]
    public void Queue_SeesBufferedTailAndQuitEventsImmediatelyAfterFinalization()
    {
        string path = Path.Combine(directory, "quit.jsonl");
        BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
        FieldInfo instanceField = typeof(PlaytestLogRecorder).GetField("instance", BindingFlags.NonPublic | BindingFlags.Static);
        object previousInstance = instanceField.GetValue(null);
        GameObject root = new GameObject("PlaytestQuitBufferTest");
        root.SetActive(false);
        using (StreamWriter writer = new StreamWriter(new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read), new UTF8Encoding(false), 8192))
        using (PlaytestLogSession session = new PlaytestLogSession(writer, SessionId))
        {
            try
            {
                PlaytestLogRecorder recorder = root.AddComponent<PlaytestLogRecorder>();
                typeof(PlaytestLogRecorder).GetField("session", flags).SetValue(recorder, session);
                typeof(PlaytestLogRecorder).GetField("startedAt", flags).SetValue(recorder, Time.realtimeSinceStartupAsDouble);
                instanceField.SetValue(null, recorder);
                session.TryWrite(Entry(1));
                session.Flush();
                PlaytestLogUploadQueue queue = new PlaytestLogUploadQueue(directory);
                Assert.That(queue.TryReadNextBatch(50, out PlaytestLogUploadQueue.Batch initial), Is.True);
                Assert.That(queue.Confirm(initial, Receipt(initial)), Is.True);

                session.TryWrite(Entry(2));
                Assert.That(queue.TryReadNextBatch(50, out _), Is.False);
                PlaytestLogRecorder.PrepareForQuit();

                Assert.That(queue.TryReadNextBatch(50, out PlaytestLogUploadQueue.Batch tail), Is.True);
                Assert.That(tail.entries.Select(entry => entry.eventName), Is.EqualTo(new[] { "test_marker", "application_quit", "session_end" }));
                Assert.That(queue.Confirm(tail, Receipt(tail)), Is.True);
                Assert.That(queue.TryReadNextBatch(50, out _), Is.False);
            }
            finally
            {
                instanceField.SetValue(null, previousInstance);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }

    [TestCase(false)]
    [TestCase(true)]
    public void Uploader_FinishesOnUploadCompletionOrDeadlineAndReleasesQuitOnlyOnce(bool timedOut)
    {
        BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
        GameObject root = new GameObject("PlaytestQuitGateTest");
        root.SetActive(false);
        bool previousBackground = Application.runInBackground;
        int quitRequests = 0;
        try
        {
            PlaytestLogUploader uploader = root.AddComponent<PlaytestLogUploader>();
            typeof(PlaytestLogUploader).GetField("requestQuit", flags).SetValue(uploader, (Action)(() => quitRequests++));
            typeof(PlaytestLogUploader).GetField("previousRunInBackground", flags).SetValue(uploader, previousBackground);
            typeof(PlaytestLogUploader).GetField("quitting", flags).SetValue(uploader, true);
            typeof(PlaytestLogUploader).GetField("quitDeadline", flags).SetValue(uploader,
                Time.realtimeSinceStartupAsDouble + (timedOut ? -1d : 100d));
            Application.runInBackground = true;

            MethodInfo wantsToQuit = typeof(PlaytestLogUploader).GetMethod("HandleWantsToQuit", flags);
            Assert.That(wantsToQuit.Invoke(uploader, null), Is.False);
            Assert.That(wantsToQuit.Invoke(uploader, null), Is.False);
            typeof(PlaytestLogUploader).GetField("quitUploadFinished", flags).SetValue(uploader, !timedOut);
            if (timedOut)
            {
                UnityEngine.TestTools.LogAssert.Expect(LogType.Warning,
                    "[PlaytestLog] Exit upload timed out. Pending logs will be retried next launch.");
            }
            MethodInfo update = typeof(PlaytestLogUploader).GetMethod("Update", flags);
            update.Invoke(uploader, null);
            update.Invoke(uploader, null);
            Assert.That(quitRequests, Is.EqualTo(1));
            Assert.That(wantsToQuit.Invoke(uploader, null), Is.True);
            Assert.That(Application.runInBackground, Is.EqualTo(previousBackground));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
            Application.runInBackground = previousBackground;
        }
    }

    [Test]
    public void Queue_ReportsReadErrorsEvenWhenOtherSessionsHaveFinishedUploading()
    {
        Write("00-invalid.jsonl", Entry(1), Entry(3));
        Write("01-valid.jsonl", Entry(1), Entry(2));
        PlaytestLogUploadQueue queue = new PlaytestLogUploadQueue(directory);
        Assert.That(queue.TryReadNextBatch(50, out PlaytestLogUploadQueue.Batch valid), Is.True);
        Assert.That(queue.Confirm(valid, Receipt(valid)), Is.True);
        Assert.That(queue.TryReadNextBatch(50, out _), Is.False);
        Assert.That(queue.LastError, Does.Contain("sequence"));
    }

    [TestCase(true, false, true, false, false)]
    [TestCase(true, true, false, false, false)]
    [TestCase(false, false, true, true, false)]
    [TestCase(true, true, true, false, true)]
    public void Uploader_ConfirmedQuitRequiresSuccessfulReceiptsAndFinalSave(bool finished, bool succeeded, bool saved, bool timedOut, bool shouldQuit)
    {
        BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
        GameObject root = new GameObject("PlaytestConfirmedQuitTest");
        root.SetActive(false);
        bool previousBackground = Application.runInBackground;
        int quitRequests = 0;
        try
        {
            PlaytestLogUploader uploader = root.AddComponent<PlaytestLogUploader>();
            typeof(PlaytestLogUploader).GetField("requestQuit", flags).SetValue(uploader, (Action)(() => quitRequests++));
            typeof(PlaytestLogUploader).GetField("quitting", flags).SetValue(uploader, true);
            typeof(PlaytestLogUploader).GetField("requireConfirmedUpload", flags).SetValue(uploader, true);
            typeof(PlaytestLogUploader).GetField("quitUploadFinished", flags).SetValue(uploader, finished);
            typeof(PlaytestLogUploader).GetField("quitUploadSucceeded", flags).SetValue(uploader, succeeded);
            typeof(PlaytestLogUploader).GetField("quitSessionSaved", flags).SetValue(uploader, saved);
            typeof(PlaytestLogUploader).GetField("previousRunInBackground", flags).SetValue(uploader, previousBackground);
            typeof(PlaytestLogUploader).GetField("quitDeadline", flags).SetValue(uploader,
                Time.realtimeSinceStartupAsDouble + (timedOut ? -1d : 100d));
            typeof(PlaytestLogUploader).GetMethod("SetQuitState", flags).Invoke(uploader, new object[] { PlaytestLogUploader.QuitUploadState.Uploading });
            MethodInfo update = typeof(PlaytestLogUploader).GetMethod("Update", flags);
            update.Invoke(uploader, null);
            update.Invoke(uploader, null);
            Assert.That(quitRequests, Is.EqualTo(shouldQuit ? 1 : 0));
            Assert.That(uploader.QuitState, Is.EqualTo(shouldQuit ? PlaytestLogUploader.QuitUploadState.Completed : PlaytestLogUploader.QuitUploadState.Failed));
            Assert.That(typeof(PlaytestLogUploader).GetMethod("HandleWantsToQuit", flags).Invoke(uploader, null), Is.EqualTo(shouldQuit));
            Assert.That(Application.runInBackground, Is.EqualTo(previousBackground));
            if (!shouldQuit)
            {
                uploader.QuitKeepingLocalLogs();
                uploader.QuitKeepingLocalLogs();
                Assert.That(quitRequests, Is.EqualTo(1));
                Assert.That(uploader.QuitState, Is.EqualTo(PlaytestLogUploader.QuitUploadState.Failed));
            }
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
            Application.runInBackground = previousBackground;
        }
    }

    [TestCase(false)]
    [TestCase(true)]
    public void Uploader_OnlyMarksAnEmptyErrorFreeQueueAsSuccessfullyDrained(bool invalidLog)
    {
        BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
        GameObject root = new GameObject("PlaytestQueueDrainTest");
        if (invalidLog)
        {
            Write("invalid.jsonl", Entry(1), Entry(3));
            UnityEngine.TestTools.LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("Could not read pending logs"));
        }
        try
        {
            PlaytestLogUploader uploader = root.AddComponent<PlaytestLogUploader>();
            typeof(PlaytestLogUploader).GetField("settings", flags).SetValue(uploader,
                new PlaytestLogUploadSettings { endpointUrl = "https://script.google.com/macros/s/test/exec", uploadToken = "test" });
            typeof(PlaytestLogUploader).GetField("queue", flags).SetValue(uploader, new PlaytestLogUploadQueue(directory));
            System.Collections.Generic.Stack<System.Collections.IEnumerator> routines = new System.Collections.Generic.Stack<System.Collections.IEnumerator>();
            routines.Push((System.Collections.IEnumerator)typeof(PlaytestLogUploader).GetMethod("UploadBeforeQuit", flags).Invoke(uploader, null));
            int steps = 0;
            while (routines.Count > 0 && steps++ < 100)
            {
                System.Collections.IEnumerator routine = routines.Peek();
                if (!routine.MoveNext())
                {
                    (routines.Pop() as IDisposable)?.Dispose();
                }
                else if (routine.Current is System.Collections.IEnumerator nested)
                {
                    routines.Push(nested);
                }
            }
            Assert.That(routines, Is.Empty);
            Assert.That(typeof(PlaytestLogUploader).GetField("quitUploadFinished", flags).GetValue(uploader), Is.True);
            Assert.That(typeof(PlaytestLogUploader).GetField("quitUploadSucceeded", flags).GetValue(uploader), Is.EqualTo(!invalidLog));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void ExitPopup_BlocksDismissalWhileUploadingAndOnlyOffersExplicitExitAfterFailure()
    {
        BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
        GameObject prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/UI/Popup/System/ExitConfirmationPopup.prefab");
        GameObject popupRoot = UnityEngine.Object.Instantiate(prefab);
        GameObject uploaderRoot = new GameObject("PlaytestExitPopupTest");
        uploaderRoot.SetActive(false);
        int quitRequests = 0;
        try
        {
            ExitConfirmationPopup popup = popupRoot.GetComponent<ExitConfirmationPopup>();
            PlaytestLogUploader uploader = uploaderRoot.AddComponent<PlaytestLogUploader>();
            typeof(PlaytestLogUploader).GetField("requestQuit", flags).SetValue(uploader, (Action)(() => quitRequests++));
            typeof(PlaytestLogUploader).GetField("quitting", flags).SetValue(uploader, true);
            typeof(ExitConfirmationPopup).GetMethod("BindButtons", flags).Invoke(popup, null);
            typeof(ExitConfirmationPopup).GetField("waitingForLogUpload", flags).SetValue(popup, true);
            typeof(ExitConfirmationPopup).GetField("quitUploader", flags).SetValue(popup, uploader);
            MethodInfo renderState = typeof(ExitConfirmationPopup).GetMethod("HandleQuitUploadState", flags);
            renderState.Invoke(popup, new object[] { PlaytestLogUploader.QuitUploadState.Uploading });
            UnityEngine.UI.Button[] buttons = popup.GetComponentsInChildren<UnityEngine.UI.Button>(true);
            Assert.That(buttons.All(button => !button.interactable), Is.True);
            Assert.That(popup.HandleBack(), Is.True);
            buttons.Single(button => button.name == "CancelButton").onClick.Invoke();
            Assert.That(quitRequests, Is.Zero);

            typeof(PlaytestLogUploader).GetMethod("SetQuitState", flags).Invoke(uploader, new object[] { PlaytestLogUploader.QuitUploadState.Failed });
            renderState.Invoke(popup, new object[] { PlaytestLogUploader.QuitUploadState.Failed });
            Assert.That(buttons.Single(button => button.name == "ConfirmButton").interactable, Is.True);
            Assert.That(buttons.Single(button => button.name == "CloseButton").interactable, Is.False);
            TMPro.TMP_Text message = popup.GetComponentsInChildren<TMPro.TMP_Text>(true).Single(text => text.name == "Message");
            Assert.That(message.text, Does.Contain("로컬"));
            buttons.Single(button => button.name == "CancelButton").onClick.Invoke();
            Assert.That(quitRequests, Is.EqualTo(1));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(popupRoot);
            UnityEngine.Object.DestroyImmediate(uploaderRoot);
        }
    }

    [Test]
    public void Queue_WaitsForIncompleteFinalLine()
    {
        string path = Write("partial.jsonl", Entry(1));
        File.AppendAllText(path, JsonUtility.ToJson(Entry(2)), new UTF8Encoding(false));
        PlaytestLogUploadQueue queue = new PlaytestLogUploadQueue(directory);
        Assert.That(queue.TryReadNextBatch(50, out PlaytestLogUploadQueue.Batch first), Is.True);
        Assert.That(first.entries.Length, Is.EqualTo(1));
        Assert.That(queue.Confirm(first, Receipt(first)), Is.True);
        Assert.That(queue.TryReadNextBatch(50, out _), Is.False);
        File.AppendAllText(path, "\n", new UTF8Encoding(false));
        Assert.That(queue.TryReadNextBatch(50, out PlaytestLogUploadQueue.Batch second), Is.True);
        Assert.That(second.entries.Single().sequence, Is.EqualTo(2));
    }

    [Test]
    public void Queue_DoesNotAdvanceAfterFailedOrMismatchedReceipt()
    {
        string path = Write("log.jsonl", Entry(1), Entry(2));
        PlaytestLogUploadQueue queue = new PlaytestLogUploadQueue(directory);
        queue.TryReadNextBatch(50, out PlaytestLogUploadQueue.Batch batch);
        PlaytestLogUploadQueue.Receipt receipt = Receipt(batch);
        receipt.ok = false;
        Assert.That(queue.Confirm(batch, receipt), Is.False);
        receipt.ok = true; receipt.batchId = "other";
        Assert.That(queue.Confirm(batch, receipt), Is.False);
        receipt.batchId = batch.batchId; receipt.accepted = 1;
        Assert.That(queue.Confirm(batch, receipt), Is.False);
        Assert.That(File.Exists(path + ".uploaded.json"), Is.False);
        Assert.That(queue.TryReadNextBatch(50, out PlaytestLogUploadQueue.Batch repeated), Is.True);
        Assert.That(repeated.batchId, Is.EqualTo(batch.batchId));
    }

    [Test]
    public void Queue_AcknowledgesServerDuplicatesAndRetainsLogsWhenCheckpointWriteFails()
    {
        string path = Write("log.jsonl", Entry(1), Entry(2));
        PlaytestLogUploadQueue queue = new PlaytestLogUploadQueue(directory);
        queue.TryReadNextBatch(50, out PlaytestLogUploadQueue.Batch batch);
        PlaytestLogUploadQueue.Receipt receipt = Receipt(batch);
        receipt.accepted = 0; receipt.duplicates = 2;
        Assert.That(PlaytestLogUploadQueue.IsValidReceipt(batch, receipt), Is.True);
        Directory.CreateDirectory(path + ".uploaded.json");
        Assert.That(queue.Confirm(batch, receipt), Is.False);
        Assert.That(queue.LastError, Is.Not.Empty);
        Assert.That(File.Exists(path), Is.True);
    }

    [Test]
    public void Queue_RejectsSequenceGapsWithoutDiscardingData()
    {
        Write("log.jsonl", Entry(1), Entry(3));
        PlaytestLogUploadQueue queue = new PlaytestLogUploadQueue(directory);
        Assert.That(queue.TryReadNextBatch(50, out _), Is.False);
        Assert.That(queue.LastError, Does.Contain("sequence"));
    }

    [Test]
    public void Queue_LimitsUtf8BatchSizeAndContinuesWithoutLosingTheNextRecord()
    {
        PlaytestLogEntry[] entries = Enumerable.Range(1, 8).Select(Entry).ToArray();
        foreach (PlaytestLogEntry entry in entries.Skip(1)) entry.reason = new string('옷', 20000);
        Write("log.jsonl", entries);
        PlaytestLogUploadQueue queue = new PlaytestLogUploadQueue(directory);
        Assert.That(queue.TryReadNextBatch(50, out PlaytestLogUploadQueue.Batch first), Is.True);
        Assert.That(first.entries.Length, Is.LessThan(entries.Length));
        Assert.That(queue.Confirm(first, Receipt(first)), Is.True);
        Assert.That(queue.TryReadNextBatch(50, out PlaytestLogUploadQueue.Batch next), Is.True);
        Assert.That(next.entries[0].sequence, Is.EqualTo(first.entries.Last().sequence + 1));
    }

    [Test]
    public void Batch_ContainsProtocolButDoesNotExposeLocalPaths()
    {
        Write("log.jsonl", Entry(1));
        PlaytestLogUploadQueue queue = new PlaytestLogUploadQueue(directory);
        queue.TryReadNextBatch(50, out PlaytestLogUploadQueue.Batch batch);
        string json = JsonUtility.ToJson(batch);
        Assert.That(json, Does.Contain("\"developmentBuild\":true"));
        Assert.That(json, Does.Contain("\"protocolVersion\":1"));
        Assert.That(json, Does.Not.Contain("filePath"));
        Assert.That(json, Does.Not.Contain("nextOffset"));
    }

    [TestCase("https://script.google.com/macros/s/test/exec", true)]
    [TestCase("https://script.google.com/macros/s/test/dev", false)]
    [TestCase("http://script.google.com/macros/s/test/exec", false)]
    [TestCase("https://example.com/macros/s/test/exec", false)]
    public void Settings_RequireTheDeployedHttpsAppsScriptEndpoint(string url, bool expected)
    {
        Assert.That(PlaytestLogUploadSettings.IsValidEndpoint(url), Is.EqualTo(expected));
    }

    private string Write(string name, params PlaytestLogEntry[] entries)
    {
        string path = Path.Combine(directory, name);
        File.WriteAllText(path, string.Join("\r\n", entries.Select(JsonUtility.ToJson)) + "\r\n", new UTF8Encoding(false));
        return path;
    }

    private static PlaytestLogEntry Entry(int sequence)
    {
        return new PlaytestLogEntry { sessionId = SessionId, sequence = sequence,
            utcTime = "2026-01-01T00:00:00.000Z", eventName = sequence == 1 ? "session_start" : "test_marker",
            reason = "사다리 획득\n완료", environment = sequence == 1
                ? new PlaytestLogEntry.EnvironmentInfo { developmentBuild = true, editor = false } : null };
    }

    private static PlaytestLogUploadQueue.Receipt Receipt(PlaytestLogUploadQueue.Batch batch)
    {
        return new PlaytestLogUploadQueue.Receipt { ok = true, batchId = batch.batchId,
            sessionId = batch.sessionId, accepted = batch.entries.Length };
    }
}
