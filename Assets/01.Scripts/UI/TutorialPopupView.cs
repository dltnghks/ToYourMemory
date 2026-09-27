using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class TutorialPopupView : MonoBehaviour
{
    private const float DefaultDropDurationSeconds = 0.45f;
    private const float DefaultTopPadding = 32f;

    [SerializeField] private RectTransform animatedPanel;
    [SerializeField] private CanvasGroup panelCanvasGroup;
    [SerializeField] private Button confirmButton;
    [SerializeField, Min(0f)] private float dropDurationSeconds = DefaultDropDurationSeconds;
    [SerializeField, Min(0f)] private float topPadding = DefaultTopPadding;

    private Vector2 restPosition;
    private Coroutine entryAnimation;
    private Action closedCallback;

    private void Awake()
    {
        if (animatedPanel == null)
        {
            animatedPanel = transform as RectTransform;
        }

        if (panelCanvasGroup == null && animatedPanel != null)
        {
            panelCanvasGroup = animatedPanel.GetComponent<CanvasGroup>();
        }

        if (confirmButton != null)
        {
            confirmButton.onClick.AddListener(HandleConfirm);
        }
    }

    private void OnDestroy()
    {
        StopEntryAnimation();

        if (confirmButton != null)
        {
            confirmButton.onClick.RemoveListener(HandleConfirm);
        }
    }

    public void Present(Action onClosed)
    {
        closedCallback = onClosed;

        if (animatedPanel == null || panelCanvasGroup == null)
        {
            Debug.LogWarning("[TutorialPopupView] Animated panel or CanvasGroup is not assigned.", this);
            if (confirmButton != null)
            {
                confirmButton.Select();
            }

            return;
        }

        restPosition = animatedPanel.anchoredPosition;
        float startY = animatedPanel.rect.height + topPadding;
        Vector2 startPosition = restPosition + Vector2.up * startY;

        animatedPanel.anchoredPosition = startPosition;
        panelCanvasGroup.alpha = 0f;
        panelCanvasGroup.interactable = false;
        panelCanvasGroup.blocksRaycasts = false;

        StopEntryAnimation();
        entryAnimation = StartCoroutine(AnimateEntry(startPosition, restPosition));
    }

    private IEnumerator AnimateEntry(Vector2 startPosition, Vector2 targetPosition)
    {
        float elapsed = 0f;
        float duration = Mathf.Max(0.01f, dropDurationSeconds);

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01(elapsed / duration);
            float easedProgress = 1f - Mathf.Pow(1f - progress, 3f);

            animatedPanel.anchoredPosition = Vector2.LerpUnclamped(
                startPosition,
                targetPosition,
                easedProgress);
            panelCanvasGroup.alpha = easedProgress;
            yield return null;
        }

        animatedPanel.anchoredPosition = targetPosition;
        panelCanvasGroup.alpha = 1f;
        panelCanvasGroup.interactable = true;
        panelCanvasGroup.blocksRaycasts = true;
        entryAnimation = null;

        if (confirmButton != null)
        {
            confirmButton.Select();
        }
    }

    private void StopEntryAnimation()
    {
        if (entryAnimation == null)
        {
            return;
        }

        StopCoroutine(entryAnimation);
        entryAnimation = null;
    }

    private void HandleConfirm()
    {
        Action callback = closedCallback;
        closedCallback = null;
        callback?.Invoke();
    }
}
