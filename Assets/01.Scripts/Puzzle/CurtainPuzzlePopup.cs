using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class CurtainPuzzlePopup : PuzzlePopupBase, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    [Header("Curtain Puzzle")]
    [SerializeField] private RectTransform puzzleArea;
    [SerializeField] private RectTransform leftCurtain;
    [SerializeField] private Image curtainImage;
    [SerializeField] private Texture2D[] curtainTextures;

    [Header("Tuning")]
    [Tooltip("Fallback drag distance in puzzle-area units when the curtain frames have no usable opening span.")]
    [Min(1f)]
    [SerializeField] private float dragPixelsToComplete = 320f;
    [SerializeField] private bool requireLowerLeftStart = true;
    [SerializeField] private Vector2 lowerLeftStartZoneSize = new Vector2(220f, 160f);
    [Range(0.1f, 1f)]
    [SerializeField] private float completeThreshold = 0.95f;

    private Sprite[] curtainSprites;
    private bool isDraggingCurtain;
    private Vector2 dragStartPointerPosition;
    private Camera dragEventCamera;
    private RectTransform dragArea;
    private float dragStartProgress;
    private float openProgress;
    private float closedCurtainWidth;
    private IDisposable curtainMovementSound;
    private float lastCurtainMovementTime;

    protected override void Awake()
    {
        base.Awake();
        ResolveCurtainImage();
        BuildCurtainSprites();
        SetOpenProgress(0f);
    }

    protected override void OnPuzzleInitialized(PuzzleController controller)
    {
        base.OnPuzzleInitialized(controller);
        StopCurtainMovementSound();
        isDraggingCurtain = false;

        float initialProgress = controller != null && controller.IsSolved ? 1f : 0f;
        SetOpenProgress(initialProgress);
    }

    protected override void OnShow()
    {
        base.OnShow();
        ResolveCurtainImage();
        BuildCurtainSprites();
        UpdateVisuals();
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (!CanDrag() || !IsValidDragStart(eventData))
        {
            isDraggingCurtain = false;
            StopCurtainMovementSound();
            return;
        }

        dragArea = GetPuzzleArea();
        dragEventCamera = eventData.pressEventCamera;
        if (dragArea == null || !RectTransformUtility.ScreenPointToLocalPointInRectangle(
            dragArea, eventData.position, dragEventCamera, out _))
        {
            isDraggingCurtain = false;
            StopCurtainMovementSound();
            return;
        }
        isDraggingCurtain = true;
        dragStartPointerPosition = eventData.position;
        dragStartProgress = openProgress;
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (!CanDrag() || !isDraggingCurtain || eventData == null || dragArea == null)
        {
            return;
        }

        // Convert both points through the current UI transform so canvas scaling does not change drag speed.
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(dragArea, dragStartPointerPosition,
            dragEventCamera, out Vector2 startPoint) ||
            !RectTransformUtility.ScreenPointToLocalPointInRectangle(dragArea, eventData.position,
                dragEventCamera, out Vector2 currentPoint))
        {
            return;
        }
        float dragDistance = TryGetOpeningSpan(out float closedLeft, out float openedLeft)
            ? openedLeft - closedLeft
            : Mathf.Max(1f, dragPixelsToComplete);
        float previousProgress = openProgress;
        SetOpenProgress(dragStartProgress + (currentPoint.x - startPoint.x) / dragDistance);
        if (!Mathf.Approximately(previousProgress, openProgress))
        {
            lastCurtainMovementTime = Time.unscaledTime;
            if (curtainMovementSound == null)
            {
                curtainMovementSound = GameServices.Audio?.PlayLoop(SoundId.CurtainMove);
            }
        }
        TryComplete();
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        isDraggingCurtain = false;
        StopCurtainMovementSound();
        TryComplete();
    }

    protected override void OnHide()
    {
        isDraggingCurtain = false;
        StopCurtainMovementSound();
        base.OnHide();
    }

    private void Update()
    {
        if (curtainMovementSound != null &&
            (!CanDrag() || !isDraggingCurtain || Time.unscaledTime - lastCurtainMovementTime > 0.12f))
        {
            StopCurtainMovementSound();
        }
    }

    private void OnDisable()
    {
        isDraggingCurtain = false;
        StopCurtainMovementSound();
    }

    private void StopCurtainMovementSound()
    {
        curtainMovementSound?.Dispose();
        curtainMovementSound = null;
    }

    private bool CanDrag()
    {
        return Controller != null && Controller.State == PuzzleState.InProgress;
    }

    private RectTransform GetPuzzleArea()
    {
        if (puzzleArea != null)
        {
            return puzzleArea;
        }

        RectTransform contentRoot = FindChildComponent<RectTransform>("ContentRoot");
        return contentRoot != null ? contentRoot : transform as RectTransform;
    }

    private bool IsValidDragStart(PointerEventData eventData)
    {
        if (eventData == null)
        {
            return false;
        }

        if (!requireLowerLeftStart)
        {
            return true;
        }

        RectTransform area = GetPuzzleArea();
        if (area == null)
        {
            return eventData.position.x <= lowerLeftStartZoneSize.x && eventData.position.y <= lowerLeftStartZoneSize.y;
        }

        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(area, eventData.position, eventData.pressEventCamera, out Vector2 localPoint))
        {
            return false;
        }

        Rect rect = area.rect;
        float leftLimit = rect.xMin + lowerLeftStartZoneSize.x;
        float bottomLimit = rect.yMin + lowerLeftStartZoneSize.y;
        return localPoint.x <= leftLimit && localPoint.y <= bottomLimit;
    }

    private void ResolveCurtainImage()
    {
        if (curtainImage == null && leftCurtain != null)
        {
            curtainImage = leftCurtain.GetComponent<Image>();
        }

        if (curtainImage == null)
        {
            curtainImage = FindChildComponent<Image>("CurtainImage");
        }

        if (curtainImage != null && closedCurtainWidth <= 0f)
        {
            closedCurtainWidth = curtainImage.rectTransform.rect.width;
        }
    }

    private void BuildCurtainSprites()
    {
        if (curtainSprites != null || curtainTextures == null || curtainTextures.Length == 0)
        {
            return;
        }

        curtainSprites = new Sprite[curtainTextures.Length];
        for (int i = 0; i < curtainTextures.Length; i++)
        {
            Texture2D texture = curtainTextures[i];
            if (texture == null)
            {
                continue;
            }

            curtainSprites[i] = Sprite.Create(
                texture,
                new Rect(0f, 0f, texture.width, texture.height),
                new Vector2(0.5f, 0.5f),
                100f);
            curtainSprites[i].name = $"{name}_CurtainFrame_{i:00}";
        }
    }

    private void SetOpenProgress(float progress)
    {
        openProgress = Mathf.Clamp01(progress);
        UpdateVisuals();
    }

    private void UpdateVisuals()
    {
        UpdateCurtainImage();
        UpdateCurtainRaycastTarget();
        RefreshCommonState();
    }

    private void UpdateCurtainRaycastTarget()
    {
        if (curtainImage == null)
        {
            return;
        }

        curtainImage.raycastTarget = Controller == null || Controller.State == PuzzleState.InProgress;
    }

    private void UpdateCurtainImage()
    {
        if (curtainImage == null || curtainSprites == null || curtainSprites.Length == 0)
        {
            return;
        }

        int frameIndex = GetCurtainFrameIndex();
        frameIndex = Mathf.Clamp(frameIndex, 0, curtainSprites.Length - 1);
        Sprite frame = curtainSprites[frameIndex];
        if (frame != null)
        {
            curtainImage.sprite = frame;
            if (TryGetFrameWidth(curtainSprites[0], out float closedWidth) &&
                TryGetFrameWidth(curtainSprites[curtainSprites.Length - 1], out float openedWidth))
            {
                // Keep the authored right anchor and height while the grabbed edge follows the pointer continuously.
                curtainImage.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,
                    Mathf.Lerp(closedWidth, openedWidth, openProgress));
                curtainImage.preserveAspect = false;
            }
            else
            {
                curtainImage.preserveAspect = true;
            }
            curtainImage.color = Color.white;
        }
    }

    private int GetCurtainFrameIndex()
    {
        int lastFrame = curtainSprites.Length - 1;
        if (openProgress >= 1f)
        {
            return lastFrame;
        }
        if (!TryGetOpeningSpan(out float closedLeft, out float openedLeft))
        {
            return Mathf.Min(Mathf.RoundToInt(openProgress * lastFrame), Mathf.Max(0, lastFrame - 1));
        }

        float targetLeft = Mathf.Lerp(closedLeft, openedLeft, openProgress);
        int closestFrame = 0;
        float closestDistance = float.PositiveInfinity;
        // The final frame appears only when TryComplete snaps to fully open.
        for (int i = 0; i < lastFrame; i++)
        {
            if (TryGetFrameLeft(curtainSprites[i], out float left))
            {
                float distance = Mathf.Abs(targetLeft - left);
                if (distance < closestDistance)
                {
                    closestDistance = distance;
                    closestFrame = i;
                }
            }
        }
        return closestFrame;
    }

    private bool TryGetOpeningSpan(out float closedLeft, out float openedLeft)
    {
        closedLeft = 0f;
        openedLeft = 0f;
        return curtainSprites != null && curtainSprites.Length > 1 &&
            TryGetFrameLeft(curtainSprites[0], out closedLeft) &&
            TryGetFrameLeft(curtainSprites[curtainSprites.Length - 1], out openedLeft) &&
            openedLeft - closedLeft > 0.001f;
    }

    private bool TryGetFrameLeft(Sprite frame, out float left)
    {
        left = 0f;
        RectTransform area = GetPuzzleArea();
        if (area == null || !TryGetFrameWidth(frame, out float width))
        {
            return false;
        }

        RectTransform imageTransform = curtainImage.rectTransform;
        float x = -width * imageTransform.pivot.x;
        Vector3 worldPoint = imageTransform.TransformPoint(new Vector3(x, imageTransform.rect.center.y, 0f));
        left = area.InverseTransformPoint(worldPoint).x;
        return true;
    }

    private bool TryGetFrameWidth(Sprite frame, out float width)
    {
        width = 0f;
        if (frame == null || curtainImage == null || frame.rect.height <= 0f || closedCurtainWidth <= 0f)
        {
            return false;
        }

        // Use the original closed width so resizing the current frame cannot shorten the next drag's travel.
        width = Mathf.Min(closedCurtainWidth, curtainImage.rectTransform.rect.height * frame.rect.width / frame.rect.height);
        return width > 0f;
    }

    private void TryComplete()
    {
        if (Controller == null || Controller.State != PuzzleState.InProgress || openProgress < completeThreshold)
        {
            return;
        }

        SetOpenProgress(1f);
        StopCurtainMovementSound();
        CompletePuzzle();

        UpdateCurtainRaycastTarget();
    }

    private void OnDestroy()
    {
        StopCurtainMovementSound();
        if (curtainSprites == null)
        {
            return;
        }

        for (int i = 0; i < curtainSprites.Length; i++)
        {
            if (curtainSprites[i] != null)
            {
                Destroy(curtainSprites[i]);
            }
        }
    }

    private T FindChildComponent<T>(string childName) where T : Component
    {
        Transform[] children = GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < children.Length; i++)
        {
            Transform child = children[i];
            if (child.name == childName && child.TryGetComponent(out T component))
            {
                return component;
            }
        }

        return null;
    }

}
