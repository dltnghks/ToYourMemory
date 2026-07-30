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

        SetAllDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vertexHelper)
    {
        vertexHelper.Clear();
        if (points.Count < 2 || rectTransform.rect.width <= 0f || rectTransform.rect.height <= 0f)
        {
            return;
        }

        float halfWidth = Mathf.Max(0.5f, lineWidth) * 0.5f;
        for (int i = 1; i < points.Count; i++)
        {
            Vector2 start = ToLocalPoint(points[i - 1]);
            Vector2 end = ToLocalPoint(points[i]);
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
                continue;
            }

            float distance = 0f;
            float patternLength = dashLength + gapLength;
            while (distance < length)
            {
                float dashStart = distance;
                float dashEnd = Mathf.Min(distance + dashLength, length);
                AddQuad(
                    vertexHelper,
                    start + unitDirection * dashStart,
                    start + unitDirection * dashEnd,
                    unitDirection,
                    halfWidth,
                    color);
                distance += patternLength;
            }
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
