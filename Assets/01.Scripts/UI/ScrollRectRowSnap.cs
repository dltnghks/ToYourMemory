using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(ScrollRect))]
public sealed class ScrollRectRowSnap : MonoBehaviour, IBeginDragHandler, IEndDragHandler, IScrollHandler
{
    [SerializeField] private ScrollRect scrollRect;
    [SerializeField] private GridLayoutGroup gridLayout;
    [Min(0f)]
    [SerializeField] private float snapDuration = 0.12f;
    [Min(0f)]
    [SerializeField] private float scrollSettledDelay = 0.05f;
    [SerializeField] private bool snapMouseWheelToRows = true;
    [SerializeField] private bool disableInertia = true;

    private bool isDragging;
    private bool isSnapping;
    private bool isApplyingPosition;
    private bool isSnapPending;
    private bool hasOriginalScrollSensitivity;
    private bool hasOriginalInertia;
    private bool hasOriginalScrollbarSteps;
    private float originalScrollSensitivity;
    private bool originalInertia;
    private int originalScrollbarSteps;
    private float snapStartPosition;
    private float snapTargetPosition;
    private float snapElapsed;
    private float lastScrollChangedTime;
    private SoundId scrollUpSound;
    private SoundId scrollDownSound;
    private bool isUserScrolling;
    private bool isRefreshingLayout;
    private float lastSoundRowPosition;

    private void Awake()
    {
        CacheReferences();
    }

    private void OnEnable()
    {
        CacheReferences();
        Subscribe();
        ApplyScrollConfiguration();
        if (HasValidLayout())
        {
            lastSoundRowPosition = GetSoundRowPosition();
        }
    }

    private void OnDisable()
    {
        Unsubscribe();
        RestoreScrollConfiguration();
        isDragging = false;
        isSnapping = false;
        isSnapPending = false;
        isUserScrolling = false;
    }

    private void Update()
    {
        if (isSnapping)
        {
            UpdateSnapAnimation();
            return;
        }

        if (!isSnapPending || isDragging || Time.unscaledTime - lastScrollChangedTime < scrollSettledDelay)
        {
            return;
        }

        isSnapPending = false;
        if (scrollRect != null)
        {
            scrollRect.StopMovement();
        }

        SnapToNearestRow(true);
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left)
        {
            return;
        }

        BeginUserScroll();
        isDragging = true;
        isSnapPending = false;
        isSnapping = false;
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        if (!isDragging)
        {
            return;
        }

        isDragging = false;
        isSnapPending = false;
        if (scrollRect != null)
        {
            scrollRect.StopMovement();
        }

        SnapToNearestRow(true);
        EndUserScroll();
    }

    public void OnScroll(PointerEventData eventData)
    {
        if (!isActiveAndEnabled || !snapMouseWheelToRows || !HasValidLayout()
            || !scrollRect.IsActive() || !scrollRect.vertical
            || Mathf.Approximately(eventData.scrollDelta.y, 0f))
        {
            return;
        }

        float rowHeight = GetRowHeight();
        if (rowHeight <= 0f)
        {
            return;
        }

        float previousRowPosition = GetSoundRowPosition();
        float currentPosition = GetNearestRowPosition(GetCurrentScrollPosition());
        float direction = -Mathf.Sign(eventData.scrollDelta.y);
        isSnapping = false;
        isSnapPending = false;
        scrollRect.StopMovement();
        SetScrollPosition(currentPosition + direction * rowHeight);
        PlayScrollSound(previousRowPosition, GetSoundRowPosition());
        lastSoundRowPosition = GetSoundRowPosition();
    }

    public void ConfigureScrollSounds(SoundId upSound, SoundId downSound)
    {
        scrollUpSound = upSound;
        scrollDownSound = downSound;
    }

    public void BeginUserScroll()
    {
        if (!isActiveAndEnabled || !HasValidLayout() || isUserScrolling)
        {
            return;
        }

        isUserScrolling = true;
    }

    public void EndUserScroll(bool playSound = true)
    {
        if (playSound)
        {
            UpdateScrollSound();
        }
        isUserScrolling = false;
    }

    public void RefreshLayout()
    {
        CacheReferences();
        if (!HasValidLayout())
        {
            return;
        }

        isRefreshingLayout = true;
        try
        {
            Canvas.ForceUpdateCanvases();
            ApplyScrollConfiguration();
            SnapToNearestRow(false);
        }
        finally
        {
            lastSoundRowPosition = GetSoundRowPosition();
            isRefreshingLayout = false;
        }
    }

    private void HandleScrollPositionChanged(Vector2 normalizedPosition)
    {
        if (!isApplyingPosition)
        {
            if (isUserScrolling)
            {
                UpdateScrollSound();
            }
            else if (HasValidLayout())
            {
                lastSoundRowPosition = GetSoundRowPosition();
            }
        }

        if (isApplyingPosition || isDragging || isSnapping)
        {
            return;
        }

        isSnapPending = true;
        lastScrollChangedTime = Time.unscaledTime;
    }

    private void UpdateScrollSound()
    {
        if (!isUserScrolling || isRefreshingLayout || !HasValidLayout())
        {
            return;
        }

        float position = GetSoundRowPosition();
        PlayScrollSound(lastSoundRowPosition, position);
        lastSoundRowPosition = position;
    }

    private float GetSoundRowPosition()
    {
        float position = GetCurrentScrollPosition();
        float maximum = GetMaximumScrollPosition();
        // A final partial row still counts as a step when the wheel reaches the bottom.
        return Mathf.Approximately(position, maximum) ? maximum : GetNearestRowPosition(position);
    }

    private void PlayScrollSound(float previousPosition, float position)
    {
        if (Mathf.Abs(position - previousPosition) < 0.01f)
        {
            return;
        }

        SoundId sound = position > previousPosition ? scrollDownSound : scrollUpSound;
        if (sound != SoundId.None)
        {
            GameServices.Audio?.Play(sound);
        }
    }

    private void SnapToNearestRow(bool animate)
    {
        if (!HasValidLayout())
        {
            return;
        }

        float currentPosition = GetCurrentScrollPosition();
        float targetPosition = GetNearestRowPosition(currentPosition);
        if (!animate || snapDuration <= 0f || Mathf.Approximately(currentPosition, targetPosition))
        {
            SetScrollPosition(targetPosition);
            return;
        }

        snapStartPosition = currentPosition;
        snapTargetPosition = targetPosition;
        snapElapsed = 0f;
        isSnapping = true;
    }

    private void UpdateSnapAnimation()
    {
        snapElapsed += Time.unscaledDeltaTime;
        float progress = snapDuration <= 0f ? 1f : Mathf.Clamp01(snapElapsed / snapDuration);
        float easedProgress = Mathf.SmoothStep(0f, 1f, progress);
        SetScrollPosition(Mathf.Lerp(snapStartPosition, snapTargetPosition, easedProgress));

        if (progress >= 1f)
        {
            isSnapping = false;
        }
    }

    private float GetNearestRowPosition(float position)
    {
        float rowHeight = GetRowHeight();
        if (rowHeight <= 0f)
        {
            return 0f;
        }

        float nearestRow = Mathf.Round(position / rowHeight);
        return Mathf.Clamp(nearestRow * rowHeight, 0f, GetMaximumScrollPosition());
    }

    private float GetCurrentScrollPosition()
    {
        return Mathf.Clamp(scrollRect.content.anchoredPosition.y, 0f, GetMaximumScrollPosition());
    }

    private float GetMaximumScrollPosition()
    {
        RectTransform content = scrollRect.content;
        RectTransform viewport = scrollRect.viewport != null ? scrollRect.viewport : scrollRect.transform as RectTransform;
        if (content == null || viewport == null)
        {
            return 0f;
        }

        return Mathf.Max(0f, content.rect.height - viewport.rect.height);
    }

    private float GetRowHeight()
    {
        return gridLayout != null ? gridLayout.cellSize.y + gridLayout.spacing.y : 0f;
    }

    private void SetScrollPosition(float position)
    {
        float maximumPosition = GetMaximumScrollPosition();
        float clampedPosition = Mathf.Clamp(position, 0f, maximumPosition);
        float normalizedPosition = maximumPosition <= 0f ? 1f : 1f - clampedPosition / maximumPosition;

        isApplyingPosition = true;
        scrollRect.verticalNormalizedPosition = normalizedPosition;
        isApplyingPosition = false;
    }

    private void CacheReferences()
    {
        scrollRect = scrollRect != null ? scrollRect : GetComponent<ScrollRect>();
        if (gridLayout == null && scrollRect != null && scrollRect.content != null)
        {
            gridLayout = scrollRect.content.GetComponent<GridLayoutGroup>();
        }
    }

    private bool HasValidLayout()
    {
        return scrollRect != null && scrollRect.content != null && gridLayout != null;
    }

    private void Subscribe()
    {
        if (scrollRect == null)
        {
            return;
        }

        scrollRect.onValueChanged.RemoveListener(HandleScrollPositionChanged);
        scrollRect.onValueChanged.AddListener(HandleScrollPositionChanged);
    }

    private void Unsubscribe()
    {
        if (scrollRect != null)
        {
            scrollRect.onValueChanged.RemoveListener(HandleScrollPositionChanged);
        }
    }

    private void ApplyScrollConfiguration()
    {
        if (!HasValidLayout())
        {
            return;
        }

        if (!hasOriginalScrollSensitivity)
        {
            originalScrollSensitivity = scrollRect.scrollSensitivity;
            hasOriginalScrollSensitivity = true;
        }

        if (!hasOriginalInertia)
        {
            originalInertia = scrollRect.inertia;
            hasOriginalInertia = true;
        }

        if (snapMouseWheelToRows)
        {
            // ScrollRect receives the same event; only this component applies the wheel step.
            scrollRect.scrollSensitivity = 0f;
        }
        else
        {
            scrollRect.scrollSensitivity = originalScrollSensitivity;
        }

        if (disableInertia)
        {
            scrollRect.inertia = false;
        }

        Scrollbar scrollbar = scrollRect.verticalScrollbar;
        if (scrollbar != null)
        {
            if (!hasOriginalScrollbarSteps)
            {
                originalScrollbarSteps = scrollbar.numberOfSteps;
                hasOriginalScrollbarSteps = true;
            }

            // Keep dragging continuous; the relay snaps only after the handle is released.
            scrollbar.numberOfSteps = 0;
            ScrollbarRowSnapDragRelay relay = scrollbar.GetComponent<ScrollbarRowSnapDragRelay>();
            if (relay == null)
            {
                relay = scrollbar.gameObject.AddComponent<ScrollbarRowSnapDragRelay>();
            }
            relay.SetRowSnap(this);
        }
    }

    private void RestoreScrollConfiguration()
    {
        if (scrollRect == null)
        {
            return;
        }

        if (hasOriginalScrollSensitivity)
        {
            scrollRect.scrollSensitivity = originalScrollSensitivity;
        }

        if (hasOriginalInertia)
        {
            scrollRect.inertia = originalInertia;
        }

        if (hasOriginalScrollbarSteps && scrollRect.verticalScrollbar != null)
        {
            scrollRect.verticalScrollbar.numberOfSteps = originalScrollbarSteps;
        }
    }
}
