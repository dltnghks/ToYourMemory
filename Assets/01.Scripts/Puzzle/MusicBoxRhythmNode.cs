using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class MusicBoxRhythmNode : MonoBehaviour
{
    [SerializeField] private Image image;
    [SerializeField] private Image glowImage;
    [SerializeField] private float feedbackDuration = 0.14f;
    [SerializeField] private float feedbackScale = 1.2f;

    private RectTransform rectTransform;
    private Vector3 initialScale;
    private Color initialColor;
    private Color initialGlowColor;
    private bool passedCheckPoint;
    private bool hasInitializedState;
    private Coroutine feedbackRoutine;

    public RectTransform RectTransform => rectTransform != null
        ? rectTransform
        : rectTransform = transform as RectTransform;

    public bool IsActive => gameObject.activeSelf;

    private void Awake()
    {
        CacheInitialState();
        ResetState();
    }

    private void CacheInitialState()
    {
        if (hasInitializedState)
        {
            return;
        }

        image = image != null ? image : GetComponent<Image>();
        glowImage = glowImage != null ? glowImage : FindGlowImage();
        initialScale = transform.localScale;
        initialColor = image != null ? image.color : Color.white;
        initialGlowColor = glowImage != null ? glowImage.color : Color.white;
        hasInitializedState = true;
    }

    public void SetWorldPosition(Vector3 position)
    {
        RectTransform.position = position;
    }

    public void Show()
    {
        CacheInitialState();
        ResetState();
        gameObject.SetActive(true);
    }

    public void Hide()
    {
        CacheInitialState();
        ResetState();
        gameObject.SetActive(false);
    }

    public void InitializeFromTemplate(MusicBoxRhythmNode template)
    {
        if (template == null)
        {
            return;
        }

        CacheInitialState();
        template.CacheInitialState();
        initialScale = template.initialScale;
        initialColor = template.initialColor;
        initialGlowColor = template.initialGlowColor;
        ResetState();
    }

    private void ResetState()
    {
        if (feedbackRoutine != null)
        {
            StopCoroutine(feedbackRoutine);
            feedbackRoutine = null;
        }

        passedCheckPoint = false;
        transform.localScale = initialScale;

        if (image != null)
        {
            image.color = initialColor;
        }

        if (glowImage != null)
        {
            glowImage.color = initialGlowColor;
            glowImage.rectTransform.localScale = Vector3.one;
            glowImage.gameObject.SetActive(false);
        }
    }

    public void SetPassedCheckPoint(bool passed)
    {
        passedCheckPoint = passed;
        if (image == null)
        {
            return;
        }

        Color color = image.color;
        color.a = passedCheckPoint ? 0.5f : initialColor.a;
        image.color = color;
    }

    public void PlaySuccessFeedback(Action completed)
    {
        if (feedbackRoutine != null)
        {
            StopCoroutine(feedbackRoutine);
        }

        feedbackRoutine = StartCoroutine(SuccessFeedbackRoutine(completed));
    }

    public void PlayFeedback(Color feedbackColor, Action completed)
    {
        if (feedbackRoutine != null)
        {
            StopCoroutine(feedbackRoutine);
        }

        feedbackRoutine = StartCoroutine(FeedbackRoutine(feedbackColor, completed));
    }

    private IEnumerator FeedbackRoutine(Color feedbackColor, Action completed)
    {
        if (image != null)
        {
            image.color = feedbackColor;
        }

        float duration = Mathf.Max(0.01f, feedbackDuration);
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float normalizedTime = Mathf.Clamp01(elapsed / duration);
            float scale = Mathf.Lerp(1f, feedbackScale, Mathf.Sin(normalizedTime * Mathf.PI));
            transform.localScale = initialScale * scale;
            yield return null;
        }

        transform.localScale = initialScale;
        if (image != null)
        {
            image.color = initialColor;
        }

        feedbackRoutine = null;
        Hide();
        completed?.Invoke();
    }

    private IEnumerator SuccessFeedbackRoutine(Action completed)
    {
        if (glowImage != null)
        {
            glowImage.gameObject.SetActive(true);
            Color glowColor = glowImage.color;
            glowColor.a = 0.85f;
            glowImage.color = glowColor;
        }

        float duration = Mathf.Max(0.01f, feedbackDuration);
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float normalizedTime = Mathf.Clamp01(elapsed / duration);
            float pulse = Mathf.Lerp(1f, feedbackScale, Mathf.Sin(normalizedTime * Mathf.PI));
            if (glowImage != null)
            {
                glowImage.rectTransform.localScale = Vector3.one * pulse;
            }

            yield return null;
        }

        if (glowImage != null)
        {
            glowImage.gameObject.SetActive(false);
        }

        feedbackRoutine = null;
        Hide();
        completed?.Invoke();
    }

    private Image FindGlowImage()
    {
        Transform glow = transform.Find("Glow");
        return glow != null ? glow.GetComponent<Image>() : null;
    }

    private void OnDestroy()
    {
        if (feedbackRoutine != null)
        {
            StopCoroutine(feedbackRoutine);
        }
    }
}
