using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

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
    [SerializeField, Min(0f)] private float automaticCloseDelay = 1.5f;

    private readonly HashSet<HintChecklistEntry> observedCompletions = new HashSet<HintChecklistEntry>();
    private readonly HashSet<HintChecklistEntry> pendingAutomaticEntries = new HashSet<HintChecklistEntry>();
    private Tween slideTween;
    private Tween presentationRefreshTween;
    private Tween automaticCloseTween;
    private Sequence completionSequence;
    private bool isHovered;
    private bool isInteractable = true;
    private bool isTrackingProgress;
    private bool manuallyExpanded;
    private bool automaticallyExpanded;
    private bool initialExpansionPending;
    private bool hasInitialPresentationDecision;

    public bool IsExpanded { get; private set; }
    public int DisplayedPageNumber { get; private set; }
    public bool IsPresentingCompletion => completionSequence != null;

    private void Awake()
    {
        InitializeProgressTracking();
        BindButton();
    }

    public void InitializeProgressTracking()
    {
        if (isTrackingProgress)
        {
            return;
        }

        // The parent menu is hidden during dialogue/puzzles. Keep tracking until destruction
        // so completions are queued even while the checklist cannot be shown.
        isTrackingProgress = true;
        ObserveCompletions(false);
        EventBus.Subscribe<FlowProgressChangedEvent>(HandleFlowProgressChanged);
        EventBus.Subscribe<PuzzleStateChangedEvent>(HandlePuzzleStateChanged);
        EventBus.Subscribe<SessionRestoredEvent>(HandleSessionRestored);
        EventBus.Subscribe<GameStateChangedEvent>(HandlePresentationStateChanged);
        EventBus.Subscribe<DialogueStartedEvent>(HandleDialogueStarted);
        EventBus.Subscribe<DialogueEndedEvent>(HandleDialogueEnded);
        EventBus.Subscribe<PopupStackChangedEvent>(HandlePopupStackChanged);
        EventBus.Subscribe<ChapterLoadRequestedEvent>(HandleChapterLoadRequested);
        SceneManager.activeSceneChanged += HandleActiveSceneChanged;
    }

    private void OnEnable()
    {
        InitializeProgressTracking();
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
        ResetDrawer();
    }

    public void ConfigureChapter(ChapterId chapterId, bool show = true)
    {
        InitializeProgressTracking();
        bool matchesChapter = definition != null && definition.ChapterId == chapterId;
        if (matchesChapter && !hasInitialPresentationDecision)
        {
            hasInitialPresentationDecision = true;
            initialExpansionPending = show && AutomaticHintsEnabled && IsFreshChecklist();
        }

        bool visible = matchesChapter && show;
        if (!visible)
        {
            manuallyExpanded = false;
            initialExpansionPending = false;
            if (!AutomaticHintsEnabled || chapterId != ChapterId.None)
            {
                pendingAutomaticEntries.Clear();
            }
        }
        gameObject.SetActive(visible);
        if (visible)
        {
            RefreshChecklist();
        }
    }

    private bool IsFreshChecklist()
    {
        if ((GameServices.Save != null && GameServices.Save.IsRestoring) ||
            (GameServices.SceneFlow != null && GameServices.SceneFlow.EntryMode == ChapterEntryMode.LoadGame))
        {
            return false;
        }

        FlowProgressManager flow = GameServices.FlowProgress;
        foreach (HintChecklistPage page in definition.Pages)
        {
            if (page == null)
            {
                continue;
            }
            foreach (HintChecklistEntry entry in page.Entries)
            {
                if (entry != null &&
                    (entry.IsCompleted(GameServices.PuzzleProgress, flow, GameServices.Inventory) ||
                     (flow != null && flow.WasChecklistEntryPresented(definition, entry))))
                {
                    return false;
                }
            }
        }
        return true;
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
            ResetDrawer();
        }
        else
        {
            SchedulePresentationRefresh();
        }
    }

    private void HandleFlowProgressChanged(FlowProgressChangedEvent eventData)
    {
        if (eventData.Progress != GameServices.FlowProgress)
        {
            return;
        }
        if (eventData.IsReset)
        {
            hasInitialPresentationDecision = false;
            ResetProgressTracking();
            return;
        }
        ObserveCompletions(true);
        RefreshChecklist();
    }

    private void HandlePuzzleStateChanged(PuzzleStateChangedEvent eventData)
    {
        ObserveCompletions(true);
        RefreshChecklist();
    }

    private void HandlePresentationStateChanged(GameStateChangedEvent eventData)
    {
        SchedulePresentationRefresh();
    }

    private void HandleDialogueStarted(DialogueStartedEvent eventData)
    {
        SchedulePresentationRefresh();
    }

    private void HandleDialogueEnded(DialogueEndedEvent eventData)
    {
        SchedulePresentationRefresh();
    }

    private void HandlePopupStackChanged(PopupStackChangedEvent eventData)
    {
        if (eventData.Manager == GameServices.UI)
        {
            SchedulePresentationRefresh();
        }
    }

    private void HandleChapterLoadRequested(ChapterLoadRequestedEvent eventData)
    {
        if (eventData.EntryMode == ChapterEntryMode.NewGame)
        {
            hasInitialPresentationDecision = false;
        }
        ResetProgressTracking();
    }

    private bool AutomaticHintsEnabled => GameServices.Settings == null || GameServices.Settings.Runtime.Game.AutoHint;

    private bool CanPresentCompletions()
    {
        GameManager game = GameServices.Manager;
        return isActiveAndEnabled && isInteractable &&
            (game == null || game.CurrentState == GameState.Playing) &&
            (GameServices.Dialogue == null || !GameServices.Dialogue.IsPlaying) &&
            (GameServices.UI == null || !GameServices.UI.HasOpenPopup) &&
            (GameServices.SceneFlow == null || !GameServices.SceneFlow.IsTransitioning) &&
            (GameServices.Save == null || !GameServices.Save.IsRestoring);
    }

    private void ObserveCompletions(bool notify)
    {
        if (definition == null)
        {
            return;
        }

        FlowProgressManager flow = GameServices.FlowProgress;
        bool canNotify = notify && AutomaticHintsEnabled &&
            (GameServices.Save == null || !GameServices.Save.IsRestoring);
        foreach (HintChecklistPage page in definition.Pages)
        {
            if (page == null)
            {
                continue;
            }
            foreach (HintChecklistEntry entry in page.Entries)
            {
                if (entry == null)
                {
                    continue;
                }
                if (!entry.IsCompleted(GameServices.PuzzleProgress, flow, GameServices.Inventory))
                {
                    observedCompletions.Remove(entry);
                    pendingAutomaticEntries.Remove(entry);
                }
                else if (observedCompletions.Add(entry) && canNotify && flow != null &&
                    !flow.WasChecklistEntryPresented(definition, entry))
                {
                    pendingAutomaticEntries.Add(entry);
                    CancelAutomaticClose();
                }
            }
        }
    }

    private void HandleSessionRestored(SessionRestoredEvent eventData)
    {
        hasInitialPresentationDecision = true;
        ResetProgressTracking();
    }

    private void HandleActiveSceneChanged(Scene previous, Scene next)
    {
        // The menu presenter may configure the new chapter earlier in this event batch.
        bool initialRequest = initialExpansionPending;
        ResetProgressTracking();
        initialExpansionPending = initialRequest;
    }

    private void ResetProgressTracking()
    {
        observedCompletions.Clear();
        pendingAutomaticEntries.Clear();
        manuallyExpanded = false;
        initialExpansionPending = false;
        ResetDrawer();
        ObserveCompletions(false);
        RefreshChecklist();
    }

    private void SchedulePresentationRefresh()
    {
        if (!isActiveAndEnabled || presentationRefreshTween != null)
        {
            return;
        }

        // Coalesce events from the same action and let all subscribers finish changing state.
        presentationRefreshTween = DOVirtual.DelayedCall(0f, () =>
        {
            presentationRefreshTween = null;
            RefreshPresentation();
        }).SetUpdate(true).SetLink(gameObject, LinkBehaviour.KillOnDisable);
    }

    private void RefreshPresentation()
    {
        if (!AutomaticHintsEnabled)
        {
            initialExpansionPending = false;
        }
        if (!IsExpanded && !manuallyExpanded && !initialExpansionPending && pendingAutomaticEntries.Count == 0)
        {
            return;
        }
        if (!CanPresentCompletions())
        {
            if (IsExpanded)
            {
                ResetDrawer();
            }
            return;
        }

        if (initialExpansionPending)
        {
            initialExpansionPending = false;
            // The first view stays open under the same ownership as a manual opening.
            manuallyExpanded = true;
        }
        if (manuallyExpanded && !IsExpanded)
        {
            SetDrawerExpanded(true, true);
        }
        else if (!IsExpanded && AutomaticHintsEnabled && HasPendingAutomaticEntriesOnCurrentPage())
        {
            automaticallyExpanded = true;
            SetDrawerExpanded(true, true);
        }

        if (!automaticallyExpanded || IsPresentingCompletion)
        {
            return;
        }
        if (automaticCloseTween == null)
        {
            automaticCloseTween = DOVirtual.DelayedCall(automaticCloseDelay, CloseAutomaticDrawer)
                .SetUpdate(true).SetLink(gameObject, LinkBehaviour.KillOnDisable);
        }
    }

    private void CloseAutomaticDrawer()
    {
        automaticCloseTween = null;
        if (!automaticallyExpanded || manuallyExpanded)
        {
            return;
        }
        if (!CanPresentCompletions())
        {
            ResetDrawer();
            return;
        }
        automaticallyExpanded = false;
        SetDrawerExpanded(false, true);
    }

    private void CancelAutomaticClose()
    {
        automaticCloseTween?.Kill();
        automaticCloseTween = null;
    }

    private bool HasPendingAutomaticEntriesOnCurrentPage()
    {
        FlowProgressManager flow = GameServices.FlowProgress;
        if (pendingAutomaticEntries.Count == 0 || definition == null || flow == null)
        {
            return false;
        }

        int pageIndex = definition.GetPresentedPageIndex(flow);
        HintChecklistPage page = pageIndex >= 0 ? definition.Pages[pageIndex] : null;
        if (page == null)
        {
            return false;
        }
        foreach (HintChecklistEntry entry in page.Entries)
        {
            if (entry != null && pendingAutomaticEntries.Contains(entry) && !flow.WasChecklistEntryPresented(definition, entry))
            {
                return true;
            }
        }
        return false;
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
        SchedulePresentationRefresh();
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
        if (!IsExpanded || !CanPresentCompletions() || flow == null || IsPresentingCompletion ||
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
                pendingAutomaticEntries.Remove(entry);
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
                pendingAutomaticEntries.Remove(entry);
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
        DisposeProgressTracking();
        StopCompletionPresentation();
        StopTween();
        if (toggleButton != null)
        {
            toggleButton.onClick.RemoveListener(ToggleExpanded);
        }
    }

    public void DisposeProgressTracking()
    {
        presentationRefreshTween?.Kill();
        presentationRefreshTween = null;
        CancelAutomaticClose();
        if (isTrackingProgress)
        {
            EventBus.Unsubscribe<FlowProgressChangedEvent>(HandleFlowProgressChanged);
            EventBus.Unsubscribe<PuzzleStateChangedEvent>(HandlePuzzleStateChanged);
            EventBus.Unsubscribe<SessionRestoredEvent>(HandleSessionRestored);
            EventBus.Unsubscribe<GameStateChangedEvent>(HandlePresentationStateChanged);
            EventBus.Unsubscribe<DialogueStartedEvent>(HandleDialogueStarted);
            EventBus.Unsubscribe<DialogueEndedEvent>(HandleDialogueEnded);
            EventBus.Unsubscribe<PopupStackChangedEvent>(HandlePopupStackChanged);
            EventBus.Unsubscribe<ChapterLoadRequestedEvent>(HandleChapterLoadRequested);
            SceneManager.activeSceneChanged -= HandleActiveSceneChanged;
            isTrackingProgress = false;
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

        manuallyExpanded = expanded;
        automaticallyExpanded = false;
        initialExpansionPending = false;
        CancelAutomaticClose();
        if (!expanded)
        {
            // An explicit dismissal must not immediately reopen the same notification.
            pendingAutomaticEntries.Clear();
        }
        SetDrawerExpanded(expanded, animated);
    }

    private void SetDrawerExpanded(bool expanded, bool animated)
    {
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
        automaticallyExpanded = false;
        presentationRefreshTween?.Kill();
        presentationRefreshTween = null;
        CancelAutomaticClose();
        StopCompletionPresentation();
        IsExpanded = false;
        UpdateInputArea();
        MoveDrawer(0f, false);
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
