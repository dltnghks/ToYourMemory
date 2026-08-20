using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(RectTransform))]
public sealed class RepairCutTarget : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    [Header("Cutting")]
    [SerializeField] private ItemDefinition acceptedTool;
    [SerializeField] private Sprite cutGuideSprite;
    [SerializeField] private Sprite finalSprite;
    [Tooltip("Order: Striped, Dot, Check.")]
    [SerializeField] private Sprite[] completedSprites;
    [SerializeField] private Vector2[] requiredPath;
    [SerializeField] private float segmentTolerance = 0.06f;
    [SerializeField] private Color cutLineColor = new Color(0.2f, 0.55f, 1f, 1f);
    [SerializeField] private float cutLineWidth = 5f;

    private Image garmentImage;
    private Image guideImage;
    private RepairCutPathGraphic[] requiredSegments;
    private RepairCutPathGraphic[] cutSegments;
    private RepairPuzzlePopup popup;
    private bool[] completedSegments;
    private int activeSegmentIndex = -1;
    private float activeSegmentProgress;
    private bool activeSegmentReversed;
    private bool isDragging;
    private bool isComplete;
    private Sprite initialSprite;

    public bool IsComplete => isComplete;
    public bool HasPlacedFabric => FindPlacedFabric() != null;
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
            Vector3 point = ToWorldPoint(rectTransform, requiredPath[i]);
            Gizmos.DrawWireSphere(point, 8f);
            if (i > 0)
            {
                Vector3 previousPoint = ToWorldPoint(rectTransform, requiredPath[i - 1]);
                DrawToleranceGizmo(previousPoint, point, rectTransform);
            }
        }

        if (Vector2.Distance(requiredPath[0], requiredPath[requiredPath.Length - 1]) > 0.0001f)
        {
            DrawToleranceGizmo(
                ToWorldPoint(rectTransform, requiredPath[requiredPath.Length - 1]),
                ToWorldPoint(rectTransform, requiredPath[0]),
                rectTransform);
        }
    }

    private void Awake()
    {
        popup = GetComponentInParent<RepairPuzzlePopup>();
        Transform garmentTransform = transform.Find("GarmentImage");
        garmentImage = garmentTransform != null
            ? garmentTransform.GetComponent<Image>()
            : GetComponent<Image>();
        initialSprite = garmentImage != null ? garmentImage.sprite : null;
        BuildVisuals();
        ResetCut();
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        popup = popup != null ? popup : GetComponentInParent<RepairPuzzlePopup>();
        if (popup == null || !popup.TryBeginCut(this, eventData))
        {
            return;
        }

        isDragging = true;
        activeSegmentIndex = FindNearestUncompletedSegment(eventData);
        if (activeSegmentIndex < 0)
        {
            return;
        }

        activeSegmentReversed = GetSegmentProjection(eventData, activeSegmentIndex) > 0.5f;
        activeSegmentProgress = 0f;
        AddPoint(eventData);
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (isDragging)
        {
            AddPoint(eventData);
        }
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (!isDragging)
        {
            return;
        }

        isDragging = false;
        popup?.EndCut(this);
    }

    internal bool CanStartCut(ItemDefinition selectedItem)
    {
        return HasPlacedFabric && !isComplete && requiredPath != null && requiredPath.Length > 1 &&
            (acceptedTool == null || selectedItem == acceptedTool);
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

    internal void CompleteCut()
    {
        if (isComplete)
        {
            return;
        }

        isDragging = false;
        isComplete = true;
        HideCutVisuals();
        Sprite completedSprite = GetCompletedSprite();
        if (garmentImage != null && completedSprite != null)
        {
            garmentImage.sprite = completedSprite;
        }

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
        isComplete = true;
        HideCutVisuals();
        Sprite completedSprite = GetCompletedSprite();
        if (garmentImage != null && completedSprite != null)
        {
            garmentImage.sprite = completedSprite;
        }

        PlacementPuzzlePiece placedFabric = FindPlacedFabric();
        if (placedFabric != null)
        {
            placedFabric.gameObject.SetActive(false);
        }
    }

    internal void ResetCut()
    {
        isDragging = false;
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
            StretchPlacedFabric();
            guideImage?.transform.SetAsLastSibling();
            SetSegmentVisualOrder();
        }

        if (guideImage != null)
        {
            guideImage.gameObject.SetActive(visible && cutGuideSprite != null && !isComplete);
        }

        UpdateSegmentVisuals(visible && !isComplete);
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
        if (eventData == null || !RectTransformUtility.ScreenPointToLocalPointInRectangle(
                transform as RectTransform, eventData.position, eventData.pressEventCamera, out Vector2 localPoint))
        {
            return;
        }

        Rect rect = ((RectTransform)transform).rect;
        Vector2 normalizedPoint = new Vector2(
            Mathf.InverseLerp(rect.xMin, rect.xMax, localPoint.x),
            Mathf.InverseLerp(rect.yMin, rect.yMax, localPoint.y));
        AdvanceAlongPath(normalizedPoint);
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
        if (Vector2.Distance(currentPoint, closestPoint) > segmentTolerance || projection < activeSegmentProgress)
        {
            return;
        }

        activeSegmentProgress = projection;
        if (activeSegmentProgress >= 0.98f)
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
        if (requiredSegments != null && completedSegment < requiredSegments.Length)
        {
            requiredSegments[completedSegment].gameObject.SetActive(false);
            cutSegments[completedSegment].gameObject.SetActive(true);
        }

        if (activeSegmentIndex >= 0)
        {
            activeSegmentReversed = GetProjection(currentPoint, activeSegmentIndex) > 0.5f;
        }
    }

    private void BuildVisuals()
    {
        RectTransform parent = transform as RectTransform;
        if (parent == null)
        {
            return;
        }

        GameObject guideObject = new GameObject("CutGuide", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        guideObject.transform.SetParent(parent, false);
        guideImage = guideObject.GetComponent<Image>();
        guideImage.sprite = cutGuideSprite;
        guideImage.color = new Color(1f, 1f, 1f, 0.45f);
        guideImage.preserveAspect = true;
        guideImage.raycastTarget = false;
        StretchToParent(guideObject.GetComponent<RectTransform>());

        int segmentCount = GetSegmentCount();
        requiredSegments = new RepairCutPathGraphic[segmentCount];
        cutSegments = new RepairCutPathGraphic[segmentCount];
        completedSegments = new bool[segmentCount];
        for (int i = 0; i < segmentCount; i++)
        {
            requiredSegments[i] = CreateSegmentGraphic(parent, $"RequiredSegment_{i + 1:00}", new Color(1f, 0.35f, 0.05f, 1f), false);
            GetSegmentPoints(i, out Vector2 start, out Vector2 end);
            requiredSegments[i].SetPoints(new[] { start, end });
            cutSegments[i] = CreateSegmentGraphic(parent, $"CutSegment_{i + 1:00}", cutLineColor, true);
            cutSegments[i].SetPoints(new[] { start, end });
        }
    }

    private RepairCutPathGraphic CreateSegmentGraphic(Transform parent, string objectName, Color graphicColor, bool dashed)
    {
        GameObject segmentObject = new GameObject(objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(RepairCutPathGraphic));
        segmentObject.transform.SetParent(parent, false);
        StretchToParent(segmentObject.GetComponent<RectTransform>());
        RepairCutPathGraphic graphic = segmentObject.GetComponent<RepairCutPathGraphic>();
        graphic.color = graphicColor;
        graphic.SetLineWidth(cutLineWidth);
        graphic.SetDashed(dashed, 12f, 8f);
        graphic.raycastTarget = false;
        return graphic;
    }

    private void UpdateSegmentVisuals(bool visible)
    {
        if (requiredSegments == null || cutSegments == null)
        {
            return;
        }

        for (int i = 0; i < requiredSegments.Length; i++)
        {
            bool completed = completedSegments != null && completedSegments[i];
            requiredSegments[i].gameObject.SetActive(visible && !completed);
            cutSegments[i].gameObject.SetActive(visible && completed);
        }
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
        if (eventData == null || requiredPath == null || completedSegments == null ||
            !RectTransformUtility.ScreenPointToLocalPointInRectangle(
                transform as RectTransform, eventData.position, eventData.pressEventCamera, out Vector2 localPoint))
        {
            return -1;
        }

        Rect rect = ((RectTransform)transform).rect;
        Vector2 normalizedPoint = new Vector2(
            Mathf.InverseLerp(rect.xMin, rect.xMax, localPoint.x),
            Mathf.InverseLerp(rect.yMin, rect.yMax, localPoint.y));
        return FindNearestUncompletedSegment(normalizedPoint);
    }

    private int FindNearestUncompletedSegment(Vector2 normalizedPoint)
    {
        int nearestSegment = -1;
        float nearestDistance = segmentTolerance;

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
        if (eventData == null || !RectTransformUtility.ScreenPointToLocalPointInRectangle(
                transform as RectTransform, eventData.position, eventData.pressEventCamera, out Vector2 localPoint))
        {
            return 0f;
        }

        Rect rect = ((RectTransform)transform).rect;
        Vector2 normalizedPoint = new Vector2(
            Mathf.InverseLerp(rect.xMin, rect.xMax, localPoint.x),
            Mathf.InverseLerp(rect.yMin, rect.yMax, localPoint.y));
        GetSegmentPoints(segmentIndex, out Vector2 start, out Vector2 end);
        Vector2 segment = end - start;
        float lengthSquared = segment.sqrMagnitude;
        return lengthSquared > 0.0001f
            ? Mathf.Clamp01(Vector2.Dot(normalizedPoint - start, segment) / lengthSquared)
            : 0f;
    }

    private void SetSegmentVisualOrder()
    {
        if (requiredSegments == null || cutSegments == null)
        {
            return;
        }

        for (int i = 0; i < requiredSegments.Length; i++)
        {
            requiredSegments[i].transform.SetAsLastSibling();
            cutSegments[i].transform.SetAsLastSibling();
        }
    }

    private void HideCutVisuals()
    {
        guideImage?.gameObject.SetActive(false);
        UpdateSegmentVisuals(false);
    }

    internal void StretchPlacedFabric()
    {
        PlacementPuzzlePiece placedFabric = GetComponentInChildren<PlacementPuzzlePiece>(true);
        if (placedFabric == null || placedFabric.transform.parent != transform)
        {
            return;
        }

        RectTransform fabricRect = placedFabric.RectTransform;
        fabricRect.anchorMin = Vector2.zero;
        fabricRect.anchorMax = Vector2.one;
        fabricRect.offsetMin = Vector2.zero;
        fabricRect.offsetMax = Vector2.zero;
        fabricRect.anchoredPosition = Vector2.zero;
        fabricRect.localRotation = Quaternion.identity;
        fabricRect.localScale = Vector3.one;
    }

    private static Vector3 ToWorldPoint(RectTransform rectTransform, Vector2 normalizedPoint)
    {
        Rect rect = rectTransform.rect;
        Vector2 localPoint = new Vector2(
            Mathf.Lerp(rect.xMin, rect.xMax, normalizedPoint.x),
            Mathf.Lerp(rect.yMin, rect.yMax, normalizedPoint.y));
        return rectTransform.TransformPoint(localPoint);
    }

    private void DrawToleranceGizmo(Vector3 start, Vector3 end, RectTransform rectTransform)
    {
        Gizmos.DrawLine(start, end);
        Vector3 direction = end - start;
        if (direction.sqrMagnitude < 0.0001f)
        {
            return;
        }

        float worldTolerance = segmentTolerance * Mathf.Min(rectTransform.rect.width, rectTransform.rect.height) *
            Mathf.Abs(rectTransform.lossyScale.x);
        Vector3 normal = new Vector3(-direction.y, direction.x, 0f).normalized * worldTolerance;
        Gizmos.color = new Color(1f, 0.8f, 0.1f, 0.55f);
        Gizmos.DrawLine(start + normal, end + normal);
        Gizmos.DrawLine(start - normal, end - normal);
        Gizmos.DrawWireSphere(start, worldTolerance);
        Gizmos.DrawWireSphere(end, worldTolerance);
        Gizmos.color = new Color(1f, 0.65f, 0.1f, 1f);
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
