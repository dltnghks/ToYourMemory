using UnityEngine;
using System.Collections;

[RequireComponent(typeof(AudioSource))]
public class MotionAudioController : MonoBehaviour
{
    [SerializeField] private Transform targetTransform;
    [SerializeField] private Animator animator;
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private Vector3 lastPosition;

    [SerializeField, Tooltip("Threshold for movement detection. Adjust as needed.")]
    private float movementThreshold = 0.0001f;
    
    [SerializeField, Tooltip("Duration of the fade-out effect in seconds")]
    private float fadeOutDuration = 0.5f;

    private bool wasMoving = false;
    private Coroutine fadeCoroutine;
    private float sourceGain;
    private AudioManager routedAudioManager;

    private void Start()
    {
        if (audioSource == null)
        {
            audioSource = GetComponent<AudioSource>();
        }
        sourceGain = audioSource.volume;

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
            
            audioSource.volume = sourceGain;
            
            // Start playing audio only when movement starts
            if (!audioSource.isPlaying)
            {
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
        if (routedAudioManager == manager)
        {
            return true;
        }
        if (!manager.RouteSource(audioSource, AudioChannel.Sfx, sourceGain))
        {
            return false;
        }
        routedAudioManager = manager;
        return true;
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
        float startVolume = audioSource.volume;
        float currentTime = 0;

        while (currentTime < fadeOutDuration)
        {
            currentTime += Time.deltaTime;
            audioSource.volume = Mathf.Lerp(startVolume, 0, currentTime / fadeOutDuration);
            yield return null;
        }

        // Ensure volume is zero and stop the audio
        audioSource.volume = 0;
        audioSource.Stop();
        fadeCoroutine = null;
    }
}
