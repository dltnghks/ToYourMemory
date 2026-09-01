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
    private readonly List<Vector2> linePoints = new List<Vector2>();
    private bool lineClosed;

    public void SetLineWidth(float width)
    {
        lineWidth = Mathf.Max(0.5f, width);
        SetAllDirty();
    }

    public void SetRemaining(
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
            bool isCompleted = completedSegments != null && i < completedSegments.Length && completedSegments[i];
            if (isCompleted)
            {
                continue;
            }

            if (i != activeSegmentIndex)
            {
                AddSegment(start, end);
                continue;
            }

            float remainingProgress = Mathf.Clamp01(activeSegmentProgress);
            Vector2 remainingStartPoint = activeSegmentReversed
                ? Vector2.Lerp(end, start, remainingProgress)
                : Vector2.Lerp(start, end, remainingProgress);
            AddSegment(remainingStartPoint, activeSegmentReversed ? start : end);
        }

        SetAllDirty();
    }

    public void Clear()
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
        linePoints.Clear();
        lineClosed = false;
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

            AppendLineSegment(vertexHelper, start, end, halfWidth);
        }

        DrawLineStrip(vertexHelper, halfWidth);
    }

    private void AppendLineSegment(VertexHelper vertexHelper, Vector2 start, Vector2 end, float halfWidth)
    {
        if (linePoints.Count == 0)
        {
            linePoints.Add(start);
            linePoints.Add(end);
            return;
        }

        Vector2 lastPoint = linePoints[linePoints.Count - 1];
        if (lineClosed || (lastPoint - start).sqrMagnitude > 0.0001f)
        {
            DrawLineStrip(vertexHelper, halfWidth);
            linePoints.Add(start);
            linePoints.Add(end);
            return;
        }

        if (linePoints.Count > 2 && (linePoints[0] - end).sqrMagnitude <= 0.0001f)
        {
            lineClosed = true;
            return;
        }

        linePoints.Add(end);
    }

    private void DrawLineStrip(VertexHelper vertexHelper, float halfWidth)
    {
        if (linePoints.Count < 2)
        {
            linePoints.Clear();
            lineClosed = false;
            return;
        }

        bool isClosed = lineClosed && linePoints.Count > 2;
        int firstVertexIndex = vertexHelper.currentVertCount;
        for (int i = 0; i < linePoints.Count; i++)
        {
            Vector2 offset = GetLineOffset(i, isClosed, halfWidth);
            vertexHelper.AddVert(linePoints[i] - offset, color, Vector2.zero);
            vertexHelper.AddVert(linePoints[i] + offset, color, Vector2.zero);
        }

        int segmentCount = isClosed ? linePoints.Count : linePoints.Count - 1;
        for (int i = 0; i < segmentCount; i++)
        {
            int nextPointIndex = isClosed ? (i + 1) % linePoints.Count : i + 1;
            int currentVertexIndex = firstVertexIndex + i * 2;
            int nextVertexIndex = firstVertexIndex + nextPointIndex * 2;
            vertexHelper.AddTriangle(currentVertexIndex, currentVertexIndex + 1, nextVertexIndex + 1);
            vertexHelper.AddTriangle(currentVertexIndex, nextVertexIndex + 1, nextVertexIndex);
        }

        linePoints.Clear();
        lineClosed = false;
    }

    private Vector2 GetLineOffset(int pointIndex, bool isClosed, float halfWidth)
    {
        int pointCount = linePoints.Count;
        if (!isClosed && pointIndex == 0)
        {
            return GetNormal(linePoints[1] - linePoints[0]) * halfWidth;
        }

        if (!isClosed && pointIndex == pointCount - 1)
        {
            return GetNormal(linePoints[pointIndex] - linePoints[pointIndex - 1]) * halfWidth;
        }

        int previousIndex = (pointIndex - 1 + pointCount) % pointCount;
        int nextIndex = (pointIndex + 1) % pointCount;
        Vector2 previousNormal = GetNormal(linePoints[pointIndex] - linePoints[previousIndex]);
        Vector2 nextNormal = GetNormal(linePoints[nextIndex] - linePoints[pointIndex]);
        Vector2 miterDirection = previousNormal + nextNormal;
        if (miterDirection.sqrMagnitude < 0.0001f)
        {
            return nextNormal * halfWidth;
        }

        miterDirection.Normalize();
        float denominator = Vector2.Dot(miterDirection, nextNormal);
        if (Mathf.Abs(denominator) < 0.25f)
        {
            return nextNormal * halfWidth;
        }

        float maximumMiterLength = halfWidth * 4f;
        float miterLength = Mathf.Clamp(halfWidth / denominator, -maximumMiterLength, maximumMiterLength);
        return miterDirection * miterLength;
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

    private static Vector2 GetNormal(Vector2 direction)
    {
        Vector2 normalizedDirection = direction.normalized;
        return new Vector2(-normalizedDirection.y, normalizedDirection.x);
    }
}
