using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class TutorialPopupView : MonoBehaviour
{
    private const float DefaultDropDurationSeconds = 0.45f;
    private const float DefaultExitDurationSeconds = 0.35f;
    private const float DefaultTopPadding = 32f;
    private const float DefaultHoldToCloseDurationSeconds = 1f;

    [SerializeField] private RectTransform animatedPanel;
    [SerializeField] private CanvasGroup panelCanvasGroup;
    [SerializeField] private Button confirmButton;
    [SerializeField] private Image closeHoldFill;
    [SerializeField, Min(0f)] private float dropDurationSeconds = DefaultDropDurationSeconds;
    [SerializeField, Min(0f)] private float exitDurationSeconds = DefaultExitDurationSeconds;
    [SerializeField, Min(0f)] private float topPadding = DefaultTopPadding;
    [SerializeField, Min(0.1f)] private float holdToCloseDurationSeconds = DefaultHoldToCloseDurationSeconds;

    private Vector2 restPosition;
    private Coroutine entryAnimation;
    private Coroutine exitAnimation;
    private Action closedCallback;
    private float holdElapsedSeconds;
    private bool pointerHoldingCloseButton;
    private bool canClose;
    private bool waitForCloseRelease;
    private IDisposable closeHoldSound;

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

        if (closeHoldFill == null && confirmButton != null)
        {
            Transform fill = confirmButton.transform.Find("HoldFill");
            if (fill != null)
            {
                closeHoldFill = fill.GetComponent<Image>();
            }
        }

        ResetHoldProgress();
        UIButtonSound.Configure(confirmButton, SoundId.None);
        ConfigureCloseButtonHoldEvents();
    }

    private void OnDisable()
    {
        canClose = false;
        pointerHoldingCloseButton = false;
        ResetHoldProgress();
    }

    private void OnDestroy()
    {
        StopCloseHoldSound();
        StopEntryAnimation();
        StopExitAnimation();
        closedCallback = null;
    }

    private void Update()
    {
        if (!canClose || closedCallback == null)
        {
            StopCloseHoldSound();
            return;
        }

        if (confirmButton != null && !confirmButton.IsInteractable())
        {
            ResetHoldProgress();
            return;
        }

        bool keyboardHolding = Keyboard.current != null && Keyboard.current.cKey.isPressed;
        if (waitForCloseRelease)
        {
            if (keyboardHolding)
            {
                ResetHoldProgress();
                return;
            }

            waitForCloseRelease = false;
        }

        if (!keyboardHolding && !pointerHoldingCloseButton)
        {
            ResetHoldProgress();
            return;
        }

        float deltaTime = Time.unscaledDeltaTime;
        if (deltaTime <= 0f)
        {
            StopCloseHoldSound();
            return;
        }

        float duration = Mathf.Max(0.1f, holdToCloseDurationSeconds);
        holdElapsedSeconds += deltaTime;
        if (closeHoldFill != null)
        {
            closeHoldFill.fillAmount = Mathf.Clamp01(holdElapsedSeconds / duration);
        }

        if (holdElapsedSeconds >= duration)
        {
            BeginClose();
            return;
        }

        if (closeHoldSound == null)
        {
            closeHoldSound = GameServices.Audio?.PlayLoop(SoundId.UiTutorialCloseGauge);
        }
    }

    public void Present(Action onClosed)
    {
        StopEntryAnimation();
        StopExitAnimation();

        closedCallback = onClosed;
        canClose = false;
        waitForCloseRelease = Keyboard.current != null && Keyboard.current.cKey.isPressed;
        pointerHoldingCloseButton = false;
        ResetHoldProgress();
        GameServices.Audio?.Play(SoundId.UiPaperOpen);

        if (animatedPanel == null || panelCanvasGroup == null)
        {
            Debug.LogWarning("[TutorialPopupView] Animated panel or CanvasGroup is not assigned.", this);
            canClose = true;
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
                startPosition, targetPosition, easedProgress);
            panelCanvasGroup.alpha = easedProgress;
            yield return null;
        }

        animatedPanel.anchoredPosition = targetPosition;
        panelCanvasGroup.alpha = 1f;
        panelCanvasGroup.interactable = true;
        panelCanvasGroup.blocksRaycasts = true;
        entryAnimation = null;
        canClose = true;

        if (confirmButton != null)
        {
            confirmButton.Select();
        }
    }

    private void BeginClose()
    {
        if (!canClose)
        {
            return;
        }

        canClose = false;
        StopCloseHoldSound();
        GameServices.Audio?.Play(SoundId.UiPaperClose);
        pointerHoldingCloseButton = false;
        if (closeHoldFill != null)
        {
            closeHoldFill.fillAmount = 1f;
        }

        if (animatedPanel == null || panelCanvasGroup == null)
        {
            CompleteClose();
            return;
        }

        panelCanvasGroup.interactable = false;
        panelCanvasGroup.blocksRaycasts = false;
        Vector2 startPosition = animatedPanel.anchoredPosition;
        Vector2 targetPosition = restPosition + Vector2.up * (animatedPanel.rect.height + topPadding);
        exitAnimation = StartCoroutine(AnimateExit(startPosition, targetPosition));
    }

    private IEnumerator AnimateExit(Vector2 startPosition, Vector2 targetPosition)
    {
        float elapsed = 0f;
        float duration = Mathf.Max(0.01f, exitDurationSeconds);

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01(elapsed / duration);
            float easedProgress = progress * progress * progress;

            animatedPanel.anchoredPosition = Vector2.LerpUnclamped(
                startPosition, targetPosition, easedProgress);
            panelCanvasGroup.alpha = 1f - easedProgress;
            yield return null;
        }

        animatedPanel.anchoredPosition = targetPosition;
        panelCanvasGroup.alpha = 0f;
        exitAnimation = null;
        CompleteClose();
    }

    private void CompleteClose()
    {
        Action callback = closedCallback;
        closedCallback = null;
        callback?.Invoke();
    }

    private void ResetHoldProgress()
    {
        StopCloseHoldSound();
        holdElapsedSeconds = 0f;
        if (closeHoldFill != null)
        {
            closeHoldFill.fillAmount = 0f;
        }
    }

    private void StopCloseHoldSound()
    {
        closeHoldSound?.Dispose();
        closeHoldSound = null;
    }

    private void ConfigureCloseButtonHoldEvents()
    {
        if (confirmButton == null)
        {
            return;
        }

        EventTrigger eventTrigger = confirmButton.GetComponent<EventTrigger>();
        if (eventTrigger == null)
        {
            eventTrigger = confirmButton.gameObject.AddComponent<EventTrigger>();
        }

        if (eventTrigger.triggers == null)
        {
            eventTrigger.triggers = new System.Collections.Generic.List<EventTrigger.Entry>();
        }

        EventTrigger.Entry pointerDown = new EventTrigger.Entry
        {
            eventID = EventTriggerType.PointerDown
        };
        pointerDown.callback.AddListener(_ => pointerHoldingCloseButton = true);
        eventTrigger.triggers.Add(pointerDown);

        EventTrigger.Entry pointerUp = new EventTrigger.Entry
        {
            eventID = EventTriggerType.PointerUp
        };
        pointerUp.callback.AddListener(_ => pointerHoldingCloseButton = false);
        eventTrigger.triggers.Add(pointerUp);

        EventTrigger.Entry pointerExit = new EventTrigger.Entry
        {
            eventID = EventTriggerType.PointerExit
        };
        pointerExit.callback.AddListener(_ => pointerHoldingCloseButton = false);
        eventTrigger.triggers.Add(pointerExit);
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

    private void StopExitAnimation()
    {
        if (exitAnimation == null)
        {
            return;
        }

        StopCoroutine(exitAnimation);
        exitAnimation = null;
    }
}
