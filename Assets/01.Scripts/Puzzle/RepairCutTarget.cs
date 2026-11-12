using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Serialization;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(RectTransform))]
public sealed class RepairCutTarget : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    [Header("Progress")]
    [SerializeField] private string progressId;

    [Header("Cutting")]
    [SerializeField] private ItemDefinition acceptedTool;
    [SerializeField] private Sprite finalSprite;
    [Tooltip("Order: Striped, Dot, Check.")]
    [SerializeField] private Sprite[] completedSprites;
    [SerializeField] private Image fabricImage;
    [SerializeField] private Image guideImage;
    [SerializeField] private Vector2[] requiredPath;
    [SerializeField] private float segmentTolerance = 0.06f;
    [SerializeField] private float startToleranceMultiplier = 1.6f;
    [FormerlySerializedAs("sewingLineWidth")]
    [SerializeField] private float guideMaskLineWidth = 16f;

    [Header("Mouse Path")]
    [SerializeField] private Color mousePathColor = new Color(0.2f, 0.55f, 1f, 1f);
    [SerializeField] private float mousePathLineWidth = 5f;
    [SerializeField] private float mousePathDashSize = 12f;
    [SerializeField] private float mousePathDashGap = 8f;
    [SerializeField] private float mousePathMinPointDistance = 0.005f;
    [SerializeField] private int mousePathSmoothingIterations = 2;

    private Image garmentImage;
    private GameObject guideMaskObject;
    private RepairCutProgressMaskGraphic guideMaskGraphic;
    private GameObject mousePathObject;
    private RepairCutPathGraphic mousePathGraphic;
    private RepairPuzzlePopup popup;
    private readonly List<Vector2> mousePathPoints = new List<Vector2>();
    private bool[] completedSegments;
    private int activeSegmentIndex = -1;
    private float activeSegmentProgress;
    private bool activeSegmentReversed;
    private bool isDragging;
    private bool isAcquiringPath;
    private bool isComplete;
    private Sprite initialSprite;
    private float nextCutSoundTime;

    public string ProgressId => string.IsNullOrWhiteSpace(progressId) ? name : progressId;
    public bool IsComplete => isComplete;
    internal bool IsDragging => isDragging;
    public bool HasPlacedFabric => FindPlacedFabric() != null;
    public FabricType AppliedFabricType => FindPlacedFabric()?.FabricType ?? FabricType.None;
    public event Action<RepairCutTarget> CutCompleted;

    private void OnDrawGizmos()
    {
        if (requiredPath == null || requiredPath.Length < 2 || !(transform is RectTransform rectTransform))
        {
            return;
        }

        Gizmos.color = new Color(1f, 0.65f, 0.1f, 1f);
        for (int i = 0; i < requiredPath.Length; i++)
        {
            DrawToleranceEllipse(rectTransform, requiredPath[i]);
            if (i > 0)
            {
                DrawToleranceGizmo(rectTransform, requiredPath[i - 1], requiredPath[i]);
            }
        }

        if (Vector2.Distance(requiredPath[0], requiredPath[requiredPath.Length - 1]) > 0.0001f)
        {
            DrawToleranceGizmo(
                rectTransform,
                requiredPath[requiredPath.Length - 1],
                requiredPath[0]);
        }
    }

    private void Awake()
    {
        popup = GetComponentInParent<RepairPuzzlePopup>();
        Transform garmentTransform = transform.Find("GarmentImage");
        garmentImage = garmentTransform != null
            ? garmentTransform.GetComponent<Image>()
            : GetComponent<Image>();
        Transform fabricTransform = transform.Find("FabricImage");
        fabricImage = fabricImage != null
            ? fabricImage
            : fabricTransform != null ? fabricTransform.GetComponent<Image>() : null;
        initialSprite = garmentImage != null ? garmentImage.sprite : null;
        HidePlacedFabric();
        BuildVisuals();
        ResetCut();
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        popup = popup != null ? popup : GetComponentInParent<RepairPuzzlePopup>();
        if (popup == null)
        {
            GameDebugger.LogWarning(
                "[RepairCutTarget] Cut start rejected. reason=RepairPuzzlePopup not found.",
                this);
            return;
        }

        popup.BeginCutInput(eventData, this);
    }

    public void OnDrag(PointerEventData eventData)
    {
        popup?.DragCutInput(eventData, this);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        popup?.EndCutInput(eventData);
    }

    private void OnDisable()
    {
        CancelCutInput();
    }

    internal bool TryStartCut(PointerEventData eventData)
    {
        if (eventData == null || eventData.button != PointerEventData.InputButton.Left || isComplete || isDragging ||
            completedSegments == null || !TryGetNormalizedPoint(eventData, out Vector2 point) ||
            FindNearestUncompletedSegment(point, Mathf.Max(0f, segmentTolerance * startToleranceMultiplier)) < 0 ||
            popup == null || !popup.TryBeginCut(this, eventData))
        {
            return false;
        }

        isDragging = true;
        isAcquiringPath = true;
        ClearMousePath();
        nextCutSoundTime = 0f;
        AddPoint(eventData);
        return true;
    }

    internal void ContinueCut(PointerEventData eventData)
    {
        if (isDragging)
        {
            AddPoint(eventData);
        }
    }

    internal void ReleaseCut()
    {
        if (!isDragging)
        {
            return;
        }

        isDragging = false;
        if (isAcquiringPath)
        {
            isAcquiringPath = false;
            return;
        }

        popup?.EndCut(this);
    }

    internal void CancelCutInput()
    {
        if (!isDragging)
        {
            return;
        }

        ResetCut();
        SetCuttingVisuals(HasPlacedFabric && !IsComplete);
    }

    internal bool CanUseCutTool(ItemDefinition item)
    {
        return item != null && (acceptedTool == null || acceptedTool == item) &&
            GameServices.Inventory != null && GameServices.Inventory.HasItem(item);
    }

    internal bool CanStartCut(ItemDefinition selectedItem)
    {
        if (!HasPlacedFabric)
        {
            GameDebugger.LogWarning(
                "[RepairCutTarget] Cut start rejected. reason=no placed fabric.",
                this);
            return false;
        }

        if (isComplete)
        {
            GameDebugger.LogWarning(
                "[RepairCutTarget] Cut start rejected. reason=target is already complete.",
                this);
            return false;
        }

        if (requiredPath == null || requiredPath.Length <= 1)
        {
            GameDebugger.LogWarning(
                "[RepairCutTarget] Cut start rejected. reason=required path is missing or invalid.",
                this);
            return false;
        }

        if (acceptedTool != null && selectedItem != acceptedTool)
        {
            string selectedToolName = selectedItem != null ? selectedItem.name : "none";
            GameDebugger.LogWarning(
                $"[RepairCutTarget] Cut start rejected. reason=wrong tool, selected={selectedToolName}, accepted={acceptedTool.name}.",
                this);
            return false;
        }

        return true;
    }

    internal bool TryCompletePath()
    {
        if (isComplete || completedSegments == null)
        {
            return false;
        }

        for (int i = 0; i < completedSegments.Length; i++)
        {
            if (!completedSegments[i])
            {
                return false;
            }
        }

        return true;
    }

    internal string GetCutProgressDebugInfo()
    {
        int segmentCount = GetSegmentCount();
        if (segmentCount == 0 || completedSegments == null)
        {
            return "progress=unavailable";
        }

        int completedSegmentCount = 0;
        List<string> uncompletedSegments = new List<string>();
        for (int i = 0; i < completedSegments.Length; i++)
        {
            if (completedSegments[i])
            {
                completedSegmentCount++;
                continue;
            }

            int endPointIndex = i + 1 < requiredPath.Length ? i + 1 : 0;
            uncompletedSegments.Add($"P{i + 1}->P{endPointIndex + 1}");
        }

        string activeSegment = "none";
        if (activeSegmentIndex >= 0 && activeSegmentIndex < segmentCount)
        {
            int endPointIndex = activeSegmentIndex + 1 < requiredPath.Length ? activeSegmentIndex + 1 : 0;
            activeSegment = $"P{activeSegmentIndex + 1}->P{endPointIndex + 1}";
        }

        return $"progress={completedSegmentCount}/{segmentCount}, active={activeSegment}, " +
            $"activeProgress={activeSegmentProgress:0.000}, uncompleted=[{string.Join(", ", uncompletedSegments)}]";
    }

    internal void CompleteCut()
    {
        if (isComplete)
        {
            return;
        }

        isDragging = false;
        isAcquiringPath = false;
        isComplete = true;
        HideCutVisuals();
        Sprite completedSprite = GetCompletedSprite();
        if (garmentImage != null && completedSprite != null)
        {
            garmentImage.sprite = completedSprite;
        }

        HidePlacedFabric();
        PlacementPuzzlePiece placedFabric = FindPlacedFabric();
        if (placedFabric != null)
        {
            placedFabric.gameObject.SetActive(false);
        }

        CutCompleted?.Invoke(this);
    }

    internal void ShowCompleted()
    {
        isDragging = false;
        isAcquiringPath = false;
        isComplete = true;
        HideCutVisuals();
        Sprite completedSprite = GetCompletedSprite();
        if (garmentImage != null && completedSprite != null)
        {
            garmentImage.sprite = completedSprite;
        }

        HidePlacedFabric();
        PlacementPuzzlePiece placedFabric = FindPlacedFabric();
        if (placedFabric != null)
        {
            placedFabric.gameObject.SetActive(false);
        }
    }

    internal void ResetCut()
    {
        isDragging = false;
        isAcquiringPath = false;
        isComplete = false;
        activeSegmentIndex = -1;
        activeSegmentProgress = 0f;
        activeSegmentReversed = false;
        if (completedSegments != null)
        {
            for (int i = 0; i < completedSegments.Length; i++)
            {
                completedSegments[i] = false;
            }
        }

        ClearMousePath();

        if (garmentImage != null)
        {
            garmentImage.sprite = initialSprite;
        }

        SetCuttingVisuals(false);
    }

    internal void SetCuttingVisuals(bool visible)
    {
        if (garmentImage != null)
        {
            garmentImage.raycastTarget = visible && !isComplete;
        }

        if (visible)
        {
            guideMaskObject?.transform.SetAsLastSibling();
            mousePathObject?.transform.SetAsLastSibling();
        }

        if (guideImage != null)
        {
            guideImage.gameObject.SetActive(visible && guideImage.sprite != null && !isComplete);
        }

        if (guideMaskObject != null)
        {
            guideMaskObject.SetActive(visible && guideImage != null && guideImage.sprite != null && !isComplete);
        }

        if (mousePathObject != null)
        {
            mousePathObject.SetActive(visible && !isComplete && mousePathPoints.Count > 1);
        }

        RefreshGuideMask();
    }

    internal void ShowPlacedFabric(PlacementPuzzlePiece placedFabric)
    {
        if (fabricImage == null || placedFabric == null)
        {
            return;
        }

        Image placedFabricImage = placedFabric.GetComponent<Image>();
        if (placedFabricImage == null || placedFabricImage.sprite == null)
        {
            HidePlacedFabric();
            return;
        }

        fabricImage.sprite = placedFabricImage.sprite;
        fabricImage.raycastTarget = false;
        fabricImage.gameObject.SetActive(true);
    }

    internal void HidePlacedFabric()
    {
        if (fabricImage == null)
        {
            return;
        }

        fabricImage.gameObject.SetActive(false);
        fabricImage.sprite = null;
    }

    private Sprite GetCompletedSprite()
    {
        PlacementPuzzlePiece placedFabric = FindPlacedFabric();
        if (placedFabric == null || completedSprites == null)
        {
            return finalSprite;
        }

        int fabricTypeIndex = GetFabricTypeIndex(placedFabric.FabricType);
        if (fabricTypeIndex >= 0 && fabricTypeIndex < completedSprites.Length &&
            completedSprites[fabricTypeIndex] != null)
        {
            return completedSprites[fabricTypeIndex];
        }

        return finalSprite;
    }

    private static int GetFabricTypeIndex(FabricType fabricType)
    {
        switch (fabricType)
        {
            case FabricType.Striped:
                return 0;
            case FabricType.Dot:
                return 1;
            case FabricType.Check:
                return 2;
            default:
                return -1;
        }
    }

    private PlacementPuzzlePiece FindPlacedFabric()
    {
        PlacementPuzzlePiece placedFabric = GetComponentInChildren<PlacementPuzzlePiece>(true);
        return placedFabric != null && placedFabric.CurrentSlot != null ? placedFabric : null;
    }

    private void AddPoint(PointerEventData eventData)
    {
        if (!TryGetNormalizedPoint(eventData, out Vector2 normalizedPoint))
        {
            if (!isAcquiringPath)
            {
                FailCut("pointer left the cut target bounds");
            }
            return;
        }

        if (isAcquiringPath)
        {
            int nearestSegment = FindNearestUncompletedSegment(normalizedPoint);
            if (nearestSegment < 0)
            {
                return;
            }

            isAcquiringPath = false;
            activeSegmentIndex = nearestSegment;
            activeSegmentReversed = GetProjection(normalizedPoint, activeSegmentIndex) > 0.5f;
            activeSegmentProgress = 0f;
        }

        AddMousePathPoint(normalizedPoint);
        AdvanceAlongPath(normalizedPoint);
    }

    private void AddMousePathPoint(Vector2 normalizedPoint)
    {
        if (mousePathPoints.Count > 0)
        {
            Vector2 previousPoint = mousePathPoints[mousePathPoints.Count - 1];
            float minimumDistance = Mathf.Max(0f, mousePathMinPointDistance);
            if ((normalizedPoint - previousPoint).sqrMagnitude < minimumDistance * minimumDistance)
            {
                return;
            }
        }

        mousePathPoints.Add(normalizedPoint);
        mousePathGraphic?.SetPoints(mousePathPoints);
        if (mousePathObject != null)
        {
            mousePathObject.SetActive(!isComplete && mousePathPoints.Count > 1);
        }
    }

    private void AdvanceAlongPath(Vector2 currentPoint)
    {
        int segmentCount = GetSegmentCount();
        if (segmentCount == 0 || activeSegmentIndex < 0 || activeSegmentIndex >= segmentCount ||
            completedSegments[activeSegmentIndex])
        {
            return;
        }

        GetSegmentPoints(activeSegmentIndex, out Vector2 start, out Vector2 end);
        Vector2 segment = end - start;
        float lengthSquared = segment.sqrMagnitude;
        float geometricProjection = lengthSquared > 0.0001f
            ? Mathf.Clamp01(Vector2.Dot(currentPoint - start, segment) / lengthSquared)
            : 1f;
        Vector2 closestPoint = Vector2.Lerp(start, end, geometricProjection);
        float projection = geometricProjection;
        if (activeSegmentReversed)
        {
            projection = 1f - projection;
        }
        if (Vector2.Distance(currentPoint, closestPoint) > segmentTolerance)
        {
            float distance = Vector2.Distance(currentPoint, closestPoint);
            FailCut(
                $"path deviation, segment={activeSegmentIndex}, distance={distance:0.000}, tolerance={segmentTolerance:0.000}");
            return;
        }

        if (projection < activeSegmentProgress)
        {
            return;
        }

        float progressDelta = projection - activeSegmentProgress;
        activeSegmentProgress = projection;
        if (progressDelta > 0.001f && Time.unscaledTime >= nextCutSoundTime)
        {
            GameServices.Audio?.Play(SoundId.FabricCut);
            nextCutSoundTime = Time.unscaledTime + 0.15f;
        }
        RefreshGuideMask();
        if (activeSegmentProgress >= 0.90f)
        {
            CompleteCurrentSegmentVisual(currentPoint);
        }
    }

    private void CompleteCurrentSegmentVisual(Vector2 currentPoint)
    {
        int completedSegment = activeSegmentIndex;
        completedSegments[completedSegment] = true;
        activeSegmentIndex = FindNearestUncompletedSegment(currentPoint);
        activeSegmentProgress = 0f;

        if (activeSegmentIndex >= 0)
        {
            activeSegmentReversed = GetProjection(currentPoint, activeSegmentIndex) > 0.5f;
        }
        else
        {
            isDragging = false;
            popup?.EndCut(this);
            return;
        }

        RefreshGuideMask();
    }

    private void BuildVisuals()
    {
        RectTransform parent = transform as RectTransform;
        if (parent == null)
        {
            return;
        }

        CreateGuideVisuals(parent);
        CreateMousePathVisual(parent);
        completedSegments = new bool[GetSegmentCount()];
    }

    private void CreateGuideVisuals(RectTransform parent)
    {
        if (guideImage == null)
        {
            Transform guideTransform = transform.Find("Guideline");
            guideImage = guideTransform != null ? guideTransform.GetComponent<Image>() : null;
        }

        if (guideImage == null)
        {
            return;
        }

        guideImage.color = Color.white;
        guideImage.preserveAspect = true;
        guideImage.raycastTarget = false;

        guideMaskObject = new GameObject(
            "GuideMask",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(RepairCutProgressMaskGraphic),
            typeof(Mask));
        guideMaskObject.transform.SetParent(parent, false);
        StretchToParent(guideMaskObject.GetComponent<RectTransform>());

        guideMaskGraphic = guideMaskObject.GetComponent<RepairCutProgressMaskGraphic>();
        guideMaskGraphic.color = Color.white;
        guideMaskGraphic.raycastTarget = false;
        guideMaskGraphic.SetLineWidth(guideMaskLineWidth);

        Mask mask = guideMaskObject.GetComponent<Mask>();
        mask.showMaskGraphic = false;

        guideImage.transform.SetParent(guideMaskObject.transform, false);
        StretchToParent(guideImage.rectTransform);
        guideMaskObject.SetActive(false);
    }

    private void CreateMousePathVisual(RectTransform parent)
    {
        mousePathObject = new GameObject(
            "MousePath",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(RepairCutPathGraphic));
        mousePathObject.transform.SetParent(parent, false);
        StretchToParent(mousePathObject.GetComponent<RectTransform>());

        mousePathGraphic = mousePathObject.GetComponent<RepairCutPathGraphic>();
        mousePathGraphic.color = mousePathColor;
        mousePathGraphic.raycastTarget = false;
        mousePathGraphic.SetLineWidth(mousePathLineWidth);
        mousePathGraphic.SetDashed(true, mousePathDashSize, mousePathDashGap);
        mousePathGraphic.SetSmoothing(mousePathSmoothingIterations);
        mousePathObject.SetActive(false);
    }

    private int GetSegmentCount()
    {
        if (requiredPath == null || requiredPath.Length < 2)
        {
            return 0;
        }

        bool explicitlyClosed = Vector2.Distance(requiredPath[0], requiredPath[requiredPath.Length - 1]) <= 0.0001f;
        return requiredPath.Length - 1 + (explicitlyClosed ? 0 : 1);
    }

    private void GetSegmentPoints(int segmentIndex, out Vector2 start, out Vector2 end)
    {
        start = requiredPath[segmentIndex];
        int endIndex = segmentIndex + 1 < requiredPath.Length ? segmentIndex + 1 : 0;
        end = requiredPath[endIndex];
    }

    private int FindNearestUncompletedSegment(PointerEventData eventData)
    {
        if (requiredPath == null || completedSegments == null ||
            !TryGetNormalizedPoint(eventData, out Vector2 normalizedPoint))
        {
            return -1;
        }

        return FindNearestUncompletedSegment(normalizedPoint);
    }

    private int FindNearestUncompletedSegment(Vector2 normalizedPoint, float? tolerance = null)
    {
        int nearestSegment = -1;
        float nearestDistance = tolerance ?? segmentTolerance;

        for (int i = 0; i < completedSegments.Length; i++)
        {
            if (completedSegments[i])
            {
                continue;
            }

            float projection = GetProjection(normalizedPoint, i);
            GetSegmentPoints(i, out Vector2 start, out Vector2 end);
            float distance = Vector2.Distance(normalizedPoint, Vector2.Lerp(start, end, projection));
            if (distance <= nearestDistance)
            {
                nearestDistance = distance;
                nearestSegment = i;
            }
        }

        return nearestSegment;
    }

    private float GetProjection(Vector2 normalizedPoint, int segmentIndex)
    {
        GetSegmentPoints(segmentIndex, out Vector2 start, out Vector2 end);
        Vector2 segment = end - start;
        float lengthSquared = segment.sqrMagnitude;
        return lengthSquared > 0.0001f
            ? Mathf.Clamp01(Vector2.Dot(normalizedPoint - start, segment) / lengthSquared)
            : 1f;
    }

    private float GetSegmentProjection(PointerEventData eventData, int segmentIndex)
    {
        if (!TryGetNormalizedPoint(eventData, out Vector2 normalizedPoint))
        {
            return 0f;
        }

        GetSegmentPoints(segmentIndex, out Vector2 start, out Vector2 end);
        Vector2 segment = end - start;
        float lengthSquared = segment.sqrMagnitude;
        return lengthSquared > 0.0001f
            ? Mathf.Clamp01(Vector2.Dot(normalizedPoint - start, segment) / lengthSquared)
            : 0f;
    }

    private bool TryGetNormalizedPoint(PointerEventData eventData, out Vector2 normalizedPoint)
    {
        normalizedPoint = default;
        RectTransform targetRect = transform as RectTransform;
        if (eventData == null || targetRect == null ||
            !RectTransformUtility.ScreenPointToLocalPointInRectangle(
                targetRect, eventData.position, eventData.pressEventCamera, out Vector2 localPoint))
        {
            return false;
        }

        Rect rect = targetRect.rect;
        if (!rect.Contains(localPoint))
        {
            return false;
        }

        normalizedPoint = new Vector2(
            Mathf.InverseLerp(rect.xMin, rect.xMax, localPoint.x),
            Mathf.InverseLerp(rect.yMin, rect.yMax, localPoint.y));
        return true;
    }

    private void ClearMousePath()
    {
        mousePathPoints.Clear();
        mousePathGraphic?.SetPoints(mousePathPoints);
        mousePathObject?.SetActive(false);
    }

    private void FailCut(string reason)
    {
        isDragging = false;
        isAcquiringPath = false;
        if (popup != null)
        {
            popup.FailCut(this, reason);
            return;
        }

        GameDebugger.LogWarning(
            $"[RepairCutTarget] Cut failed. reason={reason}, {GetCutProgressDebugInfo()}.",
            this);
        ResetCut();
    }

    private void RefreshGuideMask()
    {
        if (guideMaskGraphic == null)
        {
            return;
        }

        guideMaskGraphic.SetRemaining(
            requiredPath,
            completedSegments,
            activeSegmentIndex,
            activeSegmentProgress,
            activeSegmentReversed);
    }

    private void HideCutVisuals()
    {
        guideImage?.gameObject.SetActive(false);
        guideMaskObject?.SetActive(false);
        guideMaskGraphic?.Clear();
        ClearMousePath();
    }

    private static Vector3 ToWorldPoint(RectTransform rectTransform, Vector2 normalizedPoint)
    {
        Rect rect = rectTransform.rect;
        Vector2 localPoint = new Vector2(
            Mathf.Lerp(rect.xMin, rect.xMax, normalizedPoint.x),
            Mathf.Lerp(rect.yMin, rect.yMax, normalizedPoint.y));
        return rectTransform.TransformPoint(localPoint);
    }

    private void DrawToleranceGizmo(RectTransform rectTransform, Vector2 start, Vector2 end)
    {
        Vector2 direction = end - start;
        if (direction.sqrMagnitude < 0.0001f)
        {
            return;
        }

        Vector2 normalizedDirection = direction.normalized;
        Vector2 normalizedNormal = new Vector2(-normalizedDirection.y, normalizedDirection.x) * segmentTolerance;
        Gizmos.color = new Color(1f, 0.65f, 0.1f, 0.35f);
        Gizmos.DrawLine(ToWorldPoint(rectTransform, start), ToWorldPoint(rectTransform, end));
        Gizmos.color = new Color(1f, 0.8f, 0.1f, 0.55f);
        Gizmos.DrawLine(
            ToWorldPoint(rectTransform, start + normalizedNormal),
            ToWorldPoint(rectTransform, end + normalizedNormal));
        Gizmos.DrawLine(
            ToWorldPoint(rectTransform, start - normalizedNormal),
            ToWorldPoint(rectTransform, end - normalizedNormal));
        Gizmos.color = new Color(1f, 0.65f, 0.1f, 1f);
    }

    private void DrawToleranceEllipse(RectTransform rectTransform, Vector2 center)
    {
        const int pointCount = 24;
        Vector2 previousPoint = center + new Vector2(segmentTolerance, 0f);
        for (int i = 1; i <= pointCount; i++)
        {
            float angle = i / (float)pointCount * Mathf.PI * 2f;
            Vector2 nextPoint = center + new Vector2(
                Mathf.Cos(angle) * segmentTolerance,
                Mathf.Sin(angle) * segmentTolerance);
            Gizmos.DrawLine(
                ToWorldPoint(rectTransform, previousPoint),
                ToWorldPoint(rectTransform, nextPoint));
            previousPoint = nextPoint;
        }
    }

    private static void StretchToParent(RectTransform rectTransform)
    {
        rectTransform.anchorMin = Vector2.zero;
        rectTransform.anchorMax = Vector2.one;
        rectTransform.offsetMin = Vector2.zero;
        rectTransform.offsetMax = Vector2.zero;
        rectTransform.localScale = Vector3.one;
    }
}
