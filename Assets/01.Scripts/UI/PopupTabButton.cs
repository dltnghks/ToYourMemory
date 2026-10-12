using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;

[DisallowMultipleComponent]
[RequireComponent(typeof(UnityEngine.UI.Button))]
[RequireComponent(typeof(UIButtonStateVisual))]
public sealed class PopupTabButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [SerializeField] private PopupTabLayout layout;

    private UnityEngine.UI.Button button;
    private UIButtonStateVisual stateVisual;
    private RectTransform rectTransform;
    private Tween hoverTween;

    public bool IsSelected { get; private set; }

    private void Awake()
    {
        CacheReferences();
        button.onClick.AddListener(Select);
    }

    private void OnDisable()
    {
        ResetMotion();
    }

    private void OnDestroy()
    {
        StopTween();
        if (button != null)
        {
            button.onClick.RemoveListener(Select);
        }
    }

    public void Initialize(PopupTabLayout layout)
    {
        this.layout = layout;
        CacheReferences();
    }

    public void Select()
    {
        layout?.Select(this);
    }

    public void ApplySelection(bool selected)
    {
        CacheReferences();
        IsSelected = selected;
        ResetMotion();
        stateVisual.SetSelected(selected);
        stateVisual.Refresh();
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        CacheReferences();
        if (!isActiveAndEnabled || IsSelected || layout == null || !button.IsInteractable())
        {
            return;
        }

        TweenScale(layout.HoverScale);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (!IsSelected)
        {
            TweenScale(1f);
        }
    }

    private void CacheReferences()
    {
        button = button != null ? button : GetComponent<UnityEngine.UI.Button>();
        stateVisual = stateVisual != null ? stateVisual : GetComponent<UIButtonStateVisual>();
        rectTransform = rectTransform != null ? rectTransform : GetComponent<RectTransform>();
    }

    private void TweenScale(float scale)
    {
        CacheReferences();
        StopTween();
        float duration = layout != null ? layout.HoverDuration : 0f;
        if (!Application.isPlaying || duration <= 0f)
        {
            rectTransform.localScale = Vector3.one * scale;
            return;
        }

        hoverTween = rectTransform.DOScale(Vector3.one * scale, duration)
            .SetEase(Ease.OutQuad)
            .SetUpdate(true)
            .SetLink(gameObject, LinkBehaviour.KillOnDisable)
            .OnComplete(() => hoverTween = null);
    }

    private void ResetMotion()
    {
        StopTween();
        if (rectTransform != null)
        {
            rectTransform.localScale = Vector3.one;
        }
    }

    private void StopTween()
    {
        if (hoverTween != null)
        {
            hoverTween.Kill();
            hoverTween = null;
        }
    }
}
