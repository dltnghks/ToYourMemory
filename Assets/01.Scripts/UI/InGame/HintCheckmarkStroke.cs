using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(UnityEngine.UI.Image))]
public sealed class HintCheckmarkStroke : UnityEngine.UI.BaseMeshEffect
{
    [SerializeField] private Vector2 strokeStart = new Vector2(0.15f, 0.625f);
    [SerializeField] private Vector2 strokeCorner = new Vector2(0.35f, 0.275f);
    [SerializeField] private Vector2 strokeEnd = new Vector2(0.875f, 0.79f);
    [SerializeField, Min(0f)] private float tipPadding = 0.14f;

    private readonly List<UIVertex> source = new List<UIVertex>(6);
    private readonly List<UIVertex> polygon = new List<UIVertex>(8);
    private readonly List<UIVertex> clipped = new List<UIVertex>(8);
    private float progress = 1f;

    public float CornerProgress
    {
        get
        {
            float firstLength = Vector2.Distance(strokeStart, strokeCorner) + tipPadding * 2f;
            float secondLength = Vector2.Distance(strokeCorner, strokeEnd) + tipPadding * 2f;
            return firstLength / Mathf.Max(firstLength + secondLength, 0.001f);
        }
    }

    public float Progress
    {
        get => progress;
        set
        {
            float next = Mathf.Clamp01(value);
            if (Mathf.Approximately(progress, next))
            {
                return;
            }
            progress = next;
            if (graphic != null)
            {
                graphic.SetVerticesDirty();
            }
        }
    }

    public override void ModifyMesh(UnityEngine.UI.VertexHelper vertices)
    {
        if (!IsActive() || progress >= 1f)
        {
            return;
        }
        if (progress <= 0f)
        {
            vertices.Clear();
            return;
        }

        source.Clear();
        vertices.GetUIVertexStream(source);
        vertices.Clear();
        Rect rect = graphic.rectTransform.rect;
        Vector2 firstDirection = (strokeCorner - strokeStart).normalized;
        Vector2 secondDirection = (strokeEnd - strokeCorner).normalized;
        Vector2 divider = (firstDirection + secondDirection).normalized;
        float cornerProgress = CornerProgress;
        float firstProgress = Mathf.Clamp01(progress / cornerProgress);
        float secondProgress = Mathf.Clamp01((progress - cornerProgress) / (1f - cornerProgress));

        for (int i = 0; i + 2 < source.Count; i += 3)
        {
            ResetPolygon(i);
            Clip(rect, divider, Vector2.Dot(strokeCorner, divider));
            if (firstProgress < 1f)
            {
                float front = Vector2.Dot(strokeStart, firstDirection) - tipPadding +
                    (Vector2.Distance(strokeStart, strokeCorner) + tipPadding * 2f) * firstProgress;
                Clip(rect, firstDirection, front);
            }
            AddPolygon(vertices);

            if (secondProgress > 0f)
            {
                ResetPolygon(i);
                Clip(rect, -divider, Vector2.Dot(strokeCorner, -divider));
                float front = Vector2.Dot(strokeCorner, secondDirection) - tipPadding +
                    (Vector2.Distance(strokeCorner, strokeEnd) + tipPadding * 2f) * secondProgress;
                Clip(rect, secondDirection, front);
                AddPolygon(vertices);
            }
        }
    }

    private void ResetPolygon(int triangleIndex)
    {
        polygon.Clear();
        polygon.Add(source[triangleIndex]);
        polygon.Add(source[triangleIndex + 1]);
        polygon.Add(source[triangleIndex + 2]);
    }

    private void Clip(Rect rect, Vector2 normal, float front)
    {
        clipped.Clear();
        if (polygon.Count == 0)
        {
            return;
        }

        UIVertex previous = polygon[polygon.Count - 1];
        float previousDistance = SignedDistance(previous, rect, normal, front);
        for (int i = 0; i < polygon.Count; i++)
        {
            UIVertex current = polygon[i];
            float currentDistance = SignedDistance(current, rect, normal, front);
            if ((previousDistance <= 0f) != (currentDistance <= 0f))
            {
                float amount = previousDistance / (previousDistance - currentDistance);
                UIVertex intersection = previous;
                intersection.position = Vector3.LerpUnclamped(previous.position, current.position, amount);
                intersection.color = Color32.Lerp(previous.color, current.color, amount);
                intersection.uv0 = Vector4.LerpUnclamped(previous.uv0, current.uv0, amount);
                intersection.uv1 = Vector4.LerpUnclamped(previous.uv1, current.uv1, amount);
                intersection.uv2 = Vector4.LerpUnclamped(previous.uv2, current.uv2, amount);
                intersection.uv3 = Vector4.LerpUnclamped(previous.uv3, current.uv3, amount);
                clipped.Add(intersection);
            }
            if (currentDistance <= 0f)
            {
                clipped.Add(current);
            }
            previous = current;
            previousDistance = currentDistance;
        }
        polygon.Clear();
        polygon.AddRange(clipped);
    }

    private static float SignedDistance(UIVertex vertex, Rect rect, Vector2 normal, float front)
    {
        Vector2 point = new Vector2(
            (vertex.position.x - rect.xMin) / Mathf.Max(rect.width, 0.001f),
            (vertex.position.y - rect.yMin) / Mathf.Max(rect.height, 0.001f));
        return Vector2.Dot(point, normal) - front;
    }

    private void AddPolygon(UnityEngine.UI.VertexHelper vertices)
    {
        if (polygon.Count < 3)
        {
            return;
        }
        int startIndex = vertices.currentVertCount;
        for (int i = 0; i < polygon.Count; i++)
        {
            vertices.AddVert(polygon[i]);
        }
        for (int i = 1; i < polygon.Count - 1; i++)
        {
            vertices.AddTriangle(startIndex, startIndex + i, startIndex + i + 1);
        }
    }
}
