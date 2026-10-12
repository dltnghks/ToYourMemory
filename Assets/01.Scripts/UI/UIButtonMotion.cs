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
    [SerializeField] private bool bringToFrontOnHover;
    [SerializeField] private bool bringMotionTargetToFrontOnHover;
    [SerializeField] private bool hoverWhenDisabled;

    private Button button;
    private Tween activeTween;
    private Vector3 restingScale;
    private bool hasRestingScale;
    private bool isPointerInside;
    private bool isSelected;
    private int originalSiblingIndex = -1;
    private Transform originalParent;
    private int motionTargetSiblingIndex = -1;
    private Transform motionTargetParent;

    private void Awake()
    {
        CacheReferences();
    }

    private void OnEnable()
    {
        CacheReferences();
        CaptureRestingScale();
        isPointerInside = false;
        if (originalSiblingIndex >= 0 || motionTargetSiblingIndex >= 0)
        {
            Canvas.preWillRenderCanvases += RestorePendingSiblingOrder;
        }
    }

    private void OnDisable()
    {
        isPointerInside = false;
        Canvas.preWillRenderCanvases -= RestorePendingSiblingOrder;
        StopTween();
        RestoreRestingScale();
        RestoreSiblingOrder();
        RestoreMotionTargetSiblingOrder();
    }

    private void OnDestroy()
    {
        Canvas.preWillRenderCanvases -= RestorePendingSiblingOrder;
        StopTween();
    }

    public void SetSelected(bool selected)
    {
        if (isSelected == selected)
        {
            return;
        }

        isSelected = selected;
        if (!isSelected)
        {
            return;
        }

        isPointerInside = false;
        StopTween();
        RestoreRestingScale();
        RestoreSiblingOrder();
        RestoreMotionTargetSiblingOrder();
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (isSelected || button == null || (!button.IsInteractable() && !hoverWhenDisabled))
        {
            return;
        }

        RestorePendingSiblingOrder();
        isPointerInside = true;
        BringToFront();
        BringMotionTargetToFront();
        TweenToScale(preset != null ? preset.HoverScale : 1f);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        isPointerInside = false;
        RestoreSiblingOrder();
        RestoreMotionTargetSiblingOrder();
        if (!isSelected)
        {
            TweenToScale(1f);
        }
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
    }

    private void BringToFront()
    {
        if (!bringToFrontOnHover || originalSiblingIndex >= 0 || transform.parent == null)
        {
            return;
        }

        originalParent = transform.parent;
        originalSiblingIndex = transform.GetSiblingIndex();
        transform.SetAsLastSibling();
    }

    private void RestoreSiblingOrder()
    {
        if (originalSiblingIndex < 0 || !gameObject.activeInHierarchy)
        {
            return;
        }

        if (transform.parent == originalParent)
        {
            transform.SetSiblingIndex(originalSiblingIndex);
        }

        originalSiblingIndex = -1;
        originalParent = null;
    }

    private void BringMotionTargetToFront()
    {
        if (!bringMotionTargetToFrontOnHover || motionTarget == null || motionTarget == transform ||
            motionTargetSiblingIndex >= 0 || motionTarget.parent == null)
        {
            return;
        }

        motionTargetParent = motionTarget.parent;
        motionTargetSiblingIndex = motionTarget.GetSiblingIndex();
        motionTarget.SetAsLastSibling();
    }

    private void RestoreMotionTargetSiblingOrder()
    {
        if (motionTargetSiblingIndex < 0 || !gameObject.activeInHierarchy)
        {
            return;
        }

        if (motionTarget != null && motionTarget.parent == motionTargetParent)
        {
            motionTarget.SetSiblingIndex(motionTargetSiblingIndex);
        }

        motionTargetSiblingIndex = -1;
        motionTargetParent = null;
    }

    private void RestorePendingSiblingOrder()
    {
        Canvas.preWillRenderCanvases -= RestorePendingSiblingOrder;
        if (!isPointerInside)
        {
            // Unity forbids sibling changes while a parent is being deactivated.
            RestoreSiblingOrder();
            RestoreMotionTargetSiblingOrder();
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
            if (!isPointerInside)
            {
                RestoreMotionTargetSiblingOrder();
            }
            return;
        }

        activeTween = motionTarget.DOScale(restingScale * multiplier, preset.TransitionDuration)
            .SetEase(preset.TransitionEase)
            .SetUpdate(preset.UseUnscaledTime)
            .SetLink(gameObject, LinkBehaviour.KillOnDisable)
            .OnComplete(() =>
            {
                activeTween = null;
                if (!isPointerInside)
                {
                    RestoreMotionTargetSiblingOrder();
                }
            });
    }

    private bool IsInteractable()
    {
        return !isSelected && button != null && button.IsInteractable();
    }

    private void CacheReferences()
    {
        if (button == null)
        {
            button = GetComponent<Button>();
        }

        UIButtonSound.ConfigureDefault(button,
            preset != null && preset.ClickSoundId != SoundId.None ? preset.ClickSoundId : SoundId.UiConfirm);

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
