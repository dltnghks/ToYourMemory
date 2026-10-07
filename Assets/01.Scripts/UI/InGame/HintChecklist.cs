using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;

[DisallowMultipleComponent]
[RequireComponent(typeof(RectTransform))]
public sealed class HintChecklist : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [SerializeField] private RectTransform drawer;
    [SerializeField] private UnityEngine.UI.Button toggleButton;
    [SerializeField] private CanvasGroup checklistContent;

    [Header("Drawer Positions")]
    [SerializeField] private float collapsedPosition = -300f;
    [SerializeField] private float hoveredPosition = -278f;
    [SerializeField] private float expandedPosition = 22f;

    [Header("Tab Input")]
    [SerializeField] private float expandedTabOffset = 303f;
    [SerializeField] private float collapsedTabWidth = 106f;
    [SerializeField] private float expandedTabWidth = 79f;

    [Header("Animation")]
    [SerializeField, Min(0f)] private float hoverDuration = 0.12f;
    [SerializeField, Min(0f)] private float slideDuration = 0.25f;

    private Tween slideTween;
    private bool isHovered;

    public bool IsExpanded { get; private set; }

    private void Awake()
    {
        BindButton();
    }

    private void OnEnable()
    {
        BindButton();
        ResetDrawer();
    }

    private void OnDisable()
    {
        ResetDrawer();
    }

    private void OnDestroy()
    {
        StopTween();
        if (toggleButton != null)
        {
            toggleButton.onClick.RemoveListener(ToggleExpanded);
        }
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (!isActiveAndEnabled || toggleButton == null || !toggleButton.IsInteractable())
        {
            return;
        }

        isHovered = true;
        if (!IsExpanded)
        {
            MoveDrawer(hoverDuration, true);
        }
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        isHovered = false;
        if (!IsExpanded)
        {
            MoveDrawer(hoverDuration, isActiveAndEnabled);
        }
    }

    public void SetExpanded(bool expanded, bool animated = true)
    {
        IsExpanded = expanded;
        UpdateInputArea();
        MoveDrawer(slideDuration, animated);
    }

    private void BindButton()
    {
        if (toggleButton == null)
        {
            return;
        }

        toggleButton.onClick.RemoveListener(ToggleExpanded);
        toggleButton.onClick.AddListener(ToggleExpanded);
    }

    private void ToggleExpanded()
    {
        isHovered = false;
        SetExpanded(!IsExpanded);
    }

    private void ResetDrawer()
    {
        isHovered = false;
        SetExpanded(false, false);
    }

    private void UpdateInputArea()
    {
        if (checklistContent != null)
        {
            checklistContent.interactable = IsExpanded;
            checklistContent.blocksRaycasts = IsExpanded;
        }

        if (toggleButton == null)
        {
            return;
        }

        RectTransform inputRect = (RectTransform)toggleButton.transform;
        Vector2 position = inputRect.anchoredPosition;
        Vector2 size = inputRect.sizeDelta;
        position.x = IsExpanded ? expandedPosition + expandedTabOffset : 0f;
        size.x = IsExpanded ? expandedTabWidth : collapsedTabWidth;
        inputRect.anchoredPosition = position;
        inputRect.sizeDelta = size;
    }

    private void MoveDrawer(float duration, bool animated)
    {
        StopTween();
        if (drawer == null)
        {
            return;
        }

        float targetPosition = IsExpanded ? expandedPosition
            : isHovered ? hoveredPosition : collapsedPosition;
        if (!animated || !Application.isPlaying || duration <= 0f)
        {
            Vector2 position = drawer.anchoredPosition;
            position.x = targetPosition;
            drawer.anchoredPosition = position;
            return;
        }

        slideTween = drawer.DOAnchorPosX(targetPosition, duration)
            .SetEase(Ease.OutCubic)
            .SetUpdate(true)
            .SetLink(gameObject, LinkBehaviour.KillOnDisable)
            .OnComplete(() => slideTween = null);
    }

    private void StopTween()
    {
        slideTween?.Kill();
        slideTween = null;
    }
}
