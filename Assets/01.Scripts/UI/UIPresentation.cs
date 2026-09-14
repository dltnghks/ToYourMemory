using System;
using DG.Tweening;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(RectTransform))]
[RequireComponent(typeof(CanvasGroup))]
public sealed class UIPresentation : MonoBehaviour
{
    [SerializeField] private UIPresentationPreset preset;
    [SerializeField] private RectTransform motionTarget;

    private Sequence activeSequence;
    private Vector3 restingScale;
    private Vector2 restingAnchoredPosition;
    private bool hasRestingPose;

    public bool HasPreset => preset != null;

    private void Awake()
    {
        CacheReferences();
    }

    private void OnDisable()
    {
        Stop();
    }

    private void OnDestroy()
    {
        Stop();
    }

    public void PlayEnter(CanvasGroup canvasGroup, Action completed)
    {
        CacheReferences();
        Stop();
        RestoreRestingPose();
        CaptureRestingPose();

        if (preset == null || motionTarget == null)
        {
            SetCanvasAlpha(canvasGroup, 1f);
            RestoreRestingPose();
            completed?.Invoke();
            return;
        }

        SetCanvasAlpha(canvasGroup, preset.EnterAlpha);
        motionTarget.localScale = Vector3.Scale(restingScale, preset.EnterScale);
        motionTarget.anchoredPosition = restingAnchoredPosition + preset.EnterAnchoredPositionOffset;

        Sequence sequence = DOTween.Sequence()
            .SetUpdate(preset.UseUnscaledTime)
            .SetLink(gameObject, LinkBehaviour.KillOnDisable);

        if (canvasGroup != null)
        {
            sequence.Join(canvasGroup.DOFade(1f, preset.EnterDuration).SetEase(preset.EnterEase));
        }

        sequence.Join(motionTarget.DOScale(restingScale, preset.EnterDuration).SetEase(preset.EnterEase));
        sequence.Join(motionTarget.DOAnchorPos(restingAnchoredPosition, preset.EnterDuration).SetEase(preset.EnterEase));
        sequence.OnComplete(() => Complete(sequence, completed));
        activeSequence = sequence;
    }

    public void PlayExit(CanvasGroup canvasGroup, Action completed)
    {
        CacheReferences();
        Stop();
        RestoreRestingPose();
        CaptureRestingPose();

        if (preset == null || motionTarget == null)
        {
            SetCanvasAlpha(canvasGroup, 0f);
            RestoreRestingPose();
            completed?.Invoke();
            return;
        }

        Sequence sequence = DOTween.Sequence()
            .SetUpdate(preset.UseUnscaledTime)
            .SetLink(gameObject, LinkBehaviour.KillOnDisable);

        if (canvasGroup != null)
        {
            sequence.Join(canvasGroup.DOFade(preset.ExitAlpha, preset.ExitDuration).SetEase(preset.ExitEase));
        }

        Vector3 exitScale = Vector3.Scale(restingScale, preset.ExitScale);
        Vector2 exitPosition = restingAnchoredPosition + preset.ExitAnchoredPositionOffset;
        sequence.Join(motionTarget.DOScale(exitScale, preset.ExitDuration).SetEase(preset.ExitEase));
        sequence.Join(motionTarget.DOAnchorPos(exitPosition, preset.ExitDuration).SetEase(preset.ExitEase));
        sequence.OnComplete(() => Complete(sequence, completed));
        activeSequence = sequence;
    }

    public void Stop()
    {
        if (activeSequence == null)
        {
            return;
        }

        activeSequence.Kill();
        activeSequence = null;
    }

    public void RestoreRestingPose()
    {
        if (!hasRestingPose || motionTarget == null)
        {
            return;
        }

        motionTarget.localScale = restingScale;
        motionTarget.anchoredPosition = restingAnchoredPosition;
    }

    private void Complete(Sequence sequence, Action completed)
    {
        if (activeSequence == sequence)
        {
            activeSequence = null;
        }

        completed?.Invoke();
    }

    private void CacheReferences()
    {
        if (motionTarget == null)
        {
            motionTarget = GetComponent<RectTransform>();
        }
    }

    private void CaptureRestingPose()
    {
        if (motionTarget == null)
        {
            return;
        }

        restingScale = motionTarget.localScale;
        restingAnchoredPosition = motionTarget.anchoredPosition;
        hasRestingPose = true;
    }

    private static void SetCanvasAlpha(CanvasGroup canvasGroup, float alpha)
    {
        if (canvasGroup != null)
        {
            canvasGroup.alpha = alpha;
        }
    }
}