using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class RepairCutProgressMaskGraphic : MaskableGraphic
{
    private struct PathSegment
    {
        public Vector2 start;
        public Vector2 end;

        public PathSegment(Vector2 start, Vector2 end)
        {
            this.start = start;
            this.end = end;
        }
    }

    [SerializeField] private float lineWidth = 16f;

    private readonly List<PathSegment> segments = new List<PathSegment>();

    public void SetLineWidth(float width)
    {
        lineWidth = Mathf.Max(0.5f, width);
        SetAllDirty();
    }

    public void SetProgress(
        IReadOnlyList<Vector2> requiredPath,
        bool[] completedSegments,
        int activeSegmentIndex,
        float activeSegmentProgress,
        bool activeSegmentReversed)
    {
        segments.Clear();
        if (requiredPath == null || requiredPath.Count < 2)
        {
            SetAllDirty();
            return;
        }

        int segmentCount = GetSegmentCount(requiredPath);
        for (int i = 0; i < segmentCount; i++)
        {
            GetSegmentPoints(requiredPath, i, out Vector2 start, out Vector2 end);
            if (completedSegments != null && i < completedSegments.Length && completedSegments[i])
            {
                AddSegment(start, end);
                continue;
            }

            if (i != activeSegmentIndex)
            {
                continue;
            }

            float progress = Mathf.Clamp01(activeSegmentProgress);
            Vector2 progressPoint = activeSegmentReversed
                ? Vector2.Lerp(end, start, progress)
                : Vector2.Lerp(start, end, progress);
            AddSegment(activeSegmentReversed ? end : start, progressPoint);
        }

        SetAllDirty();
    }

    public void ClearProgress()
    {
        segments.Clear();
        SetAllDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vertexHelper)
    {
        vertexHelper.Clear();
        if (segments.Count == 0 || rectTransform.rect.width <= 0f || rectTransform.rect.height <= 0f)
        {
            return;
        }

        float halfWidth = Mathf.Max(0.5f, lineWidth) * 0.5f;
        for (int i = 0; i < segments.Count; i++)
        {
            PathSegment segment = segments[i];
            Vector2 start = ToLocalPoint(segment.start);
            Vector2 end = ToLocalPoint(segment.end);
            Vector2 direction = end - start;
            if (direction.sqrMagnitude < 0.0001f)
            {
                continue;
            }

            Vector2 unitDirection = direction.normalized;
            AddQuad(vertexHelper, start, end, unitDirection, halfWidth, color);
        }
    }

    private void AddSegment(Vector2 start, Vector2 end)
    {
        if (Vector2.Distance(start, end) > 0.0001f)
        {
            segments.Add(new PathSegment(start, end));
        }
    }

    private static int GetSegmentCount(IReadOnlyList<Vector2> requiredPath)
    {
        bool explicitlyClosed = Vector2.Distance(requiredPath[0], requiredPath[requiredPath.Count - 1]) <= 0.0001f;
        return requiredPath.Count - 1 + (explicitlyClosed ? 0 : 1);
    }

    private static void GetSegmentPoints(
        IReadOnlyList<Vector2> requiredPath,
        int segmentIndex,
        out Vector2 start,
        out Vector2 end)
    {
        start = requiredPath[segmentIndex];
        int endIndex = segmentIndex + 1 < requiredPath.Count ? segmentIndex + 1 : 0;
        end = requiredPath[endIndex];
    }

    private Vector2 ToLocalPoint(Vector2 normalizedPoint)
    {
        Rect rect = rectTransform.rect;
        return new Vector2(
            Mathf.Lerp(rect.xMin, rect.xMax, normalizedPoint.x),
            Mathf.Lerp(rect.yMin, rect.yMax, normalizedPoint.y));
    }

    private static void AddQuad(
        VertexHelper vertexHelper,
        Vector2 start,
        Vector2 end,
        Vector2 direction,
        float halfWidth,
        Color vertexColor)
    {
        Vector2 normal = new Vector2(-direction.y, direction.x) * halfWidth;
        int vertexIndex = vertexHelper.currentVertCount;
        vertexHelper.AddVert(start - normal, vertexColor, Vector2.zero);
        vertexHelper.AddVert(start + normal, vertexColor, Vector2.zero);
        vertexHelper.AddVert(end + normal, vertexColor, Vector2.zero);
        vertexHelper.AddVert(end - normal, vertexColor, Vector2.zero);
        vertexHelper.AddTriangle(vertexIndex, vertexIndex + 1, vertexIndex + 2);
        vertexHelper.AddTriangle(vertexIndex, vertexIndex + 2, vertexIndex + 3);
    }
}
