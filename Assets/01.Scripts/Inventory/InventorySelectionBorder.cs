using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(RectTransform), typeof(CanvasRenderer))]
public sealed class InventorySelectionBorder : UnityEngine.UI.MaskableGraphic
{
    [SerializeField, Min(0f)] private float thickness = 5f;

    protected override void OnPopulateMesh(UnityEngine.UI.VertexHelper vertices)
    {
        vertices.Clear();
        Rect rect = GetPixelAdjustedRect();
        float width = Mathf.Min(thickness, Mathf.Min(rect.width, rect.height) * 0.5f);
        if (width <= 0f)
        {
            return;
        }

        AddQuad(vertices, rect.xMin, rect.yMax - width, rect.xMax, rect.yMax);
        AddQuad(vertices, rect.xMin, rect.yMin, rect.xMax, rect.yMin + width);
        AddQuad(vertices, rect.xMin, rect.yMin + width, rect.xMin + width, rect.yMax - width);
        AddQuad(vertices, rect.xMax - width, rect.yMin + width, rect.xMax, rect.yMax - width);
    }

    private void AddQuad(UnityEngine.UI.VertexHelper vertices, float xMin, float yMin, float xMax, float yMax)
    {
        int start = vertices.currentVertCount;
        vertices.AddVert(new Vector3(xMin, yMin), color, Vector2.zero);
        vertices.AddVert(new Vector3(xMin, yMax), color, Vector2.zero);
        vertices.AddVert(new Vector3(xMax, yMax), color, Vector2.zero);
        vertices.AddVert(new Vector3(xMax, yMin), color, Vector2.zero);
        vertices.AddTriangle(start, start + 1, start + 2);
        vertices.AddTriangle(start + 2, start + 3, start);
    }
}
