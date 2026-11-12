#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

[DisallowMultipleComponent]
public sealed class PlaytestLogUploader : MonoBehaviour
{
    private const double QuitUploadTimeoutSeconds = 10d;
    private const double ConfirmedQuitTimeoutSeconds = 30d;
    private UnityWebRequest activeRequest;
    private PlaytestLogUploadSettings settings;
    private PlaytestLogUploadQueue queue;
    private Action requestQuit = Application.Quit;
    private bool quitting;
    private bool allowQuit;
    private bool quitUploadFinished;
    private bool quitUploadSucceeded;
    private bool requireConfirmedUpload;
    private bool quitSessionSaved = true;
    private bool previousRunInBackground;
    private double quitDeadline;

    public enum QuitUploadState
    {
        None,
        Uploading,
        Failed,
        Completed
    }

    public QuitUploadState QuitState { get; private set; }
    public event Action<QuitUploadState> QuitStateChanged;

    private void OnEnable()
    {
        if (PlaytestLogRecorder.SupportsCollection(Application.isEditor, Debug.isDebugBuild))
        {
            Application.wantsToQuit += HandleWantsToQuit;
            StartCoroutine(UploadRoutine(false));
        }
    }

    private void OnDisable()
    {
        Application.wantsToQuit -= HandleWantsToQuit;
        StopUploads();
        if (quitting && !allowQuit)
        {
            if (requireConfirmedUpload)
            {
                FailConfirmedQuit();
            }
            else
            {
                FinishQuit();
            }
        }
    }

    private void StopUploads()
    {
        UnityWebRequest request = activeRequest;
        activeRequest = null;
        request?.Abort();
        StopAllCoroutines();
        request?.Dispose();
    }

    private bool HandleWantsToQuit()
    {
        if (allowQuit)
        {
            return true;
        }
        if (quitting)
        {
            return false;
        }

        BeginQuit();
        return false;
    }

    public void RequestQuitAfterUpload()
    {
        if (allowQuit)
        {
            return;
        }

        bool upgrading = !requireConfirmedUpload;
        requireConfirmedUpload = true;
        if (!quitting)
        {
            BeginQuit();
        }
        else if (upgrading)
        {
            quitDeadline = Time.realtimeSinceStartupAsDouble + ConfirmedQuitTimeoutSeconds;
        }
    }

    public void RetryQuitUpload()
    {
        if (quitting && QuitState == QuitUploadState.Failed && isActiveAndEnabled)
        {
            StartQuitAttempt();
        }
    }

    public void QuitKeepingLocalLogs()
    {
        if (quitting && QuitState == QuitUploadState.Failed)
        {
            FinishQuit();
        }
    }

    private void BeginQuit()
    {
        quitting = true;
        previousRunInBackground = Application.runInBackground;
        quitSessionSaved = PlaytestLogRecorder.PrepareForQuit();
        StartQuitAttempt();
    }

    private void StartQuitAttempt()
    {
        StopUploads();
        quitUploadFinished = false;
        quitUploadSucceeded = false;
        quitDeadline = Time.realtimeSinceStartupAsDouble +
            (requireConfirmedUpload ? ConfirmedQuitTimeoutSeconds : QuitUploadTimeoutSeconds);
        Application.runInBackground = true;
        SetQuitState(QuitUploadState.Uploading);
        StartCoroutine(UploadBeforeQuit());
    }

    private void Update()
    {
        if (!quitting || allowQuit || QuitState == QuitUploadState.Failed)
        {
            return;
        }

        if (quitUploadFinished || Time.realtimeSinceStartupAsDouble >= quitDeadline)
        {
            if (requireConfirmedUpload && (!quitUploadFinished || !quitUploadSucceeded || !quitSessionSaved))
            {
                FailConfirmedQuit();
                return;
            }
            if (!quitUploadFinished)
            {
                Debug.LogWarning("[PlaytestLog] Exit upload timed out. Pending logs will be retried next launch.", this);
            }
            FinishQuit();
        }
    }

    private void FailConfirmedQuit()
    {
        StopUploads();
        Application.runInBackground = previousRunInBackground;
        SetQuitState(QuitUploadState.Failed);
    }

    private void SetQuitState(QuitUploadState state)
    {
        if (QuitState != state)
        {
            QuitState = state;
            QuitStateChanged?.Invoke(state);
        }
    }

    private void FinishQuit()
    {
        if (allowQuit)
        {
            return;
        }

        allowQuit = true;
        StopUploads();
        Application.runInBackground = previousRunInBackground;
        if (quitUploadSucceeded && quitSessionSaved)
        {
            SetQuitState(QuitUploadState.Completed);
        }
        requestQuit();
    }

    private IEnumerator UploadBeforeQuit()
    {
        // Let the first quit request return false before issuing the final quit.
        yield return null;
        yield return UploadRoutine(true);
        quitUploadFinished = true;
    }

    private IEnumerator LoadSettings()
    {
        if (settings != null && settings.IsConfigured)
        {
            yield break;
        }

        string path = Path.Combine(Application.streamingAssetsPath, PlaytestLogUploadSettings.FileName);
        string url = path.Contains("://") ? path : new Uri(path).AbsoluteUri;
        using (UnityWebRequest configuration = UnityWebRequest.Get(url))
        {
            configuration.timeout = 15;
            activeRequest = configuration;
            yield return configuration.SendWebRequest();
            activeRequest = null;
            if (configuration.result != UnityWebRequest.Result.Success)
            {
                Debug.LogWarning("[PlaytestLog] Upload settings are unavailable. Local logs will be retained.", this);
                yield break;
            }

            settings = null;
            try
            {
                settings = JsonUtility.FromJson<PlaytestLogUploadSettings>(configuration.downloadHandler.text);
            }
            catch (ArgumentException)
            {
            }
        }
    }

    private IEnumerator UploadRoutine(bool beforeQuit)
    {
        yield return LoadSettings();
        if (settings == null || !settings.IsConfigured)
        {
            Debug.LogWarning("[PlaytestLog] Upload endpoint is not configured. Local logs will be retained.", this);
            yield break;
        }

        settings.ClampValues();
        queue = queue ?? new PlaytestLogUploadQueue(PlaytestLogRecorder.LogDirectory);
        while (isActiveAndEnabled)
        {
            if (!queue.TryReadNextBatch(settings.batchSize, out PlaytestLogUploadQueue.Batch batch))
            {
                if (!string.IsNullOrEmpty(queue.LastError))
                {
                    Debug.LogWarning("[PlaytestLog] Could not read pending logs: " + queue.LastError, this);
                    yield break;
                }
                if (beforeQuit)
                {
                    quitUploadSucceeded = true;
                    yield break;
                }
                yield return new WaitForSecondsRealtime(settings.uploadIntervalSeconds);
                continue;
            }

            batch.uploadToken = settings.uploadToken;
            byte[] body = Encoding.UTF8.GetBytes(JsonUtility.ToJson(batch));
            bool confirmed = false;
            for (int attempt = 0; attempt < settings.maximumAttempts && !confirmed; attempt++)
            {
                using (UnityWebRequest request = new UnityWebRequest(settings.endpointUrl, "POST"))
                {
                    request.uploadHandler = new UploadHandlerRaw(body);
                    request.downloadHandler = new DownloadHandlerBuffer();
                    request.SetRequestHeader("Content-Type", "application/json; charset=utf-8");
                    request.timeout = settings.timeoutSeconds;
                    activeRequest = request;
                    yield return request.SendWebRequest();
                    activeRequest = null;
                    PlaytestLogUploadQueue.Receipt receipt = null;
                    if (request.result == UnityWebRequest.Result.Success)
                    {
                        try
                        {
                            receipt = JsonUtility.FromJson<PlaytestLogUploadQueue.Receipt>(request.downloadHandler.text);
                        }
                        catch (ArgumentException)
                        {
                        }
                    }

                    if (PlaytestLogUploadQueue.IsValidReceipt(batch, receipt))
                    {
                        confirmed = queue.Confirm(batch, receipt);
                        if (!confirmed)
                        {
                            Debug.LogWarning("[PlaytestLog] Could not save the upload receipt. Pending logs will be retried next launch.", this);
                            yield break;
                        }
                        if (beforeQuit && requireConfirmedUpload)
                        {
                            // Keep draining a large backlog while receipts continue to arrive.
                            quitDeadline = Time.realtimeSinceStartupAsDouble + ConfirmedQuitTimeoutSeconds;
                        }
                    }
                    else if (receipt != null && (receipt.error == "unauthorized" || receipt.error == "invalid_payload" ||
                        receipt.error == "wrong_build" || receipt.error == "sequence_gap"))
                    {
                        Debug.LogWarning("[PlaytestLog] Upload rejected (" + receipt.error + "). Local logs will be retained.", this);
                        yield break;
                    }
                }

                if (!confirmed)
                {
                    yield return new WaitForSecondsRealtime(beforeQuit ? 0.5f : Mathf.Min(60f, 5f * Mathf.Pow(2f, attempt)));
                }
            }

            if (!confirmed)
            {
                Debug.LogWarning("[PlaytestLog] Upload retry limit reached. Pending logs will be retried next launch.", this);
                yield break;
            }
            if (!beforeQuit)
            {
                yield return new WaitForSecondsRealtime(settings.uploadIntervalSeconds);
            }
        }
    }
}
#endif
