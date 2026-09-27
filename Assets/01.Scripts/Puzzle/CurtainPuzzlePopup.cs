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
    [Min(1f)]
    [SerializeField] private float dragPixelsToComplete = 320f;
    [SerializeField] private bool requireLowerLeftStart = true;
    [SerializeField] private Vector2 lowerLeftStartZoneSize = new Vector2(220f, 160f);
    [Range(0.1f, 1f)]
    [SerializeField] private float completeThreshold = 0.95f;

    private Sprite[] curtainSprites;
    private bool isDraggingCurtain;
    private float dragStartMouseX;
    private float dragStartProgress;
    private float openProgress;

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

        float initialProgress = controller != null && controller.State == PuzzleState.Completed ? 1f : 0f;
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
            return;
        }

        isDraggingCurtain = true;
        dragStartMouseX = eventData.position.x;
        dragStartProgress = openProgress;
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (!CanDrag() || !isDraggingCurtain || eventData == null)
        {
            return;
        }

        float mouseXDelta = eventData.position.x - dragStartMouseX;
        SetOpenProgress(dragStartProgress + mouseXDelta / dragPixelsToComplete);
        TryComplete();
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        isDraggingCurtain = false;
        TryComplete();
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

        int frameIndex = Mathf.RoundToInt(openProgress * (curtainSprites.Length - 1));
        frameIndex = Mathf.Clamp(frameIndex, 0, curtainSprites.Length - 1);
        Sprite frame = curtainSprites[frameIndex];
        if (frame != null)
        {
            curtainImage.sprite = frame;
            curtainImage.preserveAspect = true;
            curtainImage.color = Color.white;
        }
    }

    private void TryComplete()
    {
        if (Controller == null || Controller.State != PuzzleState.InProgress || openProgress < completeThreshold)
        {
            return;
        }

        SetOpenProgress(1f);
        CompletePuzzle();

        if (IsPuzzleCompleted && Controller.IsPuzzleOpen)
        {
            Controller.ClosePuzzle();
        }

        UpdateCurtainRaycastTarget();
    }

    private void OnDestroy()
    {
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
