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

    [Header("Checklist")]
    [SerializeField] private HintChecklistDefinition definition;
    [SerializeField] private HintChecklistItem[] items;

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
    [SerializeField, Min(0f)] private float checkAnimationDuration = 0.5f;
    [SerializeField, Min(0f)] private float checkInterval = 0.1f;
    [SerializeField, Min(0f)] private float completedPageHoldDuration = 0.6f;
    [SerializeField, Min(0f)] private float pageFadeDuration = 0.15f;

    private Tween slideTween;
    private Sequence completionSequence;
    private bool isHovered;
    private bool isInteractable = true;

    public bool IsExpanded { get; private set; }
    public int DisplayedPageNumber { get; private set; }
    public bool IsPresentingCompletion => completionSequence != null;

    private void Awake()
    {
        BindButton();
    }

    private void OnEnable()
    {
        EventBus.Subscribe<FlowProgressChangedEvent>(HandleFlowProgressChanged);
        EventBus.Subscribe<PuzzleStateChangedEvent>(HandlePuzzleStateChanged);
        BindButton();
        ResetDrawer();
        RefreshChecklist();
    }

    private void Start()
    {
        RefreshChecklist();
    }

    private void OnDisable()
    {
        EventBus.Unsubscribe<FlowProgressChangedEvent>(HandleFlowProgressChanged);
        EventBus.Unsubscribe<PuzzleStateChangedEvent>(HandlePuzzleStateChanged);
        ResetDrawer();
    }

    public void ConfigureChapter(ChapterId chapterId)
    {
        bool visible = definition != null && definition.ChapterId == chapterId;
        gameObject.SetActive(visible);
        if (visible)
        {
            RefreshChecklist();
        }
    }

    public void SetInteractable(bool interactable)
    {
        if (isInteractable == interactable)
        {
            return;
        }

        isInteractable = interactable;
        if (toggleButton != null)
        {
            toggleButton.interactable = interactable;
        }

        if (!interactable)
        {
            isHovered = false;
            SetExpanded(false);
        }
    }

    private void HandleFlowProgressChanged(FlowProgressChangedEvent eventData)
    {
        if (eventData.IsReset)
        {
            StopCompletionPresentation();
        }
        RefreshChecklist();
    }

    private void HandlePuzzleStateChanged(PuzzleStateChangedEvent eventData)
    {
        RefreshChecklist();
    }

    private void RefreshChecklist()
    {
        if (definition == null || items == null || IsPresentingCompletion)
        {
            return;
        }

        FlowProgressManager flow = GameServices.FlowProgress;
        int pageIndex = definition.GetPresentedPageIndex(flow);
        RenderPage(flow, pageIndex);
        PresentPendingCompletions();
    }

    private void RenderPage(FlowProgressManager flow, int pageIndex)
    {
        HintChecklistPage page = pageIndex >= 0 ? definition.Pages[pageIndex] : null;
        DisplayedPageNumber = pageIndex + 1;

        for (int i = 0; i < items.Length; i++)
        {
            HintChecklistItem item = items[i];
            if (item == null)
            {
                continue;
            }

            HintChecklistEntry entry = page != null && i < page.Entries.Count ? page.Entries[i] : null;
            item.gameObject.SetActive(entry != null);
            if (entry != null)
            {
                item.SetContent(entry.Text, flow != null && flow.WasChecklistEntryPresented(definition, entry));
            }
        }
    }

    private void PresentPendingCompletions()
    {
        FlowProgressManager flow = GameServices.FlowProgress;
        if (!IsExpanded || !isActiveAndEnabled || flow == null || IsPresentingCompletion ||
            DisplayedPageNumber <= 0)
        {
            return;
        }

        HintChecklistPage page = definition.Pages[DisplayedPageNumber - 1];
        if (page == null)
        {
            return;
        }

        PuzzleProgressManager puzzles = GameServices.PuzzleProgress;
        InventoryManager inventory = GameServices.Inventory;
        Sequence sequence = null;
        for (int i = 0; i < page.Entries.Count && i < items.Length; i++)
        {
            HintChecklistEntry entry = page.Entries[i];
            HintChecklistItem item = items[i];
            if (entry == null || item == null || flow.WasChecklistEntryPresented(definition, entry) ||
                !entry.IsCompleted(puzzles, flow, inventory))
            {
                continue;
            }

            if (!Application.isPlaying)
            {
                flow.MarkChecklistEntryPresented(definition, entry);
                continue;
            }

            if (sequence == null)
            {
                sequence = DOTween.Sequence().SetUpdate(true).SetLink(gameObject, LinkBehaviour.KillOnDisable);
                if (slideTween != null && slideTween.IsActive())
                {
                    sequence.AppendInterval(Mathf.Max(0f, slideTween.Duration() - slideTween.Elapsed()));
                }
            }
            sequence.AppendCallback(() => item.AnimateCompletion(checkAnimationDuration));
            sequence.AppendInterval(checkAnimationDuration);
            sequence.AppendCallback(() =>
            {
                flow.MarkChecklistEntryPresented(definition, entry);
                item.SetContent(entry.Text, true);
            });
            sequence.AppendInterval(checkInterval);
        }

        if (!Application.isPlaying)
        {
            int nextPage = definition.GetPresentedPageIndex(flow);
            if (nextPage != DisplayedPageNumber - 1)
            {
                RefreshChecklist();
            }
            else
            {
                for (int i = 0; i < page.Entries.Count && i < items.Length; i++)
                {
                    if (items[i] != null && page.Entries[i] != null)
                    {
                        items[i].SetContent(page.Entries[i].Text, flow.WasChecklistEntryPresented(definition, page.Entries[i]));
                    }
                }
            }
            return;
        }

        if (sequence == null)
        {
            return;
        }

        if (page.IsCompleted(puzzles, flow, inventory) && DisplayedPageNumber < definition.Pages.Count)
        {
            sequence.AppendInterval(completedPageHoldDuration);
            if (checklistContent != null)
            {
                sequence.Append(checklistContent.DOFade(0f, pageFadeDuration));
                sequence.AppendCallback(() =>
                {
                    RenderPage(flow, definition.GetPresentedPageIndex(flow));
                });
                sequence.Append(checklistContent.DOFade(1f, pageFadeDuration));
            }
        }
        completionSequence = sequence;
        sequence.OnComplete(() =>
        {
            completionSequence = null;
            RefreshChecklist();
        });
    }

    private void StopCompletionPresentation()
    {
        completionSequence?.Kill();
        completionSequence = null;
        if (checklistContent != null)
        {
            checklistContent.alpha = 1f;
        }
        if (items != null)
        {
            for (int i = 0; i < items.Length; i++)
            {
                items[i]?.StopCompletionAnimation();
            }
        }
    }

    private void OnDestroy()
    {
        StopCompletionPresentation();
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
        if (expanded && !isInteractable)
        {
            return;
        }

        if (!expanded)
        {
            StopCompletionPresentation();
        }
        IsExpanded = expanded;
        UpdateInputArea();
        MoveDrawer(slideDuration, animated);
        RefreshChecklist();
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
