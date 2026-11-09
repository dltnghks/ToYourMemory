using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class MusicBoxPuzzlePopup : PuzzlePopupBase
{
    private static readonly Color SuccessFeedbackColor = new Color(0.35f, 1f, 0.45f, 1f);

    [Header("Mixer")]
    [SerializeField] private AudioMixerConfig mixerConfig;
    [SerializeField, Range(-80f, 0f)] private float sceneMusicAttenuationDb = -12f;
    [SerializeField, Min(0f)] private float sceneMusicFadeSeconds = 0.25f;

    [Header("Music Box Rhythm")]
    [SerializeField] private RectTransform nodeLine;
    [SerializeField] private RectTransform nodeStartPoint;
    [SerializeField] private RectTransform nodeEndPoint;
    [SerializeField] private RectTransform checkPoint;
    [SerializeField] private MusicBoxRhythmNode node;
    [SerializeField] private MusicBoxRhythmChart rhythmChart;
    [SerializeField] private AudioSource musicSource;
    [SerializeField] private AudioClip musicClip;
    [SerializeField] private RectTransform frequencyGroup;
    [SerializeField] private float frequencyMaxHeight = 120f;
    [SerializeField] private int spectrumSampleCount = 512;
    [SerializeField] private float frequencyGain = 35f;
    [SerializeField, Min(1f)] private float highFrequencyGain = 3f;
    [SerializeField, Min(0.1f)] private float highFrequencyCurve = 1.5f;
    [SerializeField, Range(0f, 0.1f)] private float frequencyNoiseGate = 0.012f;
    [SerializeField] private float frequencyRiseSpeed = 24f;
    [SerializeField] private float frequencyFallSpeed = 9f;
    [SerializeField] private float travelDuration = 1.5f;
    [SerializeField] private float hitWindow = 0.16f;
    [SerializeField] private int maxMistakes = 3;

    [Header("Miss Feedback")]
    [SerializeField] private SoundId missSoundId = SoundId.MusicBoxMiss;
    [SerializeField, Min(0.01f)] private float missFeedbackDuration = 0.24f;
    [SerializeField, Range(0f, 1f)] private float missFrequencyHeightRatio = 0.9f;
    [SerializeField, Range(0f, 1f)] private float missFrequencyJitter = 0.75f;

    [Header("Clear Presentation")]
    [SerializeField] private PuzzleClearPresentationBase clearPresentation;

    private readonly List<ActiveNote> activeNotes = new List<ActiveNote>();
    private Vector3 spawnPosition;
    private Vector3 checkPointPosition;
    private Vector3 exitPosition;
    private float checkPointProgress;
    private float totalTravelDuration;
    private float exitTravelDuration;
    private float elapsedTime;
    private double songStartDspTime;
    private SoundPlaybackSettings playbackSettings;
    private float playbackPitch = 1f;
    private float playbackGain;
    private bool hasPlaybackGain;
    private int nextNoteIndex;
    private int endNoteIndex;
    private int mistakeCount;
    private bool isPlaying;
    private bool hasValidMusicOutput;
    private IDisposable sceneMusicDuck;
    private Coroutine playRoutine;
    private bool isClearing;
    private Coroutine clearSequenceRoutine;
    private readonly List<RectTransform> frequencyBlocks = new List<RectTransform>();
    private float[] frequencyHeights = Array.Empty<float>();
    private float missFeedbackStartTime = float.NegativeInfinity;
    [SerializeField] private float[] spectrumData;

    public MusicBoxRhythmChart RhythmChart => rhythmChart;
    public bool IsRhythmPlaying => isPlaying;
    public float SongTime => isPlaying ? GetSongTime() : elapsedTime;
    public int MistakeCount => mistakeCount;
    public int JudgementCount { get; private set; }
    public bool LastJudgementSucceeded { get; private set; }
    public bool LastJudgementWasInput { get; private set; }
    public float LastJudgementOffsetSeconds { get; private set; } = float.NaN;
    public float LastJudgementTargetTime { get; private set; } = float.NaN;

    private sealed class ActiveNote
    {
        public float HitTime;
        public MusicBoxRhythmNode Node;
        public bool IsRuntimeClone;
        public bool MissRegistered;
    }

    protected override void Awake()
    {
        base.Awake();
        RebuildReferences();
        clearPresentation?.ResetPresentation();
        CacheLinePositions();
        node?.Hide();
        RebuildFrequencyBlocks();
        spectrumSampleCount = Mathf.ClosestPowerOfTwo(Mathf.Clamp(spectrumSampleCount, 64, 8192));
        spectrumData = new float[spectrumSampleCount];
    }

    protected override void OnPuzzleInitialized(PuzzleController controller)
    {
        base.OnPuzzleInitialized(controller);
        StopClearSequence();
        StopPlayback();

        if (controller != null && controller.IsSolved)
        {
            clearPresentation?.ShowCompleted();
            PuzzleItemPickup[] pickups = GetComponentsInChildren<PuzzleItemPickup>(true);
            for (int i = 0; i < pickups.Length; i++)
            {
                pickups[i].RefreshState();
            }
        }

    }

    private void OnDisable()
    {
        StopClearSequence();
        StopPlayback();
    }

    protected override void OnShow()
    {
        base.OnShow();
        if (Controller != null && Controller.State == PuzzleState.Available && !isPlaying && !isClearing)
        {
            StartPlayback();
        }
    }

    protected override void OnHide()
    {
        StopClearSequence();
        StopPlayback();
        base.OnHide();
    }

    private void Update()
    {
        if (!isPlaying || Controller == null || Controller.State != PuzzleState.InProgress ||
            GetSongTime() >= playbackSettings.EndSeconds)
        {
            return;
        }

        if (UnityEngine.InputSystem.Mouse.current != null &&
            UnityEngine.InputSystem.Mouse.current.leftButton.wasPressedThisFrame)
        {
            TryHitNote();
        }
    }

    public void StartPlayback()
    {
        if (Controller == null || Controller.IsSolved)
        {
            return;
        }

        if (isPlaying || isClearing || rhythmChart == null || rhythmChart.NoteTimes == null || rhythmChart.NoteTimes.Count == 0)
        {
            return;
        }

        if (!hasValidMusicOutput)
        {
            return;
        }

        if (musicSource == null || musicSource.clip == null)
        {
            Debug.LogError("Music box rhythm audio clip is missing.", this);
            return;
        }

        playbackSettings = GameServices.Audio != null
            ? GameServices.Audio.GetPlaybackSettings(SoundId.Chapter01MusicBox, musicSource.clip)
            : SoundPlaybackSettings.Resolve(musicSource.clip, null);
        playbackPitch = musicSource.pitch;
        if (float.IsNaN(playbackPitch) || float.IsInfinity(playbackPitch) || playbackPitch <= 0f)
        {
            GameDebugger.LogError("Music box rhythm playback requires a positive pitch.", this);
            return;
        }

        FindPlaybackNoteRange();
        if (nextNoteIndex >= endNoteIndex)
        {
            GameDebugger.LogWarning("Music box playback range contains no rhythm notes. Adjust the sound range or chart.", this);
            return;
        }

        CacheLinePositions();
        songStartDspTime = AudioSettings.dspTime + Mathf.Max(0.1f, travelDuration);
        elapsedTime = GetSongTime();
        mistakeCount = 0;
        JudgementCount = 0;
        LastJudgementOffsetSeconds = float.NaN;
        LastJudgementTargetTime = float.NaN;
        ResetFrequency();
        isPlaying = true;
        PlaytestLog.Record(PlaytestEventNames.RhythmStarted, this, quantity: endNoteIndex - nextNoteIndex);
        playbackGain = musicSource.volume;
        hasPlaybackGain = true;
        musicSource.Stop();
        musicSource.timeSamples = playbackSettings.StartSample;
        musicSource.volume = playbackGain * playbackSettings.GetGain(playbackSettings.StartSeconds);
        musicSource.PlayScheduled(songStartDspTime);
        musicSource.SetScheduledEndTime(songStartDspTime + playbackSettings.DurationSeconds / playbackPitch);
        sceneMusicDuck = GameServices.Audio?.DuckSceneMusic(sceneMusicAttenuationDb, sceneMusicFadeSeconds);
        playRoutine = StartCoroutine(PlaybackRoutine());
    }

    private float GetSongTime()
    {
        return playbackSettings.StartSeconds + (float)(AudioSettings.dspTime - songStartDspTime) * playbackPitch;
    }

    private void FindPlaybackNoteRange()
    {
        IReadOnlyList<float> noteTimes = rhythmChart.NoteTimes;
        nextNoteIndex = 0;
        while (nextNoteIndex < noteTimes.Count && noteTimes[nextNoteIndex] < playbackSettings.StartSeconds)
        {
            nextNoteIndex++;
        }

        endNoteIndex = nextNoteIndex;
        while (endNoteIndex < noteTimes.Count && noteTimes[endNoteIndex] < playbackSettings.EndSeconds)
        {
            endNoteIndex++;
        }
    }

    private IEnumerator PlaybackRoutine()
    {
        while (isPlaying)
        {
            elapsedTime = GetSongTime();
            musicSource.volume = playbackGain * playbackSettings.GetGain(Mathf.Max(playbackSettings.StartSeconds, elapsedTime));
            if (elapsedTime >= playbackSettings.EndSeconds)
            {
                elapsedTime = playbackSettings.EndSeconds;
                FinishSong();
                yield break;
            }

            SpawnDueNotes();
            UpdateActiveNotes();
            UpdateFrequency();

            if (!isPlaying)
            {
                yield break;
            }

            yield return null;
        }
    }

    private void SpawnDueNotes()
    {
        IReadOnlyList<float> noteTimes = rhythmChart.NoteTimes;
        while (nextNoteIndex < endNoteIndex &&
               elapsedTime >= noteTimes[nextNoteIndex] - travelDuration)
        {
            if (node == null)
            {
                FailPuzzle();
                return;
            }

            MusicBoxRhythmNode spawnedNode = node;
            bool isRuntimeClone = node.IsActive;
            if (isRuntimeClone)
            {
                spawnedNode = Instantiate(node, nodeLine);
                spawnedNode.InitializeFromTemplate(node);
            }

            ActiveNote activeNote = new ActiveNote
            {
                HitTime = noteTimes[nextNoteIndex],
                Node = spawnedNode,
                IsRuntimeClone = isRuntimeClone
            };
            spawnedNode.Show();
            spawnedNode.SetWorldPosition(spawnPosition);
            activeNotes.Add(activeNote);
            nextNoteIndex++;
        }
    }

    private void UpdateActiveNotes()
    {
        for (int i = activeNotes.Count - 1; i >= 0; i--)
        {
            ActiveNote activeNote = activeNotes[i];
            float approachProgress = (elapsedTime - (activeNote.HitTime - travelDuration)) /
                Mathf.Max(0.01f, travelDuration);
            float exitProgress = (elapsedTime - activeNote.HitTime) / exitTravelDuration;
            Vector3 position = elapsedTime <= activeNote.HitTime
                ? Vector3.LerpUnclamped(spawnPosition, checkPointPosition, approachProgress)
                : Vector3.LerpUnclamped(checkPointPosition, exitPosition, exitProgress);
            activeNote.Node.SetWorldPosition(position);
            activeNote.Node.SetPassedCheckPoint(elapsedTime >= activeNote.HitTime);

            if (!activeNote.MissRegistered && elapsedTime > activeNote.HitTime + hitWindow)
            {
                activeNote.MissRegistered = true;
                RecordJudgement(activeNote.HitTime, elapsedTime - activeNote.HitTime, false, false);
                RegisterMistake();
                if (!isPlaying)
                {
                    return;
                }
            }

            if (exitProgress >= 1f)
            {
                RemoveNoteAt(i);
            }
        }
    }

    private void TryHitNote()
    {
        if (!isPlaying)
        {
            return;
        }

        ActiveNote bestNote = null;
        float bestOffset = float.MaxValue;
        float inputTime = GetSongTime();

        for (int i = 0; i < activeNotes.Count; i++)
        {
            float offset = Mathf.Abs(inputTime - activeNotes[i].HitTime);
            if (offset < bestOffset)
            {
                bestNote = activeNotes[i];
                bestOffset = offset;
            }
        }

        if (bestNote == null || bestOffset > hitWindow)
        {
            RecordJudgement(bestNote != null ? bestNote.HitTime : float.NaN,
                bestNote != null ? inputTime - bestNote.HitTime : float.NaN, false, true);
            RegisterMistake();
            return;
        }

        RecordJudgement(bestNote.HitTime, inputTime - bestNote.HitTime, true, true);
        int noteIndex = activeNotes.IndexOf(bestNote);
        if (noteIndex >= 0)
        {
            RemoveNoteAt(noteIndex, true, SuccessFeedbackColor, true);
        }
    }

    private void RegisterMistake()
    {
        if (!isPlaying)
        {
            return;
        }

        mistakeCount++;
        PlayMissFeedback();
        if (mistakeCount >= Mathf.Max(1, maxMistakes))
        {
            FailPuzzle();
        }
    }

    private void PlayMissFeedback()
    {
        missFeedbackStartTime = Time.unscaledTime;
        if (missSoundId != SoundId.None)
        {
            GameServices.Audio?.Play(missSoundId);
        }
    }

    private void RecordJudgement(float targetTime, float offsetSeconds, bool succeeded, bool wasInput)
    {
        PlaytestLog.Record(PlaytestEventNames.RhythmJudgement, this, result: succeeded ? PlaytestResults.Hit : wasInput ? PlaytestResults.WrongTiming : PlaytestResults.Missed,
            durationSeconds: float.IsNaN(offsetSeconds) || float.IsInfinity(offsetSeconds) ? -1d : offsetSeconds,
            value: float.IsNaN(targetTime) ? "no_nearby_note" : targetTime.ToString("F3", System.Globalization.CultureInfo.InvariantCulture));
        JudgementCount++;
        LastJudgementTargetTime = targetTime;
        LastJudgementOffsetSeconds = offsetSeconds;
        LastJudgementSucceeded = succeeded;
        LastJudgementWasInput = wasInput;
    }

    private void UpdateFrequency()
    {
        if (frequencyBlocks.Count == 0)
        {
            return;
        }

        EnsureFrequencyHeights();
        bool hasSpectrum = musicSource != null && musicSource.isPlaying &&
            spectrumData != null && spectrumData.Length > 1;
        if (hasSpectrum)
        {
            musicSource.GetSpectrumData(spectrumData, 0, FFTWindow.BlackmanHarris);
        }

        float missProgress = (Time.unscaledTime - missFeedbackStartTime) / Mathf.Max(0.01f, missFeedbackDuration);
        float missWeight = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(missProgress));

        for (int i = 0; i < frequencyBlocks.Count; i++)
        {
            int bandIndex = i;

            // 로그 스케일 대역 계산
            float energy = 0f;
            if (hasSpectrum)
            {
                float bandStart = Mathf.Pow((float)bandIndex / frequencyBlocks.Count, 2f);
                float bandEnd = Mathf.Pow((float)(bandIndex + 1) / frequencyBlocks.Count, 2f);
                int startIndex = Mathf.Clamp(Mathf.FloorToInt(bandStart * spectrumData.Length), 1, spectrumData.Length - 1);
                int endIndex = Mathf.Clamp(Mathf.CeilToInt(bandEnd * spectrumData.Length), startIndex + 1, spectrumData.Length);
                energy = GetSpectrumEnergy(startIndex, endIndex);
            }

            // 목표 높이 계산
            float normalizedEnergy = energy < frequencyNoiseGate
                ? 0f
                : Mathf.Clamp01(Mathf.Sqrt(Mathf.Max(0f, energy)) * frequencyGain);

            float bandPosition = (float)bandIndex / Mathf.Max(1, frequencyBlocks.Count - 1);
            float highFrequencyBoost = Mathf.Lerp(
                1f,
                highFrequencyGain,
                Mathf.Pow(bandPosition, highFrequencyCurve));
            float targetHeight = Mathf.Clamp01(normalizedEnergy * highFrequencyBoost) * frequencyMaxHeight;
            Vector2 size = frequencyBlocks[i].sizeDelta;
            float speed = targetHeight > frequencyHeights[i] ? frequencyRiseSpeed : frequencyFallSpeed;
            frequencyHeights[i] = Mathf.MoveTowards(frequencyHeights[i], targetHeight, speed * Time.unscaledDeltaTime);
            size.y = frequencyHeights[i];
            if (missWeight > 0f)
            {
                float zigzag = ((i + mistakeCount) & 1) == 0 ? 1f : 0f;
                float noise = Mathf.PerlinNoise(i * 3.17f + mistakeCount * 11.37f, missProgress * 9f + 0.53f);
                float heightVariation = zigzag * 0.7f + noise * 0.3f;
                float spikeHeight = Mathf.Clamp01(missFrequencyHeightRatio -
                    (1f - heightVariation) * missFrequencyJitter) * frequencyMaxHeight;
                // Keep the music envelope separate so the miss pulse cannot lengthen its recovery.
                size.y = Mathf.Lerp(size.y, spikeHeight, missWeight);
            }
            frequencyBlocks[i].sizeDelta = size;
        }
    }

    private float GetSpectrumEnergy(int startIndex, int endIndex)
    {
        int safeStart = Mathf.Clamp(startIndex, 0, spectrumData.Length - 1);
        int safeEnd = Mathf.Clamp(endIndex, safeStart + 1, spectrumData.Length);
        float energy = 0f;

        for (int i = safeStart; i < safeEnd; i++)
        {
            energy += spectrumData[i];
        }

        return energy / (safeEnd - safeStart);
    }

    private void EnsureFrequencyHeights()
    {
        if (frequencyHeights == null || frequencyHeights.Length != frequencyBlocks.Count)
        {
            frequencyHeights = new float[frequencyBlocks.Count];
        }
    }

    private void ResetFrequency()
    {
        missFeedbackStartTime = float.NegativeInfinity;
        EnsureFrequencyHeights();
        Array.Clear(frequencyHeights, 0, frequencyHeights.Length);
        for (int i = 0; i < frequencyBlocks.Count; i++)
        {
            Vector2 size = frequencyBlocks[i].sizeDelta;
            size.y = 0f;
            frequencyBlocks[i].sizeDelta = size;
        }
    }

    private void RebuildFrequencyBlocks()
    {
        frequencyBlocks.Clear();
        frequencyHeights = Array.Empty<float>();
        if (frequencyGroup == null)
        {
            return;
        }

        RectTransform[] children = frequencyGroup.GetComponentsInChildren<RectTransform>(true);
        for (int i = 0; i < children.Length; i++)
        {
            RectTransform child = children[i];
            if (child != frequencyGroup && child.name.StartsWith("FrequencyBlock"))
            {
                frequencyBlocks.Add(child);
            }
        }

        frequencyHeights = new float[frequencyBlocks.Count];
        for (int i = 0; i < frequencyBlocks.Count; i++)
        {
            RectTransform block = frequencyBlocks[i];
            block.anchorMin = new Vector2(block.anchorMin.x, 0.5f);
            block.anchorMax = new Vector2(block.anchorMax.x, 0.5f);
            block.pivot = new Vector2(block.pivot.x, 0.5f);
            block.anchoredPosition = new Vector2(block.anchoredPosition.x, 0f);
            block.gameObject.SetActive(true);
        }

    }

    private void FailPuzzle()
    {
        if (!isPlaying)
        {
            return;
        }

        PlaytestLog.Record(PlaytestEventNames.RhythmFailed, this, quantity: mistakeCount);
        if (isPlaying && mistakeCount >= Mathf.Max(1, maxMistakes))
        {
            GameServices.Audio?.Play(SoundId.MusicBoxSpringDrop);
        }

        StopPlayback();
        Close();
        ResetAssemblyForRetry();
    }

    private void ResetAssemblyForRetry()
    {
        if (Controller == null || Controller.IsSolved)
        {
            return;
        }

        PuzzleSequenceController sequence = Controller.GetComponentInParent<PuzzleSequenceController>();
        PuzzleController assembly = sequence != null ? sequence.FirstPuzzle : null;
        WinderPuzzlePopup assemblyPrefab = assembly != null && assembly.Definition != null
            ? assembly.Definition.PopupPrefab as WinderPuzzlePopup
            : null;
        if (assemblyPrefab != null && assembly.IsSolved)
        {
            ItemDefinition handle = assemblyPrefab.HandleItem;
            InventoryManager inventory = GameServices.Inventory;
            if (handle == null || inventory == null ||
                (!inventory.HasItem(handle) && !inventory.ReturnItem(handle)))
            {
                GameDebugger.LogError("Music box retry could not return its installed handle.", this);
                return;
            }
        }

        if (sequence == null || !sequence.TryRestartFromFirstPuzzle(Controller))
        {
            Controller.ResetProgressToAvailable();
        }
    }

    private void FinishSong()
    {
        for (int i = 0; i < activeNotes.Count; i++)
        {
            ActiveNote activeNote = activeNotes[i];
            if (activeNote.MissRegistered)
            {
                continue;
            }

            RecordJudgement(activeNote.HitTime, elapsedTime - activeNote.HitTime, false, false);
            RegisterMistake();
            if (!isPlaying)
            {
                return;
            }
        }

        for (int i = nextNoteIndex; i < endNoteIndex; i++)
        {
            float noteTime = rhythmChart.NoteTimes[i];
            RecordJudgement(noteTime, elapsedTime - noteTime, false, false);
            RegisterMistake();
            if (!isPlaying)
            {
                return;
            }
        }

        CompleteSequence();
    }

    private void CompleteSequence()
    {
        StopPlayback();
        if (isClearing)
        {
            return;
        }

        clearSequenceRoutine = StartCoroutine(PlayClearSequence());
    }

    private IEnumerator PlayClearSequence()
    {
        isClearing = true;
        if (clearPresentation != null)
        {
            yield return clearPresentation.Play();
        }

        clearSequenceRoutine = null;
        isClearing = false;
        CompletePuzzle();
    }

    private void StopClearSequence()
    {
        if (clearSequenceRoutine != null)
        {
            StopCoroutine(clearSequenceRoutine);
            clearSequenceRoutine = null;
        }

        isClearing = false;
        clearPresentation?.ResetPresentation();
    }

    private void RemoveNoteAt(int index, bool showFeedback = false, Color feedbackColor = default, bool success = false)
    {
        if (index < 0 || index >= activeNotes.Count)
        {
            return;
        }

        ActiveNote activeNote = activeNotes[index];
        activeNotes.RemoveAt(index);

        if (showFeedback)
        {
            if (success)
            {
                activeNote.Node.PlaySuccessFeedback(() => ReleaseNode(activeNote));
            }
            else
            {
                activeNote.Node.PlayFeedback(feedbackColor, () => ReleaseNode(activeNote));
            }
            return;
        }

        ReleaseNode(activeNote);
    }

    private void ReleaseNode(ActiveNote activeNote)
    {
        activeNote.Node.Hide();
        if (activeNote.IsRuntimeClone)
        {
            Destroy(activeNote.Node.gameObject);
        }
    }

    private void StopPlayback()
    {
        isPlaying = false;
        sceneMusicDuck?.Dispose();
        sceneMusicDuck = null;
        if (playRoutine != null)
        {
            StopCoroutine(playRoutine);
            playRoutine = null;
        }

        if (musicSource != null)
        {
            musicSource.Stop();
            if (hasPlaybackGain)
            {
                musicSource.volume = playbackGain;
            }
        }

        hasPlaybackGain = false;
        ResetFrequency();
        ResetAllNodes();
        activeNotes.Clear();
    }

    private void ResetAllNodes()
    {
        if (nodeLine == null)
        {
            node?.Hide();
            return;
        }

        MusicBoxRhythmNode[] nodes = nodeLine.GetComponentsInChildren<MusicBoxRhythmNode>(true);
        for (int i = 0; i < nodes.Length; i++)
        {
            MusicBoxRhythmNode currentNode = nodes[i];
            if (currentNode == null)
            {
                continue;
            }

            currentNode.Hide();
            if (currentNode != node)
            {
                Destroy(currentNode.gameObject);
            }
        }
    }

    private void CacheLinePositions()
    {
        if (nodeStartPoint == null || nodeEndPoint == null || checkPoint == null)
        {
            return;
        }

        spawnPosition = nodeStartPoint.position;
        exitPosition = nodeEndPoint.position;
        checkPointPosition = checkPoint.position;

        Vector3 path = exitPosition - spawnPosition;
        float pathLengthSquared = path.sqrMagnitude;
        checkPointProgress = pathLengthSquared > 0.001f
            ? Mathf.Clamp01(Vector3.Dot(checkPointPosition - spawnPosition, path) / pathLengthSquared)
            : 0.5f;
        totalTravelDuration = travelDuration / Mathf.Max(0.01f, checkPointProgress);
        exitTravelDuration = Mathf.Max(0.01f, totalTravelDuration - travelDuration);
    }

    private void RebuildReferences()
    {
        nodeLine = nodeLine != null ? nodeLine : FindChild<RectTransform>("NodeLine");
        nodeStartPoint = nodeStartPoint != null ? nodeStartPoint : FindChild<RectTransform>("NodeStartPoint");
        nodeEndPoint = nodeEndPoint != null ? nodeEndPoint : FindChild<RectTransform>("NodeEndPoint");
        checkPoint = checkPoint != null ? checkPoint : FindChild<RectTransform>("CheckPoint");
        node = node != null ? node : FindChild<MusicBoxRhythmNode>("Node");
        musicSource = musicSource != null ? musicSource : GetComponent<AudioSource>();
        if (musicSource == null)
        {
            musicSource = gameObject.AddComponent<AudioSource>();
        }

        if (musicSource != null)
        {
            musicSource.clip = rhythmChart != null && rhythmChart.MusicClip != null
                ? rhythmChart.MusicClip
                : musicClip;
            musicSource.playOnAwake = false;
            musicSource.loop = false;
            musicSource.ignoreListenerPause = true;
            ConfigureMusicOutput();
        }

        frequencyGroup = frequencyGroup != null ? frequencyGroup : FindChild<RectTransform>("FrequencyGroup");
        clearPresentation = clearPresentation != null
            ? clearPresentation
            : FindChild<PuzzleClearPresentationBase>("ClearPresentation");
    }

    private void ConfigureMusicOutput()
    {
        if (mixerConfig == null)
        {
            mixerConfig = Resources.Load<AudioMixerConfig>(AudioMixerConfig.DefaultResourcePath);
        }

        hasValidMusicOutput = mixerConfig != null
            && mixerConfig.Mixer != null
            && mixerConfig.BgmGroup != null
            && mixerConfig.BgmGroup.audioMixer == mixerConfig.Mixer;

        if (!hasValidMusicOutput)
        {
            GameDebugger.LogError("Music box audio mixer config is missing or has an invalid BGM group. Playback is unavailable.", this);
            return;
        }

        musicSource.outputAudioMixerGroup = mixerConfig.BgmGroup;
    }

    private T FindChild<T>(string childName) where T : Component
    {
        Transform[] children = GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < children.Length; i++)
        {
            if (children[i].name == childName && children[i].TryGetComponent(out T component))
            {
                return component;
            }
        }

        return null;
    }
}
