using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class RepairCutPathGraphic : MaskableGraphic
{
    [SerializeField] private float lineWidth = 4f;
    [SerializeField] private bool dashed;
    [SerializeField] private float dashLength = 12f;
    [SerializeField] private float gapLength = 8f;

    private readonly List<Vector2> points = new List<Vector2>();
    private readonly List<Vector2> renderPoints = new List<Vector2>();
    private readonly List<Vector2> smoothingBuffer = new List<Vector2>();
    private readonly List<Vector2> dashPoints = new List<Vector2>();

    private int smoothingIterations;

    public void SetLineWidth(float width)
    {
        lineWidth = Mathf.Max(0.5f, width);
        SetAllDirty();
    }

    public void SetDashed(bool value, float dashSize = 12f, float gapSize = 8f)
    {
        dashed = value;
        dashLength = Mathf.Max(1f, dashSize);
        gapLength = Mathf.Max(1f, gapSize);
        SetAllDirty();
    }

    public void SetSmoothing(int iterations)
    {
        smoothingIterations = Mathf.Max(0, iterations);
        RebuildRenderPoints();
        SetAllDirty();
    }

    public void SetPoints(IReadOnlyList<Vector2> normalizedPoints)
    {
        points.Clear();
        if (normalizedPoints != null)
        {
            for (int i = 0; i < normalizedPoints.Count; i++)
            {
                points.Add(normalizedPoints[i]);
            }
        }

        RebuildRenderPoints();
        SetAllDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vertexHelper)
    {
        vertexHelper.Clear();
        if (renderPoints.Count < 2 || rectTransform.rect.width <= 0f || rectTransform.rect.height <= 0f)
        {
            return;
        }

        float halfWidth = Mathf.Max(0.5f, lineWidth) * 0.5f;
        float pathDistance = 0f;
        dashPoints.Clear();
        for (int i = 1; i < renderPoints.Count; i++)
        {
            Vector2 start = ToLocalPoint(renderPoints[i - 1]);
            Vector2 end = ToLocalPoint(renderPoints[i]);
            Vector2 direction = end - start;
            if (direction.sqrMagnitude < 0.0001f)
            {
                continue;
            }

            float length = direction.magnitude;
            Vector2 unitDirection = direction / length;
            if (!dashed)
            {
                AddQuad(vertexHelper, start, end, unitDirection, halfWidth, color);
                pathDistance += length;
                continue;
            }

            AppendDashedSegment(vertexHelper, start, unitDirection, length, pathDistance, halfWidth);
            pathDistance += length;
        }

        if (dashed)
        {
            DrawDashLine(vertexHelper, halfWidth);
        }
    }

    private void AppendDashedSegment(
        VertexHelper vertexHelper,
        Vector2 start,
        Vector2 unitDirection,
        float segmentLength,
        float pathDistance,
        float halfWidth)
    {
        float patternLength = dashLength + gapLength;
        float segmentDistance = 0f;
        while (segmentDistance < segmentLength)
        {
            float patternDistance = Mathf.Repeat(pathDistance + segmentDistance, patternLength);
            bool isDash = patternDistance < dashLength;
            float distanceToPatternEnd = isDash
                ? dashLength - patternDistance
                : patternLength - patternDistance;
            float nextSegmentDistance = Mathf.Min(segmentDistance + distanceToPatternEnd, segmentLength);

            if (isDash && nextSegmentDistance - segmentDistance > 0.0001f)
            {
                AddDashPoint(start + unitDirection * segmentDistance);
                AddDashPoint(start + unitDirection * nextSegmentDistance);
                if (nextSegmentDistance - segmentDistance >= distanceToPatternEnd - 0.0001f)
                {
                    DrawDashLine(vertexHelper, halfWidth);
                }
            }

            segmentDistance = nextSegmentDistance;
        }
    }

    private void AddDashPoint(Vector2 point)
    {
        if (dashPoints.Count == 0 || (dashPoints[dashPoints.Count - 1] - point).sqrMagnitude > 0.0001f)
        {
            dashPoints.Add(point);
        }
    }

    private void DrawDashLine(VertexHelper vertexHelper, float halfWidth)
    {
        if (dashPoints.Count < 2)
        {
            dashPoints.Clear();
            return;
        }

        int firstVertexIndex = vertexHelper.currentVertCount;
        for (int i = 0; i < dashPoints.Count; i++)
        {
            Vector2 offset = GetLineOffset(i, halfWidth);
            vertexHelper.AddVert(dashPoints[i] - offset, color, Vector2.zero);
            vertexHelper.AddVert(dashPoints[i] + offset, color, Vector2.zero);
        }

        for (int i = 1; i < dashPoints.Count; i++)
        {
            int previousVertexIndex = firstVertexIndex + (i - 1) * 2;
            int currentVertexIndex = firstVertexIndex + i * 2;
            vertexHelper.AddTriangle(previousVertexIndex, previousVertexIndex + 1, currentVertexIndex + 1);
            vertexHelper.AddTriangle(previousVertexIndex, currentVertexIndex + 1, currentVertexIndex);
        }

        dashPoints.Clear();
    }

    private Vector2 GetLineOffset(int pointIndex, float halfWidth)
    {
        if (pointIndex == 0)
        {
            return GetNormal(dashPoints[1] - dashPoints[0]) * halfWidth;
        }

        if (pointIndex == dashPoints.Count - 1)
        {
            return GetNormal(dashPoints[pointIndex] - dashPoints[pointIndex - 1]) * halfWidth;
        }

        Vector2 previousNormal = GetNormal(dashPoints[pointIndex] - dashPoints[pointIndex - 1]);
        Vector2 nextNormal = GetNormal(dashPoints[pointIndex + 1] - dashPoints[pointIndex]);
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

    private static Vector2 GetNormal(Vector2 direction)
    {
        Vector2 normalizedDirection = direction.normalized;
        return new Vector2(-normalizedDirection.y, normalizedDirection.x);
    }

    private void RebuildRenderPoints()
    {
        renderPoints.Clear();
        for (int i = 0; i < points.Count; i++)
        {
            renderPoints.Add(points[i]);
        }

        if (smoothingIterations <= 0 || renderPoints.Count < 3)
        {
            return;
        }

        for (int iteration = 0; iteration < smoothingIterations; iteration++)
        {
            smoothingBuffer.Clear();
            smoothingBuffer.Add(renderPoints[0]);
            for (int i = 1; i < renderPoints.Count; i++)
            {
                Vector2 start = renderPoints[i - 1];
                Vector2 end = renderPoints[i];
                smoothingBuffer.Add(Vector2.Lerp(start, end, 0.25f));
                smoothingBuffer.Add(Vector2.Lerp(start, end, 0.75f));
            }

            smoothingBuffer.Add(renderPoints[renderPoints.Count - 1]);
            renderPoints.Clear();
            renderPoints.AddRange(smoothingBuffer);
        }
    }

    private static void AddQuad(VertexHelper vertexHelper, Vector2 start, Vector2 end, Vector2 direction, float halfWidth, Color vertexColor)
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

    private Vector2 ToLocalPoint(Vector2 normalizedPoint)
    {
        Rect rect = rectTransform.rect;
        return new Vector2(
            Mathf.Lerp(rect.xMin, rect.xMax, normalizedPoint.x),
            Mathf.Lerp(rect.yMin, rect.yMax, normalizedPoint.y));
    }
}
