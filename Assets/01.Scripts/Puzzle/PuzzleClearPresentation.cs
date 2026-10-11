using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class PuzzleClearPresentation : PuzzleClearPresentationBase
{
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private PresentationStep[] steps;
    [SerializeField, Min(0f)] private float completeHoldDuration = 0.75f;

    private readonly Dictionary<RectTransform, Vector3> baseScales = new Dictionary<RectTransform, Vector3>();
    private readonly List<PresentationStep> shownSteps = new List<PresentationStep>();

    [System.Serializable]
    private sealed class PresentationStep
    {
        [SerializeField] private GameObject visual;
        [SerializeField] private CanvasGroup visualCanvasGroup;
        [SerializeField] private RectTransform scaleTarget;
        [SerializeField, Min(0f)] private float delayBefore;
        [SerializeField] private bool hidePreviouslyShownVisuals;
        [SerializeField, Min(0f)] private float fadeDuration;
        [SerializeField, Range(0.1f, 1f)] private float initialScale = 1f;
        [SerializeField] private SoundId sound;

        public GameObject Visual => visual;
        public CanvasGroup VisualCanvasGroup => visualCanvasGroup;
        public RectTransform ScaleTarget => scaleTarget;
        public float DelayBefore => delayBefore;
        public bool HidePreviouslyShownVisuals => hidePreviouslyShownVisuals;
        public float FadeDuration => fadeDuration;
        public float InitialScale => initialScale;
        public SoundId Sound => sound;
    }

    public override IEnumerator Play()
    {
        CacheBaseScales();
        ResetStepVisuals();
        SetVisible(true);

        if (steps != null)
        {
            for (int i = 0; i < steps.Length; i++)
            {
                PresentationStep step = steps[i];
                if (step == null)
                {
                    continue;
                }

                if (step.DelayBefore > 0f)
                {
                    yield return new WaitForSecondsRealtime(step.DelayBefore);
                }

                yield return ShowStep(step);
            }
        }

        if (completeHoldDuration > 0f)
        {
            yield return new WaitForSecondsRealtime(completeHoldDuration);
        }
    }

    public override void ResetPresentation()
    {
        CacheBaseScales();
        ResetStepVisuals();
        SetVisible(false);
    }

    public override void ShowCompleted()
    {
        CacheBaseScales();
        ResetStepVisuals();
        SetVisible(true);

        if (steps == null)
        {
            return;
        }

        for (int i = 0; i < steps.Length; i++)
        {
            if (steps[i] != null)
            {
                ShowStepVisual(steps[i]);
            }
        }
    }

    private IEnumerator ShowStep(PresentationStep step)
    {
        if (!ShowStepVisual(step))
        {
            yield break;
        }

        if (step.Sound != SoundId.None)
        {
            GameServices.Audio?.Play(step.Sound);
        }

        CanvasGroup visualCanvasGroup = step.VisualCanvasGroup;
        RectTransform scaleTarget = step.ScaleTarget;
        Vector3 baseScale = GetBaseScale(scaleTarget);
        Vector3 initialScale = baseScale * step.InitialScale;

        if (visualCanvasGroup != null)
        {
            visualCanvasGroup.alpha = 0f;
        }

        if (scaleTarget != null)
        {
            scaleTarget.localScale = initialScale;
        }

        if (step.FadeDuration <= 0f)
        {
            if (visualCanvasGroup != null)
            {
                visualCanvasGroup.alpha = 1f;
            }

            if (scaleTarget != null)
            {
                scaleTarget.localScale = baseScale;
            }

            yield break;
        }

        float elapsed = 0f;
        while (elapsed < step.FadeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01(elapsed / step.FadeDuration);

            if (visualCanvasGroup != null)
            {
                visualCanvasGroup.alpha = progress;
            }

            if (scaleTarget != null)
            {
                scaleTarget.localScale = Vector3.LerpUnclamped(initialScale, baseScale, EaseOutBack(progress));
            }

            yield return null;
        }

        if (visualCanvasGroup != null)
        {
            visualCanvasGroup.alpha = 1f;
        }

        if (scaleTarget != null)
        {
            scaleTarget.localScale = baseScale;
        }
    }

    private bool ShowStepVisual(PresentationStep step)
    {
        if (step.HidePreviouslyShownVisuals)
        {
            HideShownSteps();
        }

        if (step.Visual == null)
        {
            return false;
        }

        step.Visual.SetActive(true);
        shownSteps.Add(step);

        if (step.VisualCanvasGroup != null)
        {
            step.VisualCanvasGroup.alpha = 1f;
            step.VisualCanvasGroup.interactable = true;
            step.VisualCanvasGroup.blocksRaycasts = true;
        }

        if (step.ScaleTarget != null)
        {
            step.ScaleTarget.localScale = GetBaseScale(step.ScaleTarget);
        }

        return true;
    }

    private void ResetStepVisuals()
    {
        shownSteps.Clear();
        if (steps == null)
        {
            return;
        }

        for (int i = 0; i < steps.Length; i++)
        {
            ResetStepVisual(steps[i]);
        }
    }

    private void HideShownSteps()
    {
        for (int i = 0; i < shownSteps.Count; i++)
        {
            ResetStepVisual(shownSteps[i]);
        }

        shownSteps.Clear();
    }

    private void ResetStepVisual(PresentationStep step)
    {
        if (step == null)
        {
            return;
        }

        if (step.VisualCanvasGroup != null)
        {
            step.VisualCanvasGroup.alpha = 0f;
            step.VisualCanvasGroup.interactable = false;
            step.VisualCanvasGroup.blocksRaycasts = false;
        }

        if (step.ScaleTarget != null)
        {
            step.ScaleTarget.localScale = GetBaseScale(step.ScaleTarget);
        }

        if (step.Visual != null)
        {
            step.Visual.SetActive(false);
        }
    }

    private void CacheBaseScales()
    {
        if (steps == null)
        {
            return;
        }

        for (int i = 0; i < steps.Length; i++)
        {
            RectTransform scaleTarget = steps[i]?.ScaleTarget;
            if (scaleTarget != null && !baseScales.ContainsKey(scaleTarget))
            {
                baseScales.Add(scaleTarget, scaleTarget.localScale);
            }
        }
    }

    private Vector3 GetBaseScale(RectTransform target)
    {
        if (target != null && baseScales.TryGetValue(target, out Vector3 baseScale))
        {
            return baseScale;
        }

        return Vector3.one;
    }

    private void SetVisible(bool isVisible)
    {
        if (canvasGroup == null)
        {
            gameObject.SetActive(isVisible);
            return;
        }

        canvasGroup.gameObject.SetActive(isVisible);
        canvasGroup.alpha = 1f;
        canvasGroup.interactable = isVisible;
        canvasGroup.blocksRaycasts = isVisible;
    }

    private static float EaseOutBack(float progress)
    {
        float t = Mathf.Clamp01(progress) - 1f;
        return 1f + 2.70158f * t * t * t + 1.70158f * t * t;
    }
}
