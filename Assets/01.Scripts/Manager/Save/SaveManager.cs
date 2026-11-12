using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

[DisallowMultipleComponent]
public sealed class SaveManager : MonoBehaviour
{
    public const string ManualSlot = "manual_01";
    public const string AutoSlot = "autosave";
    [SerializeField]
    private SaveAssetCatalog catalog;
    [SerializeField]
    private bool autoSave = true;
    [SerializeField, Min(0.1f)]
    private float autoSaveDelay = 2f;
    private SaveFileStorage storage;
    private ChapterSceneBindings bindings;
    private readonly Dictionary<SceneId, GameSaveData.ChapterWorld> worlds = new Dictionary<SceneId, GameSaveData.ChapterWorld>();
    private readonly HashSet<string> recoveredSlots = new HashSet<string>(StringComparer.Ordinal);
    private TaskCompletionSource<SaveResult> activeCompletion;
    private bool pendingAutoSave;
    private float saveAfter;
    private int revision;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    private string logOperation;
    private double logOperationStartedAt;
#endif
    public bool IsBusy { get; private set; }

    public bool IsRestoring { get; private set; }

    public GameSaveData.PlayerPose PendingPlayer { get; private set; }

    public event Action<SaveResult> OperationCompleted;
    public bool CanCaptureNow => Application.isPlaying && isActiveAndEnabled && GameServices.Manager != null &&
        GameServices.Manager.CurrentState == GameState.Playing && GameServices.SceneFlow != null && !GameServices.SceneFlow.IsTransitioning &&
        GameServices.UI != null && !GameServices.UI.HasOpenPopup && GameServices.Dialogue != null && !GameServices.Dialogue.IsPlaying &&
        GameServices.Sequence != null && !GameServices.Sequence.IsRunning && bindings != null && bindings.IsStable;

    private void OnEnable()
    {
        EventBus.Subscribe<SessionProgressChangedEvent>(HandleProgressChanged);
        SceneManager.activeSceneChanged += HandleSceneChanged;
        bindings = ChapterSceneBindings.FindIn(SceneManager.GetActiveScene());
    }

    private void OnDisable()
    {
        EventBus.Unsubscribe<SessionProgressChangedEvent>(HandleProgressChanged);
        SceneManager.activeSceneChanged -= HandleSceneChanged;
        StopAllCoroutines();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (activeCompletion != null)
        {
            PlaytestLog.Record(PlaytestEventNames.SaveOperation, this, result: PlaytestResults.Interrupted, value: logOperation,
                durationSeconds: Time.realtimeSinceStartupAsDouble - logOperationStartedAt);
        }
#endif
        activeCompletion?.TrySetResult(new SaveResult(false, "저장 작업이 중단되었습니다."));
        activeCompletion = null;
        IsBusy = false;
        IsRestoring = false;
        PendingPlayer = null;
    }

    private void Update()
    {
        if (autoSave && pendingAutoSave && !IsBusy && Time.unscaledTime >= saveAfter && CanCaptureNow)
        {
            _ = TrySaveAsync(AutoSlot);
        }
    }

    public void RequestAutoSave()
    {
        if (IsRestoring)
        {
            return;
        }

        revision++;
        if (!pendingAutoSave)
        {
            saveAfter = Time.unscaledTime + autoSaveDelay;
        }

        pendingAutoSave = true;
    }

    public void ResetSession()
    {
        worlds.Clear();
        pendingAutoSave = false;
        revision++;
    }

    private void HandleProgressChanged(SessionProgressChangedEvent eventData) => RequestAutoSave();
    private void HandleSceneChanged(Scene previous, Scene next)
    {
        bindings = ChapterSceneBindings.FindIn(next);
    }

    public GameSaveData.ChapterWorld GetWorld(SceneId sceneId) => worlds.TryGetValue(sceneId, out GameSaveData.ChapterWorld world) ? world : null;
    public void CaptureActiveWorld()
    {
        if (!IsRestoring && bindings != null && bindings.IsReady)
        {
            worlds[bindings.SceneId] = bindings.CaptureWorld();
        }
    }

    public void NotifyChapterReady()
    {
        bindings = ChapterSceneBindings.FindIn(SceneManager.GetActiveScene());
        if (!IsRestoring && bindings != null && bindings.IsReady)
        {
            RequestAutoSave();
        }
    }

    [ContextMenu("Save Manual Slot (Play Mode)")]
    public async void SaveManual()
    {
        bool canStart = !IsBusy && CanCaptureNow;
        SaveResult result = await TrySaveAsync(ManualSlot);
        if (!canStart && !result.Success)
        {
            EventBus.Publish(new InteractionBlockedEvent(result.Message));
        }
    }

    public Task<SaveResult> TrySaveAsync(string slotId)
    {
        if (IsBusy || !CanCaptureNow)
        {
            PlaytestLog.Record(PlaytestEventNames.SaveOperation, this, result: PlaytestResults.Rejected, reason: PlaytestReasons.BusyOrUnsafeState, targetId: slotId, value: "save");
            return Task.FromResult(new SaveResult(false, "지금은 저장할 수 없습니다. 대화와 팝업을 닫고 안전한 곳에서 다시 시도해 주세요.", slotId));
        }

        IsBusy = true;
        activeCompletion = new TaskCompletionSource<SaveResult>();
        Task<SaveResult> task = activeCompletion.Task;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        logOperation = "save";
        logOperationStartedAt = Time.realtimeSinceStartupAsDouble;
#endif
        PlaytestLog.Record(PlaytestEventNames.SaveOperationStarted, this, targetId: slotId, value: "save");
        StartCoroutine(SaveRoutine(slotId));
        return task;
    }

    private IEnumerator SaveRoutine(string slotId)
    {
        string json = null;
        string error = null;
        int capturedRevision = revision;
        try
        {
            EnsureInitialized();
            GameSaveData data = CaptureProgress();
            CaptureActiveWorld();
            data.worlds = new List<GameSaveData.ChapterWorld>(worlds.Values);
            data.player = bindings.CapturePlayer();
            data.slotId = slotId;
            data.savedAtUtc = DateTime.UtcNow.ToString("O");
            SaveDataValidator.Validate(data, catalog, GameServices.Data);
            json = JsonUtility.ToJson(data);
            storage.GetPath(slotId);
            ProtectExistingBackup(slotId);
        }
        catch (Exception exception)
        {
            error = exception.Message;
        }

        if (error != null)
        {
            saveAfter = Time.unscaledTime + 10f;
            Finish(new SaveResult(false, "저장하지 못했습니다: " + error, slotId));
            yield break;
        }

        bool preserveBackup = recoveredSlots.Contains(slotId);
        SaveFileStorage targetStorage = storage;
        Task write = Task.Run(() => targetStorage.Write(slotId, json, preserveBackup));
        while (!write.IsCompleted)
        {
            yield return null;
        }

        if (write.IsFaulted)
        {
            saveAfter = Time.unscaledTime + 10f;
            Finish(new SaveResult(false, "저장 파일을 쓰지 못했습니다: " + write.Exception.GetBaseException().Message, slotId));
            yield break;
        }

        recoveredSlots.Remove(slotId);
        if (slotId == AutoSlot && capturedRevision == revision)
        {
            pendingAutoSave = false;
        }

        Finish(new SaveResult(true, "저장했습니다.", slotId));
    }

    public Task<SaveResult> TryLoadAsync(string slotId)
    {
        if (IsBusy || !CanLoadNow())
        {
            PlaytestLog.Record(PlaytestEventNames.SaveOperation, this, result: PlaytestResults.Rejected, reason: PlaytestReasons.BusyOrUnsafeState, targetId: slotId, value: "load");
            return Task.FromResult(new SaveResult(false, "지금은 불러올 수 없습니다.", slotId));
        }

        IsBusy = true;
        activeCompletion = new TaskCompletionSource<SaveResult>();
        Task<SaveResult> task = activeCompletion.Task;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        logOperation = "load";
        logOperationStartedAt = Time.realtimeSinceStartupAsDouble;
#endif
        PlaytestLog.Record(PlaytestEventNames.SaveOperationStarted, this, targetId: slotId, value: "load");
        StartCoroutine(LoadRoutine(slotId));
        return task;
    }

    public Task<SaveResult> LoadLatestAsync()
    {
        GameSaveData latest = GetLatestSave();
        if (latest == null)
        {
            PlaytestLog.Record(PlaytestEventNames.SaveOperation, this, result: PlaytestResults.Rejected, reason: PlaytestReasons.NoAvailableSave, value: "load_latest");
        }
        return latest != null ? TryLoadAsync(latest.slotId) : Task.FromResult(new SaveResult(false, "불러올 수 있는 저장 데이터가 없습니다."));
    }

    public GameSaveData GetLatestSave()
    {
        GameSaveData latest = null;
        foreach (GameSaveData data in GetAvailableSlots())
        {
            if (latest == null || DateTime.Parse(data.savedAtUtc).ToUniversalTime() > DateTime.Parse(latest.savedAtUtc).ToUniversalTime())
            {
                latest = data;
            }
        }

        return latest;
    }

    public IReadOnlyList<GameSaveData> GetAvailableSlots()
    {
        List<GameSaveData> result = new List<GameSaveData>();
        foreach (string slot in new[]{ManualSlot, AutoSlot})
        {
            try
            {
                GameSaveData data = ReadValidated(slot, out bool backup);
                if (backup)
                {
                    recoveredSlots.Add(slot);
                }

                if (data != null)
                {
                    result.Add(data);
                }
            }
            catch (Exception)
            { /* Invalid slots are not advertised as loadable. */
            }
        }

        return result;
    }

    private IEnumerator LoadRoutine(string slotId)
    {
        GameSaveData data = null;
        string error = null;
        bool usedBackup = false;
        try
        {
            data = ReadValidated(slotId, out usedBackup);
            if (data == null)
            {
                throw new InvalidOperationException("저장 파일이 없습니다.");
            }

            string path = GameServices.Data.GetSceneLoadName(data.currentSceneId);
            int index = SceneUtility.GetBuildIndexByScenePath(path);
            if (!(index >= 0 ? Application.CanStreamedLevelBeLoaded(index) : Application.CanStreamedLevelBeLoaded(path)))
            {
                throw new InvalidOperationException("저장된 Scene을 불러올 수 없습니다.");
            }
        }
        catch (Exception exception)
        {
            error = exception.Message;
        }

        if (error != null)
        {
            Finish(new SaveResult(false, "불러오지 못했습니다: " + error, slotId));
            yield break;
        }

        GameSaveData previous = null;
        try
        {
            previous = CaptureProgress();
            CaptureActiveWorld();
            previous.worlds = new List<GameSaveData.ChapterWorld>(worlds.Values);
        }
        catch (Exception exception)
        {
            error = exception.Message;
        }

        if (error != null)
        {
            Finish(new SaveResult(false, "현재 진행을 보존할 수 없습니다: " + error, slotId));
            yield break;
        }

        GameState previousState = GameServices.Manager.CurrentState;
        int previousSceneHandle = SceneManager.GetActiveScene().handle;
        pendingAutoSave = false;
        IsRestoring = true;
        PendingPlayer = data.player;
        try
        {
            ApplyProgress(data);
        }
        catch (Exception exception)
        {
            error = exception.Message;
        }

        if (error != null)
        {
            ApplyProgress(previous);
            Finish(new SaveResult(false, "저장 데이터를 적용하지 못했습니다: " + error, slotId));
            yield break;
        }

        bool loaded = false;
        yield return GameServices.SceneFlow.LoadSavedChapter(data.currentChapterId, succeeded => loaded = succeeded);
        if (!loaded)
        {
            ApplyProgress(previous);
            if (SceneManager.GetActiveScene().handle == previousSceneHandle)
            {
                GameServices.Manager.SetState(previousState);
            }
            else
            {
                GameServices.SceneFlow.LoadTitle();
            }

            Finish(new SaveResult(false, "Scene 복원에 실패했습니다. 저장 파일은 유지됩니다.", slotId));
            yield break;
        }

        if (usedBackup)
        {
            recoveredSlots.Add(slotId);
        }

        GameServices.Album.NotifyRestored();
        EventBus.Publish(new SessionRestoredEvent());
        Finish(new SaveResult(true, usedBackup ? "정상 백업에서 불러왔습니다." : "불러왔습니다.", slotId, usedBackup));
    }

    private GameSaveData ReadValidated(string slotId, out bool usedBackup)
    {
        EnsureInitialized();
        usedBackup = false;
        Exception primaryError = null;
        for (int i = 0; i < 2; i++)
        {
            try
            {
                string json = storage.Read(slotId, i == 1);
                if (json == null)
                {
                    continue;
                }

                GameSaveData data = JsonUtility.FromJson<GameSaveData>(json);
                if (data != null && data.schemaVersion > GameSaveData.CurrentVersion)
                {
                    throw new NotSupportedException("새 버전에서 생성한 저장 파일입니다.");
                }

                SaveDataMigration.Upgrade(data);
                SaveDataValidator.Validate(data, catalog, GameServices.Data);
                if (data.slotId != slotId || !DateTime.TryParse(data.savedAtUtc, out DateTime time))
                {
                    throw new InvalidOperationException("저장 파일의 식별 정보가 올바르지 않습니다.");
                }

                usedBackup = i == 1;
                return data;
            }
            catch (NotSupportedException)
            {
                throw;
            }
            catch (Exception exception)
            {
                if (i == 0)
                {
                    primaryError = exception;
                }
            }
        }

        if (primaryError != null)
        {
            throw new InvalidOperationException("저장 파일과 정상 백업을 확인할 수 없습니다.", primaryError);
        }

        return null;
    }

    private void ProtectExistingBackup(string slotId)
    {
        try
        {
            string json = storage.Read(slotId);
            if (json == null)
            {
                return;
            }

            GameSaveData existing = JsonUtility.FromJson<GameSaveData>(json);
            if (existing != null && existing.schemaVersion > GameSaveData.CurrentVersion)
            {
                throw new NotSupportedException("새 버전의 저장 파일을 덮어쓸 수 없습니다.");
            }

            SaveDataMigration.Upgrade(existing);
            SaveDataValidator.Validate(existing, catalog, GameServices.Data);
        }
        catch (NotSupportedException)
        {
            throw;
        }
        catch (Exception)
        {
            recoveredSlots.Add(slotId);
        }
    }

    private void EnsureInitialized()
    {
        catalog = catalog != null ? catalog : SaveAssetCatalog.GetDefault();
        if (catalog == null)
        {
            throw new InvalidOperationException("SaveAssetCatalog is not configured.");
        }

        storage = storage ?? new SaveFileStorage(Path.Combine(Application.persistentDataPath, "Saves"));
    }

    private GameSaveData CaptureProgress()
    {
        GameSaveData data = new GameSaveData{currentChapterId = GameServices.SceneFlow.CurrentChapterId, currentSceneId = GameServices.Data.GetSceneIdByPath(SceneManager.GetActiveScene().path), inventory = GameServices.Inventory.CaptureState(), puzzles = GameServices.PuzzleProgress.CaptureState(), albumIds = GameServices.Album.CaptureState()};
        GameServices.FlowProgress.CaptureState(data);
        GameServices.SceneFlow.CaptureChapterProgress(data);
        return data;
    }

    private void ApplyProgress(GameSaveData data)
    {
        GameServices.Inventory.RestoreState(data.inventory, catalog);
        GameServices.PuzzleProgress.RestoreState(data.puzzles);
        GameServices.FlowProgress.RestoreState(data, catalog);
        GameServices.Album.RestoreState(data.albumIds);
        GameServices.SceneFlow.RestoreChapterProgress(data);
        worlds.Clear();
        foreach (GameSaveData.ChapterWorld world in data.worlds)
        {
            worlds.Add(world.sceneId, world);
        }
    }

    private bool CanLoadNow()
    {
        GameState state = GameServices.Manager != null ? GameServices.Manager.CurrentState : GameState.Boot;
        return Application.isPlaying && isActiveAndEnabled && (state == GameState.Title || state == GameState.Playing) && GameServices.SceneFlow != null && !GameServices.SceneFlow.IsTransitioning && GameServices.Dialogue != null && !GameServices.Dialogue.IsPlaying && GameServices.Sequence != null && !GameServices.Sequence.IsRunning && GameServices.UI != null && !GameServices.UI.HasOpenPopup;
    }

    private void Finish(SaveResult result)
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        PlaytestLog.Record(PlaytestEventNames.SaveOperation, this, result: result.Success ? PlaytestResults.Success : PlaytestResults.Failed, reason: result.Message,
            targetId: result.SlotId, value: logOperation + (result.UsedBackup ? ":backup" : string.Empty),
            durationSeconds: Time.realtimeSinceStartupAsDouble - logOperationStartedAt);
#endif
        IsBusy = false;
        IsRestoring = false;
        PendingPlayer = null;
        TaskCompletionSource<SaveResult> completion = activeCompletion;
        activeCompletion = null;
        completion?.TrySetResult(result);
        OperationCompleted?.Invoke(result);
        if (!result.Success || result.SlotId == ManualSlot || result.UsedBackup)
        {
            EventBus.Publish(new InteractionBlockedEvent(result.Message));
        }
    }
}
