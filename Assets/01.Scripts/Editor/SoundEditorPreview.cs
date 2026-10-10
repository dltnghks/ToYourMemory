using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class SoundEditorPreview : IDisposable
{
    private static int backgroundPreviewCount;
    private static bool savedRunInBackground;
    private Scene previewScene;
    private AudioSource source;
    private SoundPlaybackSettings settings;
    private float gain;
    private bool loop;
    private double startedAt;
    private float lastPosition;
    private bool holdsBackgroundPreview;
    private bool waitingForAudioData;
    private double loadingStartedAt;

    public event Action<string> StatusChanged;
    public bool IsPlaying => source != null && (waitingForAudioData || source.isPlaying);
    public float PositionSeconds => waitingForAudioData ? settings.StartSeconds : source != null && source.clip != null
        ? source.timeSamples / (float)Mathf.Max(1, source.clip.frequency)
        : lastPosition;

    public SoundEditorPreview()
    {
        EditorApplication.update += Update;
    }

    public bool Play(SoundPlaybackSettings playbackSettings, float volume, float pitch, bool loopPreview)
    {
        Stop();
        if (EditorApplication.isPlayingOrWillChangePlaymode || playbackSettings.Clip == null)
        {
            StatusChanged?.Invoke("미리듣기는 게임 재생을 중지한 에디터에서 사용하세요.");
            return false;
        }

        settings = playbackSettings;
        gain = Mathf.Clamp01(volume);
        loop = loopPreview;
        AcquireBackgroundPreview();
        try
        {
            previewScene = EditorSceneManager.NewPreviewScene();
            GameObject previewObject = new GameObject("Sound Editor Preview") { hideFlags = HideFlags.HideAndDontSave };
            SceneManager.MoveGameObjectToScene(previewObject, previewScene);
            source = previewObject.AddComponent<AudioSource>();
            source.hideFlags = HideFlags.HideAndDontSave;
            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = 0f;
            source.ignoreListenerPause = true;
            source.ignoreListenerVolume = true;
            source.outputAudioMixerGroup = null;
            source.clip = settings.Clip;
            source.pitch = Mathf.Clamp(pitch, 0.01f, 3f);
            AudioListener listener = previewObject.AddComponent<AudioListener>();
            listener.hideFlags = HideFlags.HideAndDontSave;
            if (settings.Clip.loadState == AudioDataLoadState.Unloaded)
            {
                settings.Clip.LoadAudioData();
            }
            if (settings.Clip.loadState == AudioDataLoadState.Failed)
            {
                Stop();
                StatusChanged?.Invoke("음원 데이터를 불러오지 못했습니다.");
                return false;
            }
            waitingForAudioData = settings.Clip.loadState != AudioDataLoadState.Loaded;
            if (waitingForAudioData)
            {
                loadingStartedAt = EditorApplication.timeSinceStartup;
                EditorApplication.QueuePlayerLoopUpdate();
                StatusChanged?.Invoke("미리듣기 음원 데이터를 불러오는 중…");
            }
            else
            {
                StartRange();
                StatusChanged?.Invoke("구간 미리듣기 중 · 사용자 Mixer 볼륨과 별도로 재생합니다.");
            }
            return true;
        }
        catch (Exception exception)
        {
            Stop();
            StatusChanged?.Invoke("미리듣기를 시작하지 못했습니다: " + exception.Message);
            return false;
        }
    }

    public void SetLoop(bool value)
    {
        loop = value;
    }

    public void SetGain(float value)
    {
        gain = Mathf.Clamp01(value);
    }

    public void Stop()
    {
        try
        {
            if (source != null)
            {
                lastPosition = PositionSeconds;
                source.Stop();
                UnityEngine.Object.DestroyImmediate(source.gameObject);
            }
        }
        finally
        {
            source = null;
            waitingForAudioData = false;
            try
            {
                if (previewScene.IsValid())
                {
                    EditorSceneManager.ClosePreviewScene(previewScene);
                }
            }
            finally
            {
                previewScene = default;
                ReleaseBackgroundPreview();
            }
        }
    }

    public void Dispose()
    {
        EditorApplication.update -= Update;
        Stop();
    }

    private void StartRange()
    {
        source.timeSamples = settings.StartSample;
        source.volume = gain * settings.GetGain(settings.StartSeconds);
        startedAt = EditorApplication.timeSinceStartup;
        source.Play();
        EditorApplication.QueuePlayerLoopUpdate();
    }

    private void Update()
    {
        if (source == null)
        {
            if (holdsBackgroundPreview)
            {
                Stop();
            }
            return;
        }

        if (source.clip == null)
        {
            Stop();
            return;
        }

        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Stop();
            return;
        }

        EditorApplication.QueuePlayerLoopUpdate();
        if (waitingForAudioData)
        {
            if (source.clip.loadState == AudioDataLoadState.Loaded)
            {
                waitingForAudioData = false;
                StartRange();
                StatusChanged?.Invoke("구간 미리듣기 중 · 사용자 Mixer 볼륨과 별도로 재생합니다.");
            }
            else if (source.clip.loadState == AudioDataLoadState.Failed ||
                EditorApplication.timeSinceStartup - loadingStartedAt > 10d)
            {
                Stop();
                StatusChanged?.Invoke("음원 데이터를 불러오지 못했습니다. 미리듣기를 다시 시도하세요.");
            }
            return;
        }
        float position = PositionSeconds;
        source.volume = gain * settings.GetGain(position);
        double elapsed = EditorApplication.timeSinceStartup - startedAt;
        float expectedDuration = settings.DurationSeconds / source.pitch;
        bool atEnd = position >= settings.EndSeconds || (!source.isPlaying && elapsed > Mathf.Min(0.15f, expectedDuration));
        if (atEnd)
        {
            bool failedToStart = !source.isPlaying && elapsed + 0.05d < expectedDuration;
            if (loop && !failedToStart)
            {
                source.Stop();
                StartRange();
            }
            else
            {
                Stop();
                StatusChanged?.Invoke(failedToStart ? "에디터가 음원 재생을 시작하지 못했습니다. Audio 미리듣기 상태를 확인하세요." : "미리듣기 종료");
            }
        }
    }

    private void AcquireBackgroundPreview()
    {
        if (backgroundPreviewCount == 0)
        {
            savedRunInBackground = Application.runInBackground;
        }
        backgroundPreviewCount++;
        holdsBackgroundPreview = true;
        Application.runInBackground = true;
    }

    private void ReleaseBackgroundPreview()
    {
        if (!holdsBackgroundPreview)
        {
            return;
        }
        holdsBackgroundPreview = false;
        backgroundPreviewCount--;
        if (backgroundPreviewCount == 0)
        {
            Application.runInBackground = savedRunInBackground;
        }
    }
}
