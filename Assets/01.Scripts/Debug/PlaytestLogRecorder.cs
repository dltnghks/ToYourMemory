#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

[DisallowMultipleComponent]
public sealed class PlaytestLogRecorder : MonoBehaviour
{
    private const double SampleInterval = 10d;
    private const int DiagnosticQueueLimit = 256;
    private static PlaytestLogRecorder instance;
    private readonly Queue<Diagnostic> diagnostics = new Queue<Diagnostic>();
    private readonly object diagnosticsLock = new object();
    private readonly Dictionary<string, int> diagnosticCounts = new Dictionary<string, int>();
    private readonly Dictionary<string, PuzzleVisit> puzzleVisits = new Dictionary<string, PuzzleVisit>();
    private PlaytestLogSession session;
    private Transform player;
    private double startedAt;
    private double nextFlush;
    private double sampleStartedAt;
    private int sampleFrames;
    private double worstFrameMs;
    private int slowFrames;
    private int droppedDiagnostics;
    private int suppressedDiagnostics;
    private string currentPuzzleId;
    private bool usedDevelopmentClear;
    private bool focused;
    private bool paused;
    private bool reportedFailure;
    private bool sessionSaved = true;
    private volatile bool acceptingDiagnostics;

    public static string LogDirectory => Path.Combine(Application.persistentDataPath, "PlaytestLogs");
    public static string CurrentFilePath { get; private set; }
    public static bool IsRecording => instance != null && instance.session != null && instance.session.IsAccepting;
    public static bool SupportsCollection(bool isEditor, bool developmentBuild) => !isEditor && developmentBuild;
    public static PlaytestLogUploader Uploader => instance != null ? instance.GetComponent<PlaytestLogUploader>() : null;

    private sealed class PuzzleVisit
    {
        public string scene;
        public double openedAt;
        public double totalSeconds;
        public int count;
        public bool open;
    }

    private sealed class Diagnostic
    {
        public string message;
        public string stack;
        public string utcTime;
        public LogType type;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        instance = null;
        CurrentFilePath = null;
    }

#if DEVELOPMENT_BUILD && !UNITY_EDITOR
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSplashScreen)]
    private static void HideDevelopmentConsole()
    {
        Debug.developerConsoleEnabled = false;
        Debug.developerConsoleVisible = false;
    }
#endif

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    public static void EnsureStarted()
    {
        if (!SupportsCollection(Application.isEditor, Debug.isDebugBuild) || !Application.isPlaying ||
            Array.IndexOf(Environment.GetCommandLineArgs(), "--disable-playtest-log") >= 0)
        {
            return;
        }

        if (instance != null)
        {
            return;
        }

        PlaytestLogRecorder existing = FindAnyObjectByType<PlaytestLogRecorder>(FindObjectsInactive.Include);
        if (existing != null)
        {
            existing.enabled = true;
            if (instance == null)
            {
                existing.OnEnable();
            }
            return;
        }

        GameObject host = new GameObject("__PlaytestLog");
        DontDestroyOnLoad(host);
        host.AddComponent<PlaytestLogRecorder>();
    }

    private void OnEnable()
    {
        if (!SupportsCollection(Application.isEditor, Debug.isDebugBuild) || !Application.isPlaying)
        {
            enabled = false;
            return;
        }

        if (instance != null && instance != this)
        {
            enabled = false;
            return;
        }

        instance = this;
        Unsubscribe();
        BeginSession(LogDirectory);
        Subscribe();
        if (GetComponent<PlaytestLogUploader>() == null)
        {
            gameObject.AddComponent<PlaytestLogUploader>();
        }
    }

    private void BeginSession(string directory)
    {
        session?.Dispose();
        session = null;
        lock (diagnosticsLock)
        {
            acceptingDiagnostics = false;
            diagnostics.Clear();
            droppedDiagnostics = 0;
        }
        diagnosticCounts.Clear();
        puzzleVisits.Clear();
        currentPuzzleId = null;
        usedDevelopmentClear = false;
        reportedFailure = false;
        sessionSaved = true;
        paused = false;
        suppressedDiagnostics = 0;
        ResetSample();
        startedAt = Time.realtimeSinceStartupAsDouble;
        sampleStartedAt = startedAt;
        nextFlush = startedAt + 2d;
        focused = Application.isFocused;
        try
        {
            Directory.CreateDirectory(directory);
            string id = Guid.NewGuid().ToString("N");
            CurrentFilePath = Path.Combine(directory, DateTime.UtcNow.ToString("yyyyMMdd_HHmmss") + "_" + id + ".jsonl");
            StreamWriter writer = new StreamWriter(new FileStream(CurrentFilePath, FileMode.CreateNew, FileAccess.Write, FileShare.Read), new UTF8Encoding(false), 8192) { NewLine = "\n" };
            session = new PlaytestLogSession(writer, id);
            acceptingDiagnostics = true;
            string[] qualityNames = QualitySettings.names;
            int quality = QualitySettings.GetQualityLevel();
            Write(new PlaytestLogEntry
            {
                eventName = PlaytestEventNames.SessionStarted,
                environment = new PlaytestLogEntry.EnvironmentInfo
                {
                    developmentBuild = Debug.isDebugBuild,
                    editor = Application.isEditor,
                    appVersion = Application.version,
                    buildGuid = Application.buildGUID,
                    unityVersion = Application.unityVersion,
                    platform = Application.platform.ToString(),
                    operatingSystem = SystemInfo.operatingSystem,
                    graphicsDevice = SystemInfo.graphicsDeviceName,
                    qualityLevel = quality < qualityNames.Length ? qualityNames[quality] : quality.ToString(),
                    systemMemoryMiB = SystemInfo.systemMemorySize,
                    screenWidth = Screen.width,
                    screenHeight = Screen.height
                }
            });
            ResolvePlayer();
            PlaytestLog.Record(PlaytestEventNames.SceneEntered, value: SceneManager.GetActiveScene().name, reason: PlaytestReasons.RecordingStarted);
            CaptureInventory();
            foreach (PuzzleController puzzle in FindObjectsByType<PuzzleController>(FindObjectsInactive.Exclude))
            {
                if (puzzle.IsPuzzleOpen)
                {
                    PuzzleOpened(puzzle);
                }
            }
            session.Flush();
            Debug.Log("[PlaytestLog] Recording: " + CurrentFilePath, this);
        }
        catch (Exception exception)
        {
            session?.Dispose();
            session = null;
            sessionSaved = false;
            acceptingDiagnostics = false;
            Debug.LogWarning("[PlaytestLog] Could not start recording: " + exception.Message, this);
        }
    }

    private void OnDisable()
    {
        if (instance != this)
        {
            return;
        }

        FinishSession(PlaytestReasons.RecordingStopped);
        instance = null;
    }

    public static bool PrepareForQuit()
    {
        return instance == null || instance.FinishSession(PlaytestReasons.ApplicationQuit);
    }

    private bool FinishSession(string reason)
    {
        acceptingDiagnostics = false;
        Unsubscribe();
        if (session == null)
        {
            return sessionSaved;
        }

        DrainDiagnostics(DiagnosticQueueLimit);
        CloseOpenPuzzle(reason);
        if (reason == PlaytestReasons.ApplicationQuit)
        {
            Write(new PlaytestLogEntry { eventName = PlaytestEventNames.ApplicationQuit });
        }
        Write(new PlaytestLogEntry { eventName = PlaytestEventNames.SessionEnded, reason = reason,
            suppressedDiagnostics = suppressedDiagnostics, droppedDiagnostics = droppedDiagnostics });
        session.Dispose();
        sessionSaved = string.IsNullOrEmpty(session.LastError);
        session = null;
        return sessionSaved;
    }

    private void OnApplicationQuit()
    {
        PrepareForQuit();
    }

    private void OnApplicationPause(bool isPaused)
    {
        paused = isPaused;
        PlaytestLog.Record(PlaytestEventNames.ApplicationPauseChanged, value: isPaused.ToString());
        ResetSample();
        session?.Flush();
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        focused = hasFocus;
        PlaytestLog.Record(PlaytestEventNames.ApplicationFocusChanged, value: hasFocus.ToString());
        ResetSample();
    }

    private void Update()
    {
        if (session == null)
        {
            return;
        }

        DrainDiagnostics(32);
        double now = Time.realtimeSinceStartupAsDouble;
        if (focused && !paused)
        {
            sampleFrames++;
            double frameMs = Time.unscaledDeltaTime * 1000d;
            worstFrameMs = Math.Max(worstFrameMs, frameMs);
            if (frameMs >= 50d)
            {
                slowFrames++;
            }
        }

        if (now - sampleStartedAt >= SampleInterval)
        {
            ResolvePlayer();
            Write(new PlaytestLogEntry
            {
                eventName = PlaytestEventNames.PerformanceSample,
                sampleFrames = sampleFrames,
                durationSeconds = now - sampleStartedAt,
                averageFps = focused && !paused ? sampleFrames / (now - sampleStartedAt) : 0d,
                worstFrameMs = worstFrameMs,
                slowFrames = slowFrames,
                managedMemoryMiB = GC.GetTotalMemory(false) / (1024d * 1024d),
                suppressedDiagnostics = suppressedDiagnostics,
                droppedDiagnostics = droppedDiagnostics
            });
            ResetSample();
        }

        if (now >= nextFlush)
        {
            session?.Flush();
            ReportWriteFailure();
            nextFlush = now + 2d;
        }
    }

    private void ResetSample()
    {
        sampleStartedAt = Time.realtimeSinceStartupAsDouble;
        sampleFrames = 0;
        worstFrameMs = 0d;
        slowFrames = 0;
    }

    public static void Record(PlaytestLogEntry entry)
    {
        instance?.Write(entry);
    }

    private void Write(PlaytestLogEntry entry)
    {
        if (session == null || !session.IsAccepting || entry == null)
        {
            return;
        }

        if (entry.eventName == PlaytestEventNames.DevelopmentClear)
        {
            usedDevelopmentClear = true;
        }

        entry.utcTime = entry.utcTime ?? DateTime.UtcNow.ToString("O");
        entry.elapsedSeconds = Time.realtimeSinceStartupAsDouble - startedAt;
        entry.frame = Time.frameCount;
        entry.scene = entry.scene ?? SceneManager.GetActiveScene().name;
        entry.gameState = GameManager.Instance != null ? GameManager.Instance.CurrentState.ToString() : string.Empty;
        entry.popup = UIManager.Instance != null && UIManager.Instance.TopPopup != null ? UIManager.Instance.TopPopup.GetType().Name : string.Empty;
        entry.puzzleId = entry.puzzleId ?? currentPuzzleId;
        entry.usedDevelopmentClear = usedDevelopmentClear;
        entry.applicationFocused = focused;
        entry.applicationPaused = paused;
        entry.hasPlayerPosition = player != null;
        if (player != null)
        {
            entry.playerPosition = player.position;
        }

        session.TryWrite(entry);
        ReportWriteFailure();
    }

    private void ReportWriteFailure()
    {
        if (session != null && !session.IsAccepting && !reportedFailure)
        {
            reportedFailure = true;
            acceptingDiagnostics = false;
            Debug.LogWarning("[PlaytestLog] Recording stopped: " + session.LastError, this);
        }
    }

    private void ResolvePlayer()
    {
        if (player == null)
        {
            StarterAssets.ThirdPersonController controller = FindAnyObjectByType<StarterAssets.ThirdPersonController>();
            player = controller != null ? controller.transform : null;
        }
    }

    public static void PuzzleOpened(PuzzleController puzzle)
    {
        if (instance == null || puzzle == null)
        {
            return;
        }

        string id = puzzle.PuzzleId;
        if (!instance.puzzleVisits.TryGetValue(id, out PuzzleVisit visit))
        {
            visit = new PuzzleVisit();
            instance.puzzleVisits.Add(id, visit);
        }

        if (visit.open)
        {
            return;
        }

        visit.open = true;
        visit.scene = SceneManager.GetActiveScene().name;
        visit.openedAt = Time.realtimeSinceStartupAsDouble;
        visit.count++;
        instance.currentPuzzleId = id;
        PlaytestLog.Record(PlaytestEventNames.PuzzleOpened, puzzle, puzzleId: id, result: puzzle.State.ToString(), quantity: visit.count);
    }

    public static void PuzzleClosed(PuzzleController puzzle)
    {
        if (instance != null && puzzle != null)
        {
            instance.ClosePuzzle(puzzle.PuzzleId, puzzle.State.ToString(), puzzle.IsSolved ? PlaytestReasons.Solved : PlaytestReasons.LeftUnsolved);
        }
    }

    private void ClosePuzzle(string id, string state, string reason)
    {
        if (string.IsNullOrEmpty(id) || !puzzleVisits.TryGetValue(id, out PuzzleVisit visit) || !visit.open)
        {
            return;
        }

        double duration = Time.realtimeSinceStartupAsDouble - visit.openedAt;
        visit.totalSeconds += duration;
        visit.open = false;
        Write(new PlaytestLogEntry
        {
            eventName = PlaytestEventNames.PuzzleClosed, scene = visit.scene, puzzleId = id, result = state, reason = reason,
            durationSeconds = duration, quantity = visit.count,
            value = visit.totalSeconds.ToString("F3", System.Globalization.CultureInfo.InvariantCulture)
        });
        if (currentPuzzleId == id)
        {
            currentPuzzleId = null;
        }
    }

    private void CloseOpenPuzzle(string reason)
    {
        ClosePuzzle(currentPuzzleId, string.Empty, reason);
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        ResolvePlayer();
        PlaytestLog.Record(PlaytestEventNames.SceneLoaded, value: scene.name, result: mode.ToString());
    }

    private void HandleSceneChanged(Scene previous, Scene next)
    {
        CloseOpenPuzzle(PlaytestReasons.SceneChanged);
        player = null;
        ResolvePlayer();
        PlaytestLog.Record(PlaytestEventNames.SceneEntered, value: next.name, reason: previous.name);
        ResetSample();
    }

    private void HandleDiagnostic(string message, string stackTrace, LogType type)
    {
        if (!acceptingDiagnostics || type == LogType.Log)
        {
            return;
        }

        lock (diagnosticsLock)
        {
            if (!acceptingDiagnostics)
            {
                return;
            }
            if (diagnostics.Count >= DiagnosticQueueLimit)
            {
                droppedDiagnostics++;
                return;
            }

            diagnostics.Enqueue(new Diagnostic
            {
                message = message != null && message.Length > 8000 ? message.Substring(0, 8000) : message,
                stack = stackTrace != null && stackTrace.Length > 16000 ? stackTrace.Substring(0, 16000) : stackTrace,
                type = type,
                utcTime = DateTime.UtcNow.ToString("O")
            });
        }
    }

    private void DrainDiagnostics(int limit)
    {
        for (int i = 0; i < limit; i++)
        {
            Diagnostic diagnostic;
            lock (diagnosticsLock)
            {
                if (diagnostics.Count == 0)
                {
                    break;
                }
                diagnostic = diagnostics.Dequeue();
            }
            string key = diagnostic.type + ":" + diagnostic.message;
            if (diagnosticCounts.TryGetValue(key, out int count))
            {
                diagnosticCounts[key] = count + 1;
                if (count >= 3)
                {
                    suppressedDiagnostics++;
                    continue;
                }
            }
            else if (diagnosticCounts.Count < 128)
            {
                diagnosticCounts.Add(key, 1);
            }

            Write(new PlaytestLogEntry { eventName = PlaytestEventNames.Diagnostic, reason = diagnostic.message,
                stackTrace = diagnostic.stack, utcTime = diagnostic.utcTime,
                severity = diagnostic.type == LogType.Warning ? "warning" : "error" });
        }
    }

    private void Subscribe()
    {
        SceneManager.sceneLoaded += HandleSceneLoaded;
        SceneManager.activeSceneChanged += HandleSceneChanged;
        Application.logMessageReceivedThreaded += HandleDiagnostic;
        EventBus.Subscribe<GameStateChangedEvent>(HandleGameState);
        EventBus.Subscribe<ChapterLoadRequestedEvent>(HandleChapterLoad);
        EventBus.Subscribe<ChapterCompletedEvent>(HandleChapterCompleted);
        EventBus.Subscribe<InteractionBlockedEvent>(HandleBlocked);
        EventBus.Subscribe<FlowObjectInteractedEvent>(HandleFlowInteraction);
        EventBus.Subscribe<ItemAcquiredEvent>(HandleItemAcquired);
        EventBus.Subscribe<ItemQuantityChangedEvent>(HandleQuantityChanged);
        EventBus.Subscribe<PuzzleStateChangedEvent>(HandlePuzzleState);
        EventBus.Subscribe<PuzzleRewardedEvent>(HandleReward);
        EventBus.Subscribe<DialogueStartedEvent>(HandleDialogueStarted);
        EventBus.Subscribe<DialogueEndedEvent>(HandleDialogueEnded);
        EventBus.Subscribe<TutorialCompletedEvent>(HandleTutorial);
        EventBus.Subscribe<SessionRestoredEvent>(HandleRestored);
    }

    private void Unsubscribe()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.activeSceneChanged -= HandleSceneChanged;
        Application.logMessageReceivedThreaded -= HandleDiagnostic;
        EventBus.Unsubscribe<GameStateChangedEvent>(HandleGameState);
        EventBus.Unsubscribe<ChapterLoadRequestedEvent>(HandleChapterLoad);
        EventBus.Unsubscribe<ChapterCompletedEvent>(HandleChapterCompleted);
        EventBus.Unsubscribe<InteractionBlockedEvent>(HandleBlocked);
        EventBus.Unsubscribe<FlowObjectInteractedEvent>(HandleFlowInteraction);
        EventBus.Unsubscribe<ItemAcquiredEvent>(HandleItemAcquired);
        EventBus.Unsubscribe<ItemQuantityChangedEvent>(HandleQuantityChanged);
        EventBus.Unsubscribe<PuzzleStateChangedEvent>(HandlePuzzleState);
        EventBus.Unsubscribe<PuzzleRewardedEvent>(HandleReward);
        EventBus.Unsubscribe<DialogueStartedEvent>(HandleDialogueStarted);
        EventBus.Unsubscribe<DialogueEndedEvent>(HandleDialogueEnded);
        EventBus.Unsubscribe<TutorialCompletedEvent>(HandleTutorial);
        EventBus.Unsubscribe<SessionRestoredEvent>(HandleRestored);
    }

    private void HandleGameState(GameStateChangedEvent data) => PlaytestLog.Record(PlaytestEventNames.GameStateChanged, result: data.CurrentState.ToString(), reason: data.PreviousState.ToString());
    private void HandleChapterLoad(ChapterLoadRequestedEvent data) => PlaytestLog.Record(PlaytestEventNames.ChapterLoadRequested, targetId: data.ChapterId.ToString(), value: data.SceneName);
    private void HandleChapterCompleted(ChapterCompletedEvent data) => PlaytestLog.Record(PlaytestEventNames.ChapterCompleted, targetId: data.ChapterId.ToString());
    private void HandleBlocked(InteractionBlockedEvent data) => PlaytestLog.Record(PlaytestEventNames.InteractionFeedback, result: PlaytestResults.Message, reason: data.Message);
    private void HandleFlowInteraction(FlowObjectInteractedEvent data) => PlaytestLog.Record(PlaytestEventNames.FlowInteraction, data.Source, value: data.InteractionType.ToString());
    private void HandleItemAcquired(ItemAcquiredEvent data) => PlaytestLog.Record(PlaytestEventNames.ItemAcquired, data.Source, itemId: data.Item != null ? data.Item.ItemId : null, quantity: data.Quantity);
    private void HandleQuantityChanged(ItemQuantityChangedEvent data) => PlaytestLog.Record(PlaytestEventNames.ItemQuantityChanged, itemId: data.Item != null ? data.Item.ItemId : null, quantity: data.Quantity);
    private void HandlePuzzleState(PuzzleStateChangedEvent data) => PlaytestLog.Record(PlaytestEventNames.PuzzleStateChanged, data.Puzzle, puzzleId: data.Puzzle != null ? data.Puzzle.PuzzleId : null, result: data.CurrentState.ToString(), reason: data.PreviousState.ToString());
    private void HandleReward(PuzzleRewardedEvent data) => PlaytestLog.Record(PlaytestEventNames.PuzzleRewarded, data.Puzzle, puzzleId: data.PuzzleId);
    private void HandleDialogueStarted(DialogueStartedEvent data) => PlaytestLog.Record(PlaytestEventNames.DialogueStarted, targetId: data.Group != null ? data.Group.GroupId : null, quantity: data.SessionId);
    private void HandleDialogueEnded(DialogueEndedEvent data) => PlaytestLog.Record(PlaytestEventNames.DialogueEnded, targetId: data.Group != null ? data.Group.GroupId : null, quantity: data.SessionId, result: data.Reason.ToString());
    private void HandleTutorial(TutorialCompletedEvent data) => PlaytestLog.Record(PlaytestEventNames.TutorialCompleted, data.Definition,
        targetId: data.Definition != null ? data.Definition.TutorialId : null);

    private void HandleRestored(SessionRestoredEvent data)
    {
        PlaytestLog.Record(PlaytestEventNames.SessionRestored);
        CaptureInventory();
    }

    private void CaptureInventory()
    {
        InventoryManager inventory = GameServices.Inventory;
        if (inventory == null)
        {
            return;
        }

        PlaytestLog.Record(PlaytestEventNames.InventorySnapshot, quantity: inventory.Items.Count);
        foreach (InventoryItemStack item in inventory.Items)
        {
            PlaytestLog.Record(PlaytestEventNames.InventorySnapshotItem, itemId: item.Item != null ? item.Item.ItemId : null, quantity: item.Quantity);
        }
    }
}
#endif
