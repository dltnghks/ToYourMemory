using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class PuzzleItemUsePointerGraphic : MaskableGraphic
{
    private const int SegmentCount = 48;
    private const float CenterDiameterRatio = 27f / 43f;
    private float lineWidth = 3f;
    private bool centerVisible;

    public bool CenterVisible => centerVisible;

    public void SetLineWidth(float width)
    {
        lineWidth = Mathf.Max(0.5f, width);
        SetVerticesDirty();
    }

    public void SetCenterVisible(bool visible)
    {
        if (centerVisible == visible)
        {
            return;
        }

        centerVisible = visible;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vertexHelper)
    {
        vertexHelper.Clear();
        Rect rect = GetPixelAdjustedRect();
        float radius = Mathf.Min(rect.width, rect.height) * 0.4f;
        if (radius <= 0f)
        {
            return;
        }

        float outerRadius = radius + lineWidth * 0.5f;
        float innerRadius = Mathf.Max(0f, radius - lineWidth * 0.5f);
        for (int i = 0; i <= SegmentCount; i++)
        {
            float angle = i / (float)SegmentCount * Mathf.PI * 2f;
            Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            vertexHelper.AddVert(rect.center + direction * outerRadius, color, Vector2.zero);
            vertexHelper.AddVert(rect.center + direction * innerRadius, color, Vector2.zero);
            if (i > 0)
            {
                int start = (i - 1) * 2;
                vertexHelper.AddTriangle(start, start + 2, start + 3);
                vertexHelper.AddTriangle(start, start + 3, start + 1);
            }
        }

        if (!centerVisible)
        {
            return;
        }

        int centerIndex = vertexHelper.currentVertCount;
        vertexHelper.AddVert(rect.center, color, Vector2.zero);
        for (int i = 0; i <= SegmentCount; i++)
        {
            float angle = i / (float)SegmentCount * Mathf.PI * 2f;
            Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            vertexHelper.AddVert(rect.center + direction * outerRadius * CenterDiameterRatio, color, Vector2.zero);
            if (i > 0)
            {
                vertexHelper.AddTriangle(centerIndex, centerIndex + i, centerIndex + i + 1);
            }
        }
    }
}
