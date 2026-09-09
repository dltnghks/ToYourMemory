using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(Button))]
public sealed class UIButtonMotion : MonoBehaviour,
    IPointerEnterHandler,
    IPointerExitHandler,
    IPointerDownHandler,
    IPointerUpHandler,
    IPointerClickHandler
{
    [SerializeField] private UIButtonMotionPreset preset;
    [SerializeField] private RectTransform motionTarget;

    private Button button;
    private Tween activeTween;
    private Vector3 restingScale;
    private bool hasRestingScale;
    private bool isPointerInside;

    private void Awake()
    {
        CacheReferences();
    }

    private void OnEnable()
    {
        CacheReferences();
        CaptureRestingScale();
        isPointerInside = false;
    }

    private void OnDisable()
    {
        isPointerInside = false;
        StopTween();
        RestoreRestingScale();
    }

    private void OnDestroy()
    {
        StopTween();
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (!IsInteractable())
        {
            return;
        }

        isPointerInside = true;
        TweenToScale(preset != null ? preset.HoverScale : 1f);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        isPointerInside = false;
        TweenToScale(1f);
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (!IsInteractable())
        {
            return;
        }

        TweenToScale(preset != null ? preset.PressedScale : 1f);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (!IsInteractable())
        {
            return;
        }

        TweenToScale(isPointerInside && preset != null ? preset.HoverScale : 1f);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (!IsInteractable() || preset == null)
        {
            return;
        }

        StopTween();
        activeTween = motionTarget.DOPunchScale(
            preset.ClickPunch,
            preset.ClickPunchDuration,
            preset.ClickPunchVibrato,
            preset.ClickPunchElasticity)
            .SetUpdate(preset.UseUnscaledTime)
            .SetLink(gameObject, LinkBehaviour.KillOnDisable)
            .OnComplete(() => activeTween = null);

        if (preset.ClickSoundId != SoundId.None)
        {
            AudioManager audioManager = GameServices.Audio;
            if (audioManager != null)
            {
                audioManager.Play(preset.ClickSoundId);
            }
        }
    }

    private void TweenToScale(float multiplier)
    {
        if (motionTarget == null)
        {
            return;
        }

        StopTween();

        if (preset == null)
        {
            RestoreRestingScale();
            return;
        }

        activeTween = motionTarget.DOScale(restingScale * multiplier, preset.TransitionDuration)
            .SetEase(preset.TransitionEase)
            .SetUpdate(preset.UseUnscaledTime)
            .SetLink(gameObject, LinkBehaviour.KillOnDisable)
            .OnComplete(() => activeTween = null);
    }

    private bool IsInteractable()
    {
        return button != null && button.IsInteractable();
    }

    private void CacheReferences()
    {
        if (button == null)
        {
            button = GetComponent<Button>();
        }

        if (motionTarget == null)
        {
            motionTarget = GetComponent<RectTransform>();
        }
    }

    private void CaptureRestingScale()
    {
        if (motionTarget == null)
        {
            return;
        }

        restingScale = motionTarget.localScale;
        hasRestingScale = true;
    }

    private void RestoreRestingScale()
    {
        if (motionTarget != null && hasRestingScale)
        {
            motionTarget.localScale = restingScale;
        }
    }

    private void StopTween()
    {
        if (activeTween == null)
        {
            return;
        }

        activeTween.Kill();
        activeTween = null;
    }
}