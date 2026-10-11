using UnityEngine;
using System.Collections;

[RequireComponent(typeof(AudioSource))]
public class MotionAudioController : MonoBehaviour
{
    [SerializeField] private Transform targetTransform;
    [SerializeField] private Animator animator;
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private SoundId soundId = SoundId.ObjectMove;
    [SerializeField] private Vector3 lastPosition;

    [SerializeField, Tooltip("Threshold for movement detection. Adjust as needed.")]
    private float movementThreshold = 0.0001f;
    
    [SerializeField, Tooltip("Duration of the fade-out effect in seconds")]
    private float fadeOutDuration = 0.5f;

    private bool wasMoving = false;
    private Coroutine fadeCoroutine;
    private float sourceGain;
    private float playbackGain;
    private bool repeats;
    private SoundPlaybackSettings playbackSettings;
    private AudioManager routedAudioManager;

    private void Start()
    {
        if (audioSource == null)
        {
            audioSource = GetComponent<AudioSource>();
        }
        sourceGain = audioSource.volume;
        playbackGain = sourceGain;
        repeats = audioSource.loop;

        if (animator == null)
        {
            animator = GetComponentInParent<Animator>();
        }

        if (targetTransform == null && animator != null)
        {
            targetTransform = animator.transform;
        }
        else if (targetTransform == null)
        {
            Debug.LogError("No Animator component found in parent or its children.");
        }

        if (targetTransform != null)
        {
            lastPosition = targetTransform.position;
        }
        EnsureAudioOutput();
    }

    private void Update()
    {
        if (targetTransform == null)
        {
            return;
        }

        GameManager manager = GameServices.Manager;
        if (Time.timeScale <= 0f || AudioListener.pause ||
            (manager != null && manager.CurrentState != GameState.Playing) || !EnsureAudioOutput())
        {
            StopMovementAudio();
            lastPosition = targetTransform.position;
            return;
        }

        float movement = Vector3.Distance(targetTransform.position, lastPosition);
        bool isMoving = movement > movementThreshold;

        if (isMoving && !wasMoving)
        {
            // If there's a fade-out in progress, stop it
            if (fadeCoroutine != null)
            {
                StopCoroutine(fadeCoroutine);
                fadeCoroutine = null;
            }
            
            playbackGain = sourceGain;
            
            // Start playing audio only when movement starts
            if (!audioSource.isPlaying)
            {
                SeekToRangeStart();
                ApplyPlaybackGain();
                audioSource.Play();
            }
        }
        else if (!isMoving && wasMoving)
        {
            // Start fade-out when movement stops
            if (audioSource.isPlaying)
            {
                // If there's already a fade-out in progress, stop it
                if (fadeCoroutine != null)
                {
                    StopCoroutine(fadeCoroutine);
                }
                fadeCoroutine = StartCoroutine(FadeOut());
            }
        }

        UpdatePlaybackRange(isMoving || fadeCoroutine != null);

        // Update movement state
        wasMoving = isMoving;

        // Update last position for the next frame
        lastPosition = targetTransform.position;
    }

    private void OnDisable()
    {
        StopMovementAudio();
    }

    private void OnDestroy()
    {
        StopMovementAudio();
    }

    private bool EnsureAudioOutput()
    {
        AudioManager manager = GameServices.Audio;
        if (manager == null)
        {
            return false;
        }
        if (routedAudioManager == manager && playbackSettings.Clip == audioSource.clip)
        {
            return true;
        }
        if (!manager.RouteSource(audioSource, AudioChannel.Sfx, sourceGain))
        {
            return false;
        }
        routedAudioManager = manager;
        playbackSettings = manager.GetPlaybackSettings(soundId, audioSource.clip);
        audioSource.loop = repeats && !playbackSettings.HasCustomRange;
        return true;
    }

    private void SeekToRangeStart()
    {
        if (playbackSettings.Clip != null)
        {
            audioSource.timeSamples = audioSource.pitch < 0f
                ? playbackSettings.EndSample - 1 : playbackSettings.StartSample;
        }
    }

    private void UpdatePlaybackRange(bool shouldPlay)
    {
        if (playbackSettings.Clip == null || !shouldPlay)
        {
            return;
        }

        int sample = audioSource.timeSamples;
        bool reverse = audioSource.pitch < 0f;
        bool crossedEnd = reverse ? sample < playbackSettings.StartSample : sample >= playbackSettings.EndSample;
        if (crossedEnd || !audioSource.isPlaying)
        {
            if (!repeats)
            {
                audioSource.Stop();
                return;
            }

            int length = playbackSettings.EndSample - playbackSettings.StartSample;
            int offset = audioSource.isPlaying
                ? Mathf.Max(0, reverse ? playbackSettings.StartSample - sample - 1 : sample - playbackSettings.EndSample) % length
                : 0;
            audioSource.timeSamples = reverse
                ? playbackSettings.EndSample - 1 - offset : playbackSettings.StartSample + offset;
            if (!audioSource.isPlaying)
            {
                audioSource.Play();
            }
        }

        ApplyPlaybackGain();
    }

    private void ApplyPlaybackGain()
    {
        float rangeGain = playbackSettings.Clip != null
            ? playbackSettings.GetGain((float)audioSource.timeSamples / playbackSettings.Clip.frequency) : 1f;
        audioSource.volume = playbackGain * rangeGain;
    }

    private void StopMovementAudio()
    {
        if (fadeCoroutine != null)
        {
            StopCoroutine(fadeCoroutine);
            fadeCoroutine = null;
        }
        if (audioSource != null)
        {
            audioSource.Stop();
        }
        wasMoving = false;
    }

    private IEnumerator FadeOut()
    {
        float startVolume = playbackGain;
        float currentTime = 0;

        while (currentTime < fadeOutDuration)
        {
            currentTime += Time.deltaTime;
            playbackGain = Mathf.Lerp(startVolume, 0, currentTime / fadeOutDuration);
            ApplyPlaybackGain();
            yield return null;
        }

        // Ensure volume is zero and stop the audio
        audioSource.volume = 0;
        audioSource.Stop();
        fadeCoroutine = null;
    }
}
