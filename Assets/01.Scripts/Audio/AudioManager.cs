using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

[DisallowMultipleComponent]
public sealed class AudioManager : MonoBehaviour
{
    private const float MinimumMixerVolumeDb = -80f;
    private const float MinimumLinearVolume = 0.0001f;

    [Header("Mixer")]
    [SerializeField] private AudioMixerConfig mixerConfig;

    [Header("Definitions")]
    [SerializeField] private string resourcesDefinitionPath = "Audio";
    [SerializeField] private List<SoundDefinition> soundDefinitions = new List<SoundDefinition>();

    [Header("Sources")]
    [SerializeField] private AudioSource bgmSource;
    [SerializeField] private AudioSource ambienceSource;
    [SerializeField] private AudioSource uiSource;
    [SerializeField] private AudioSource sfxSource;
    [SerializeField] private int initialPooledSources = 8;

    [Header("Volumes")]
    [SerializeField, Range(0f, 1f)] private float masterVolume = 1f;
    [SerializeField, Range(0f, 1f)] private float bgmVolume = 1f;
    [SerializeField, Range(0f, 1f)] private float ambienceVolume = 1f;
    [SerializeField, Range(0f, 1f)] private float sfxVolume = 1f;
    [SerializeField, Range(0f, 1f)] private float uiVolume = 1f;
    [SerializeField, Range(0f, 1f)] private float voiceVolume = 1f;

    private readonly Dictionary<SoundId, SoundDefinition> definitionById = new Dictionary<SoundId, SoundDefinition>();
    private readonly List<AudioSource> pooledSources = new List<AudioSource>();
    private readonly Dictionary<AudioSource, SourceVolume> sourceVolumes = new Dictionary<AudioSource, SourceVolume>();
    private readonly Dictionary<int, float> sceneMusicDucks = new Dictionary<int, float>();
    private readonly List<LoopPlayback> loopPlaybacks = new List<LoopPlayback>();
    private readonly HashSet<AudioSource> loopSources = new HashSet<AudioSource>();
    private readonly List<RangePlayback> rangePlaybacks = new List<RangePlayback>();
    private readonly Dictionary<AudioSource, RangePlayback> playbackBySource = new Dictionary<AudioSource, RangePlayback>();
    private Coroutine bgmFadeRoutine;
    private Coroutine ambienceFadeRoutine;
    private Coroutine sceneMusicFadeRoutine;
    private int nextSceneMusicDuckId;
    private float sceneMusicBaseGainDb;
    private float sceneMusicGainDb;
    private bool hasSceneMusicGain;
    private bool hasValidMixerConfig;
    private bool mixerStarted;

    public float MasterVolume => masterVolume;
    public float BgmVolume => bgmVolume;
    public float AmbienceVolume => ambienceVolume;
    public float SfxVolume => sfxVolume;
    public float UiVolume => uiVolume;
    public float VoiceVolume => voiceVolume;

    private void Awake()
    {
        LoadMixerConfig();
        EnsureSources();
        LoadResourceDefinitions();
        RebuildDefinitions();
    }

    private void Start()
    {
        mixerStarted = true;
        ApplyMixerVolumes();
        hasSceneMusicGain = hasValidMixerConfig && mixerConfig.Mixer.GetFloat(
            AudioMixerConfig.SceneMusicGainParameter, out sceneMusicBaseGainDb);
        sceneMusicGainDb = sceneMusicBaseGainDb;
        if (hasValidMixerConfig && !hasSceneMusicGain)
        {
            GameDebugger.LogError("Audio mixer SceneMusic gain parameter is missing. Scene music attenuation is unavailable.", this);
        }

        RefreshSceneMusicGain(0f);
    }

    private void LoadMixerConfig()
    {
        if (mixerConfig == null)
        {
            mixerConfig = Resources.Load<AudioMixerConfig>(AudioMixerConfig.DefaultResourcePath);
        }

        hasValidMixerConfig = mixerConfig != null
            && mixerConfig.Mixer != null
            && IsValidMixerGroup(mixerConfig.MasterGroup)
            && IsValidMixerGroup(mixerConfig.BgmGroup)
            && IsValidMixerGroup(mixerConfig.SceneMusicGroup)
            && IsValidMixerGroup(mixerConfig.SfxGroup)
            && IsValidMixerGroup(mixerConfig.UiGroup)
            && IsValidMixerGroup(mixerConfig.AmbienceGroup)
            && IsValidMixerGroup(mixerConfig.VoiceGroup)
            && IsValidMixerGroup(mixerConfig.CinematicGroup);

        if (!hasValidMixerConfig)
        {
            GameDebugger.LogError("Audio mixer config is missing or incomplete. Managed audio is muted.", this);
        }
    }

    private void OnDisable()
    {
        while (loopPlaybacks.Count > 0)
        {
            loopPlaybacks[loopPlaybacks.Count - 1].Dispose();
        }

        if (bgmFadeRoutine != null)
        {
            StopCoroutine(bgmFadeRoutine);
            bgmFadeRoutine = null;
        }

        if (ambienceFadeRoutine != null)
        {
            StopCoroutine(ambienceFadeRoutine);
            ambienceFadeRoutine = null;
        }

        for (int i = rangePlaybacks.Count - 1; i >= 0; i--)
        {
            ReleasePlayback(rangePlaybacks[i], true);
        }

        if (sceneMusicFadeRoutine != null)
        {
            StopCoroutine(sceneMusicFadeRoutine);
            sceneMusicFadeRoutine = null;
        }

        if (sceneMusicDucks.Count > 0 || !Mathf.Approximately(sceneMusicGainDb, sceneMusicBaseGainDb))
        {
            ApplySceneMusicGain(sceneMusicBaseGainDb);
        }

        sceneMusicDucks.Clear();
    }

    private bool IsValidMixerGroup(AudioMixerGroup group)
    {
        return group != null && group.audioMixer == mixerConfig.Mixer;
    }

    private void LateUpdate()
    {
        bool isPaused = GameServices.Manager != null && GameServices.Manager.CurrentState == GameState.Paused;
        for (int i = loopPlaybacks.Count - 1; i >= 0; i--)
        {
            LoopPlayback playback = loopPlaybacks[i];
            if (!playback.UpdateSource(isPaused))
            {
                playback.Dispose();
            }
        }

        for (int i = rangePlaybacks.Count - 1; i >= 0; i--)
        {
            RangePlayback playback = rangePlaybacks[i];
            if (!playback.UpdateSource())
            {
                ReleasePlayback(playback, true);
            }
        }
    }

    private void LoadResourceDefinitions()
    {
        if (string.IsNullOrWhiteSpace(resourcesDefinitionPath))
        {
            return;
        }

        SoundDefinition[] loadedDefinitions = Resources.LoadAll<SoundDefinition>(resourcesDefinitionPath);
        for (int i = 0; i < loadedDefinitions.Length; i++)
        {
            SoundDefinition definition = loadedDefinitions[i];
            if (definition != null && !soundDefinitions.Contains(definition))
            {
                soundDefinitions.Add(definition);
            }
        }
    }

    public void RebuildDefinitions()
    {
        definitionById.Clear();

        for (int i = 0; i < soundDefinitions.Count; i++)
        {
            SoundDefinition definition = soundDefinitions[i];
            if (definition == null || definition.SoundId == SoundId.None)
            {
                continue;
            }

            if (definitionById.ContainsKey(definition.SoundId))
            {
                GameDebugger.LogWarning($"Duplicate sound id ignored: {definition.SoundId}", this);
                continue;
            }

            definitionById.Add(definition.SoundId, definition);
        }
    }

    public void Play(SoundId soundId)
    {
        Play(soundId, 1f);
    }

    public void Play(SoundId soundId, float volumeScale)
    {
        if (!TryGetDefinition(soundId, out SoundDefinition definition))
        {
            return;
        }

        PlayDefinition(definition, null, volumeScale);
    }

    // Coalesce one-shot requests without restarting an active voice.
    public void PlayIfNotPlaying(SoundId soundId)
    {
        if (TryGetDefinition(soundId, out SoundDefinition definition))
        {
            PlayDefinition(definition, null, 1f, false);
        }
    }

    public void PlayAt(SoundId soundId, Vector3 position)
    {
        PlayAt(soundId, position, 1f);
    }

    public void PlayAt(SoundId soundId, Vector3 position, float volumeScale)
    {
        if (!TryGetDefinition(soundId, out SoundDefinition definition))
        {
            return;
        }

        PlayDefinition(definition, position, volumeScale);
    }

    public void PlayClip(AudioClip clip, AudioChannel channel = AudioChannel.Sfx, float volume = 1f)
    {
        if (clip == null || !isActiveAndEnabled)
        {
            return;
        }

        AudioSource source = GetAvailablePooledSource();
        source.Stop();
        source.pitch = 1f;
        source.spatialBlend = 0f;
        source.clip = clip;
        source.loop = false;
        SetSourceVolume(source, channel, Mathf.Clamp01(volume));
        source.Play();
    }

    public void PlayClipAt(AudioClip clip, Vector3 position, AudioChannel channel = AudioChannel.Sfx, float volume = 1f, float spatialBlend = 1f)
    {
        if (clip == null || !isActiveAndEnabled)
        {
            return;
        }

        AudioSource source = GetAvailablePooledSource();
        source.Stop();
        source.transform.position = position;
        source.clip = clip;
        source.loop = false;
        source.pitch = 1f;
        source.spatialBlend = Mathf.Clamp01(spatialBlend);
        SetSourceVolume(source, channel, Mathf.Clamp01(volume));
        source.Play();
    }

    public void PlayBgm(SoundId soundId, float fadeSeconds = 0.5f)
    {
        PlayPersistent(soundId, bgmSource, AudioChannel.Bgm, fadeSeconds, ref bgmFadeRoutine);
    }

    public SoundPlaybackSettings GetPlaybackSettings(SoundId soundId, AudioClip clip)
    {
        return definitionById.TryGetValue(soundId, out SoundDefinition definition)
            ? definition.GetPlaybackSettings(clip) : SoundPlaybackSettings.Resolve(clip, null);
    }

    public IDisposable PlayLoop(SoundId soundId, Transform followTarget = null, float volumeScale = 1f)
    {
        if (!isActiveAndEnabled || !hasValidMixerConfig || soundId == SoundId.None ||
            !TryGetDefinition(soundId, out SoundDefinition definition))
        {
            return null;
        }

        AudioClip clip = definition.GetClip();
        if (clip == null)
        {
            return null;
        }

        SoundPlaybackSettings settings = definition.GetPlaybackSettings(clip);
        if (settings.Clip == null)
        {
            return null;
        }

        AudioSource source = GetAvailablePooledSource();
        source.transform.position = followTarget != null ? followTarget.position : transform.position;
        source.pitch = definition.GetPitch();
        source.spatialBlend = followTarget != null ? Mathf.Clamp01(definition.SpatialBlend) : 0f;
        LoopPlayback playback = new LoopPlayback(this, source, followTarget, definition.Channel != AudioChannel.Ui);
        loopPlaybacks.Add(playback);
        loopSources.Add(source);
        BeginPlayback(source, settings, definition.Channel,
            definition.Volume * Mathf.Clamp01(volumeScale), true);
        return playback;
    }

    public bool RouteSource(AudioSource source, AudioChannel channel, float gain)
    {
        if (source == null)
        {
            return false;
        }

        AssignOutputGroup(source, channel);
        source.volume = hasValidMixerConfig ? Mathf.Clamp01(gain) : 0f;
        return hasValidMixerConfig;
    }

    private void ReleaseLoop(LoopPlayback playback, AudioSource source)
    {
        if (!loopPlaybacks.Remove(playback))
        {
            return;
        }

        loopSources.Remove(source);
        if (source != null)
        {
            if (playbackBySource.TryGetValue(source, out RangePlayback rangePlayback))
            {
                ReleasePlayback(rangePlayback, true);
            }
        }
    }

    private void BeginPlayback(AudioSource source, SoundPlaybackSettings settings, AudioChannel channel, float gain, bool repeat)
    {
        if (playbackBySource.TryGetValue(source, out RangePlayback previous))
        {
            ReleasePlayback(previous, false);
        }

        source.Stop();
        source.clip = settings.Clip;
        source.loop = repeat && !settings.HasCustomRange;
        RangePlayback playback = new RangePlayback(this, source, settings, repeat);
        rangePlaybacks.Add(playback);
        playbackBySource.Add(source, playback);
        source.timeSamples = source.pitch < 0f ? settings.EndSample - 1 : settings.StartSample;
        SetSourceVolume(source, channel, gain);
        source.Play();
    }

    private void ReleasePlayback(RangePlayback playback, bool stopSource)
    {
        if (!rangePlaybacks.Remove(playback))
        {
            return;
        }

        AudioSource source = playback.Source;
        playbackBySource.Remove(source);
        sourceVolumes.Remove(source);
        if (source != null && stopSource && playback.OwnsClip)
        {
            source.Stop();
            source.clip = null;
            source.loop = false;
            source.volume = 0f;
        }
    }

    private void SetPlaybackPaused(AudioSource source, bool pause)
    {
        if (playbackBySource.TryGetValue(source, out RangePlayback playback))
        {
            playback.IsPaused = pause;
        }
    }

    public void PlayAmbience(SoundId soundId, float fadeSeconds = 0.5f)
    {
        PlayPersistent(soundId, ambienceSource, AudioChannel.Ambience, fadeSeconds, ref ambienceFadeRoutine);
    }

    public void StopBgm(float fadeSeconds = 0.5f)
    {
        StopPersistent(bgmSource, fadeSeconds, ref bgmFadeRoutine);
    }

    public void StopAmbience(float fadeSeconds = 0.5f)
    {
        StopPersistent(ambienceSource, fadeSeconds, ref ambienceFadeRoutine);
    }

    public void SetVolume(AudioChannel channel, float volume)
    {
        float clampedVolume = Mathf.Clamp01(volume);
        switch (channel)
        {
            case AudioChannel.Master:
                masterVolume = clampedVolume;
                break;
            case AudioChannel.Bgm:
                bgmVolume = clampedVolume;
                break;
            case AudioChannel.Ambience:
                ambienceVolume = clampedVolume;
                break;
            case AudioChannel.Sfx:
                sfxVolume = clampedVolume;
                break;
            case AudioChannel.Ui:
                uiVolume = clampedVolume;
                break;
            case AudioChannel.Voice:
                voiceVolume = clampedVolume;
                break;
            default:
                return;
        }

        ApplyMixerVolume(channel, clampedVolume);
    }

    public IDisposable DuckSceneMusic(float attenuationDb, float fadeSeconds = 0.25f)
    {
        if (!hasValidMixerConfig || !isActiveAndEnabled || (mixerStarted && !hasSceneMusicGain))
        {
            return null;
        }

        // Keep the original baseline while a previous request is still fading out.
        if (mixerStarted && sceneMusicDucks.Count == 0 && sceneMusicFadeRoutine == null &&
            mixerConfig.Mixer.GetFloat(AudioMixerConfig.SceneMusicGainParameter, out float currentGainDb))
        {
            sceneMusicBaseGainDb = currentGainDb;
            sceneMusicGainDb = currentGainDb;
        }

        int requestId = ++nextSceneMusicDuckId;
        sceneMusicDucks.Add(requestId, Mathf.Clamp(attenuationDb, MinimumMixerVolumeDb, 0f));
        RefreshSceneMusicGain(fadeSeconds);
        return new SceneMusicDuck(this, requestId, fadeSeconds);
    }

    private void ReleaseSceneMusicDuck(int requestId, float fadeSeconds)
    {
        if (!sceneMusicDucks.Remove(requestId))
        {
            return;
        }

        RefreshSceneMusicGain(fadeSeconds);
    }

    private void RefreshSceneMusicGain(float fadeSeconds)
    {
        if (!mixerStarted || !hasSceneMusicGain)
        {
            return;
        }

        float attenuationDb = 0f;
        foreach (float requestedAttenuation in sceneMusicDucks.Values)
        {
            attenuationDb = Mathf.Min(attenuationDb, requestedAttenuation);
        }

        float targetGainDb = Mathf.Max(MinimumMixerVolumeDb, sceneMusicBaseGainDb + attenuationDb);
        if (sceneMusicFadeRoutine != null)
        {
            StopCoroutine(sceneMusicFadeRoutine);
            sceneMusicFadeRoutine = null;
        }

        if (fadeSeconds <= 0f || Mathf.Approximately(sceneMusicGainDb, targetGainDb))
        {
            ApplySceneMusicGain(targetGainDb);
            return;
        }

        sceneMusicFadeRoutine = StartCoroutine(FadeSceneMusicGainRoutine(targetGainDb, fadeSeconds));
    }

    private IEnumerator FadeSceneMusicGainRoutine(float targetGainDb, float fadeSeconds)
    {
        float startGainDb = sceneMusicGainDb;
        float elapsed = 0f;
        while (elapsed < fadeSeconds)
        {
            elapsed += Time.unscaledDeltaTime;
            ApplySceneMusicGain(Mathf.Lerp(startGainDb, targetGainDb, elapsed / fadeSeconds));
            yield return null;
        }

        ApplySceneMusicGain(targetGainDb);
        sceneMusicFadeRoutine = null;
    }

    private void ApplySceneMusicGain(float gainDb)
    {
        if (!mixerStarted || !hasSceneMusicGain)
        {
            return;
        }

        if (!mixerConfig.Mixer.SetFloat(AudioMixerConfig.SceneMusicGainParameter, gainDb))
        {
            GameDebugger.LogError("Audio mixer SceneMusic gain parameter could not be set.", this);
            return;
        }

        sceneMusicGainDb = gainDb;
    }

    private void EnsureSources()
    {
        bgmSource = bgmSource != null ? bgmSource : CreateChildSource("BGM Source");
        ambienceSource = ambienceSource != null ? ambienceSource : CreateChildSource("Ambience Source");
        uiSource = uiSource != null ? uiSource : CreateChildSource("UI Source");
        sfxSource = sfxSource != null ? sfxSource : CreateChildSource("SFX Source");

        bgmSource.loop = true;
        ambienceSource.loop = true;
        uiSource.spatialBlend = 0f;
        sfxSource.spatialBlend = 0f;
        AssignOutputGroup(bgmSource, AudioChannel.Bgm);
        AssignOutputGroup(ambienceSource, AudioChannel.Ambience);
        AssignOutputGroup(uiSource, AudioChannel.Ui);
        AssignOutputGroup(sfxSource, AudioChannel.Sfx);

        while (pooledSources.Count < initialPooledSources)
        {
            pooledSources.Add(CreateChildSource($"Pooled SFX Source {pooledSources.Count + 1}"));
        }
    }

    private AudioSource CreateChildSource(string sourceName)
    {
        GameObject sourceObject = new GameObject(sourceName);
        sourceObject.transform.SetParent(transform, false);
        AudioSource source = sourceObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        AssignOutputGroup(source, AudioChannel.Sfx);
        return source;
    }

    private bool TryGetDefinition(SoundId soundId, out SoundDefinition definition)
    {
        if (definitionById.TryGetValue(soundId, out definition))
        {
            return true;
        }

        GameDebugger.LogWarning($"Sound definition not found: {soundId}", this);
        return false;
    }

    private void PlayDefinition(SoundDefinition definition, Vector3? position, float volumeScale, bool allowOverlap = true)
    {
        if (!isActiveAndEnabled)
        {
            return;
        }

        if (!allowOverlap)
        {
            for (int i = rangePlaybacks.Count - 1; i >= 0; i--)
            {
                RangePlayback playback = rangePlaybacks[i];
                if (playback.SoundId != definition.SoundId)
                {
                    continue;
                }

                if (playback.UpdateSource())
                {
                    return;
                }

                ReleasePlayback(playback, true);
            }
        }

        AudioClip clip = definition.GetClip();
        if (clip == null)
        {
            return;
        }

        SoundPlaybackSettings settings = definition.GetPlaybackSettings(clip);
        if (settings.Clip == null)
        {
            return;
        }

        AudioSource source = GetAvailablePooledSource();
        source.transform.position = position ?? transform.position;
        source.pitch = definition.GetPitch();
        source.spatialBlend = position.HasValue ? Mathf.Clamp01(definition.SpatialBlend) : 0f;
        BeginPlayback(source, settings, definition.Channel,
            definition.Volume * Mathf.Clamp01(volumeScale), false);
        playbackBySource[source].SoundId = definition.SoundId;
    }

    private void PlayPersistent(SoundId soundId, AudioSource source, AudioChannel channel, float fadeSeconds, ref Coroutine fadeRoutine)
    {
        if (!isActiveAndEnabled)
        {
            return;
        }

        if (!TryGetDefinition(soundId, out SoundDefinition definition))
        {
            return;
        }

        AudioClip clip = definition.GetClip();
        if (clip == null)
        {
            return;
        }

        SoundPlaybackSettings settings = definition.GetPlaybackSettings(clip);
        if (settings.Clip == null)
        {
            return;
        }

        if (fadeRoutine != null)
        {
            StopCoroutine(fadeRoutine);
        }

        fadeRoutine = StartCoroutine(FadePersistentRoutine(source, settings, channel,
            Mathf.Clamp01(definition.Volume), definition.GetPitch(), fadeSeconds));
    }

    private void StopPersistent(AudioSource source, float fadeSeconds, ref Coroutine fadeRoutine)
    {
        if (source == null)
        {
            return;
        }

        if (fadeRoutine != null)
        {
            StopCoroutine(fadeRoutine);
        }

        fadeRoutine = StartCoroutine(StopPersistentRoutine(source, fadeSeconds));
    }

    private IEnumerator FadePersistentRoutine(AudioSource source, SoundPlaybackSettings settings, AudioChannel channel, float clipVolume, float pitch, float fadeSeconds)
    {
        if (source.clip == settings.Clip && source.isPlaying &&
            playbackBySource.TryGetValue(source, out RangePlayback current) && current.Matches(settings))
        {
            yield break;
        }

        float startVolume = source.isPlaying && sourceVolumes.TryGetValue(source, out SourceVolume previous)
            ? previous.Gain : 0f;
        source.pitch = pitch;
        BeginPlayback(source, settings, channel, startVolume, true);

        yield return FadeVolumeRoutine(source, startVolume, clipVolume, fadeSeconds);
    }

    private IEnumerator StopPersistentRoutine(AudioSource source, float fadeSeconds)
    {
        float startVolume = sourceVolumes.TryGetValue(source, out SourceVolume volume) ? volume.Gain : 0f;
        yield return FadeVolumeRoutine(source, startVolume, 0f, fadeSeconds);
        if (playbackBySource.TryGetValue(source, out RangePlayback playback))
        {
            ReleasePlayback(playback, true);
        }
        else
        {
            source.Stop();
            source.clip = null;
        }
    }

    private IEnumerator FadeVolumeRoutine(AudioSource source, float startVolume, float targetVolume, float fadeSeconds)
    {
        AudioChannel channel = sourceVolumes.TryGetValue(source, out SourceVolume volume)
            ? volume.Channel : AudioChannel.Sfx;
        if (fadeSeconds <= 0f)
        {
            SetSourceVolume(source, channel, targetVolume);
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < fadeSeconds)
        {
            elapsed += Time.unscaledDeltaTime;
            SetSourceVolume(source, channel, Mathf.Lerp(startVolume, targetVolume, elapsed / fadeSeconds));
            yield return null;
        }

        SetSourceVolume(source, channel, targetVolume);
    }

    private AudioSource GetDefaultSource(AudioChannel channel)
    {
        switch (channel)
        {
            case AudioChannel.Ui:
                return uiSource;
            case AudioChannel.Bgm:
                return bgmSource;
            case AudioChannel.Ambience:
                return ambienceSource;
            default:
                return sfxSource;
        }
    }

    private AudioSource GetAvailablePooledSource()
    {
        for (int i = 0; i < pooledSources.Count; i++)
        {
            if (pooledSources[i] != null && !pooledSources[i].isPlaying && !loopSources.Contains(pooledSources[i]) &&
                !playbackBySource.ContainsKey(pooledSources[i]))
            {
                return pooledSources[i];
            }
        }

        AudioSource source = CreateChildSource($"Pooled SFX Source {pooledSources.Count + 1}");
        pooledSources.Add(source);
        return source;
    }

    private AudioMixerGroup GetOutputGroup(AudioChannel channel)
    {
        if (!hasValidMixerConfig)
        {
            return null;
        }

        switch (channel)
        {
            case AudioChannel.Master:
                return mixerConfig.MasterGroup;
            case AudioChannel.Bgm:
                return mixerConfig.SceneMusicGroup;
            case AudioChannel.Ambience:
                return mixerConfig.AmbienceGroup;
            case AudioChannel.Sfx:
                return mixerConfig.SfxGroup;
            case AudioChannel.Ui:
                return mixerConfig.UiGroup;
            case AudioChannel.Voice:
                return mixerConfig.VoiceGroup;
            default:
                return mixerConfig.SfxGroup;
        }
    }

    private void AssignOutputGroup(AudioSource source, AudioChannel channel)
    {
        source.outputAudioMixerGroup = GetOutputGroup(channel);
        source.ignoreListenerPause = channel == AudioChannel.Ui;
        if (!hasValidMixerConfig)
        {
            source.volume = 0f;
        }
    }

    private void ApplyMixerVolumes()
    {
        ApplyMixerVolume(AudioChannel.Master, masterVolume);
        ApplyMixerVolume(AudioChannel.Bgm, bgmVolume);
        ApplyMixerVolume(AudioChannel.Sfx, sfxVolume);
        ApplyMixerVolume(AudioChannel.Ui, uiVolume);
        ApplyMixerVolume(AudioChannel.Ambience, ambienceVolume);
        ApplyMixerVolume(AudioChannel.Voice, voiceVolume);
    }

    private void ApplyMixerVolume(AudioChannel channel, float volume)
    {
        // Settings may arrive before Start; apply the cached values once the mixer is ready.
        if (!mixerStarted || !hasValidMixerConfig)
        {
            return;
        }

        string parameter;
        switch (channel)
        {
            case AudioChannel.Master:
                parameter = AudioMixerConfig.MasterVolumeParameter;
                break;
            case AudioChannel.Bgm:
                parameter = AudioMixerConfig.BgmVolumeParameter;
                break;
            case AudioChannel.Sfx:
                parameter = AudioMixerConfig.SfxVolumeParameter;
                break;
            case AudioChannel.Ui:
                parameter = AudioMixerConfig.UiVolumeParameter;
                break;
            case AudioChannel.Ambience:
                parameter = AudioMixerConfig.AmbienceVolumeParameter;
                break;
            case AudioChannel.Voice:
                parameter = AudioMixerConfig.VoiceVolumeParameter;
                break;
            default:
                return;
        }

        float decibels = Mathf.Max(MinimumMixerVolumeDb, 20f * Mathf.Log10(Mathf.Max(MinimumLinearVolume, Mathf.Clamp01(volume))));
        if (!mixerConfig.Mixer.SetFloat(parameter, decibels))
        {
            GameDebugger.LogError($"Audio mixer volume parameter could not be set: {parameter}", this);
        }
    }

    private void SetSourceVolume(AudioSource source, AudioChannel channel, float gain)
    {
        sourceVolumes[source] = new SourceVolume(channel, gain);
        AssignOutputGroup(source, channel);
        float rangeGain = playbackBySource.TryGetValue(source, out RangePlayback playback) ? playback.GetRangeGain() : 1f;
        source.volume = hasValidMixerConfig ? gain * rangeGain : 0f;
    }

    private sealed class RangePlayback
    {
        private readonly AudioManager manager;
        private readonly SoundPlaybackSettings settings;
        private readonly bool repeat;

        public RangePlayback(AudioManager manager, AudioSource source, SoundPlaybackSettings settings, bool repeat)
        {
            this.manager = manager;
            Source = source;
            this.settings = settings;
            this.repeat = repeat;
        }

        public AudioSource Source { get; }
        public SoundId SoundId { get; set; }
        public bool IsPaused { get; set; }
        public bool OwnsClip => Source != null && Source.clip == settings.Clip;

        public bool Matches(SoundPlaybackSettings other)
        {
            return settings.Clip == other.Clip && settings.StartSample == other.StartSample &&
                settings.EndSample == other.EndSample && settings.FadeInSeconds == other.FadeInSeconds &&
                settings.FadeOutSeconds == other.FadeOutSeconds;
        }

        public float GetRangeGain()
        {
            return settings.GetGain((float)Source.timeSamples / settings.Clip.frequency);
        }

        public bool UpdateSource()
        {
            if (Source == null || Source.clip != settings.Clip || !Source.gameObject.activeInHierarchy || !Source.enabled)
            {
                return false;
            }

            if (IsPaused || (AudioListener.pause && !Source.ignoreListenerPause))
            {
                return true;
            }

            int sample = Source.timeSamples;
            bool reverse = Source.pitch < 0f;
            bool crossedEnd = reverse ? sample < settings.StartSample : sample >= settings.EndSample;
            // Pause retains the native playback position; natural completion resets it to zero.
            if (!Source.isPlaying && sample > 0 && sample >= settings.StartSample && sample < settings.EndSample)
            {
                return true;
            }

            if (crossedEnd || !Source.isPlaying)
            {
                if (!repeat)
                {
                    return false;
                }

                int sampleCount = settings.EndSample - settings.StartSample;
                int offset = reverse ? settings.StartSample - sample - 1 : sample - settings.EndSample;
                offset = Mathf.Max(0, offset) % sampleCount;
                Source.timeSamples = reverse ? settings.EndSample - 1 - offset : settings.StartSample + offset;
                if (!Source.isPlaying)
                {
                    Source.Play();
                }
            }

            if (manager.sourceVolumes.TryGetValue(Source, out SourceVolume volume))
            {
                Source.volume = manager.hasValidMixerConfig ? volume.Gain * GetRangeGain() : 0f;
            }

            return true;
        }
    }

    private sealed class LoopPlayback : IDisposable
    {
        private AudioManager manager;
        private readonly AudioSource source;
        private readonly Transform followTarget;
        private readonly bool followsTarget;
        private readonly bool pauseWithGame;
        private bool isPaused;

        public LoopPlayback(AudioManager manager, AudioSource source, Transform followTarget, bool pauseWithGame)
        {
            this.manager = manager;
            this.source = source;
            this.followTarget = followTarget;
            followsTarget = followTarget != null;
            this.pauseWithGame = pauseWithGame;
        }

        public bool UpdateSource(bool pause)
        {
            pause = pause && pauseWithGame;
            if (source == null || !source.gameObject.activeInHierarchy || !source.enabled ||
                !manager.playbackBySource.ContainsKey(source) ||
                (followsTarget && (followTarget == null || !followTarget.gameObject.activeInHierarchy)))
            {
                return false;
            }

            if (followsTarget)
            {
                source.transform.position = followTarget.position;
            }

            if (pause != isPaused)
            {
                if (pause)
                {
                    source.Pause();
                }
                else
                {
                    source.UnPause();
                }

                isPaused = pause;
                manager.SetPlaybackPaused(source, pause);
            }

            return true;
        }

        public void Dispose()
        {
            if (manager != null)
            {
                manager.ReleaseLoop(this, source);
                manager = null;
            }
        }
    }

    private sealed class SceneMusicDuck : IDisposable
    {
        private AudioManager manager;
        private readonly int requestId;
        private readonly float fadeSeconds;

        public SceneMusicDuck(AudioManager manager, int requestId, float fadeSeconds)
        {
            this.manager = manager;
            this.requestId = requestId;
            this.fadeSeconds = fadeSeconds;
        }

        public void Dispose()
        {
            if (manager != null)
            {
                manager.ReleaseSceneMusicDuck(requestId, fadeSeconds);
                manager = null;
            }
        }
    }

    private readonly struct SourceVolume
    {
        public SourceVolume(AudioChannel channel, float gain)
        {
            Channel = channel;
            Gain = gain;
        }

        public AudioChannel Channel { get; }
        public float Gain { get; }
    }
}
