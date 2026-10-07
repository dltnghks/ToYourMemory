using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class WinderRotationFace : BaseMeshEffect
{
    private const int HorizontalSegments = 8;
    private const float MinimumBrightness = 0.7f;

    private bool isProjecting;
    private bool isIncoming;
    private int rotationDirection;
    private float cosine;
    private float sine;
    private float frontWidth;
    private float sideWidth;
    private float height;
    private float viewDistance;
    private float nearestDepth;
    private float brightness;
    private float seamShift;

    public void SetRotation(float progress, int direction, Vector2 currentSize, Vector2 nextSize, float perspectiveDistance, float overlap, bool incoming)
    {
        float normalizedProgress = Mathf.Clamp01(progress);
        float angle = normalizedProgress * Mathf.PI * 0.5f;
        rotationDirection = direction < 0 ? -1 : 1;
        cosine = Mathf.Cos(angle);
        sine = Mathf.Sin(angle) * rotationDirection;
        frontWidth = Mathf.Max(0.01f, currentSize.x);
        sideWidth = Mathf.Max(0.01f, nextSize.x);
        height = Mathf.Lerp(currentSize.y, nextSize.y, normalizedProgress);
        viewDistance = Mathf.Max(frontWidth, sideWidth) * Mathf.Max(1.5f, perspectiveDistance);
        nearestDepth = frontWidth * 0.5f * Mathf.Abs(sine) + sideWidth * 0.5f * cosine;
        isIncoming = incoming;
        brightness = Mathf.Lerp(MinimumBrightness, 1f, incoming ? Mathf.Abs(sine) : cosine);
        seamShift = Mathf.Max(0f, overlap) * Mathf.Abs(sine) * Mathf.Max(0f, cosine);
        isProjecting = true;
        graphic.SetVerticesDirty();
    }

    public void ResetRotation()
    {
        isProjecting = false;
        if (graphic != null)
        {
            graphic.SetVerticesDirty();
        }
    }

    public override void ModifyMesh(VertexHelper vertices)
    {
        if (!IsActive() || !isProjecting || vertices.currentVertCount != 4)
        {
            return;
        }

        UIVertex bottomLeft = default;
        UIVertex topLeft = default;
        UIVertex topRight = default;
        UIVertex bottomRight = default;
        vertices.PopulateUIVertex(ref bottomLeft, 0);
        vertices.PopulateUIVertex(ref topLeft, 1);
        vertices.PopulateUIVertex(ref topRight, 2);
        vertices.PopulateUIVertex(ref bottomRight, 3);
        Vector3 center = (bottomLeft.position + topRight.position) * 0.5f;

        // Subdivide the surface so texture details follow the perspective across each face.
        vertices.Clear();
        for (int i = 0; i <= HorizontalSegments; i++)
        {
            float horizontal = (float)i / HorizontalSegments;
            UIVertex bottom = bottomLeft;
            bottom.position = ProjectPoint(horizontal, 0f, center);
            bottom.uv0 = Vector4.Lerp(bottomLeft.uv0, bottomRight.uv0, horizontal);
            bottom.color = Shade(bottom.color);
            vertices.AddVert(bottom);

            UIVertex top = topLeft;
            top.position = ProjectPoint(horizontal, 1f, center);
            top.uv0 = Vector4.Lerp(topLeft.uv0, topRight.uv0, horizontal);
            top.color = Shade(top.color);
            vertices.AddVert(top);

            if (i > 0)
            {
                int previous = (i - 1) * 2;
                vertices.AddTriangle(previous, previous + 1, previous + 3);
                vertices.AddTriangle(previous + 3, previous + 2, previous);
            }
        }
    }

    private Vector3 ProjectPoint(float horizontal, float vertical, Vector3 center)
    {
        float x = isIncoming ? -rotationDirection * frontWidth * 0.5f : (horizontal - 0.5f) * frontWidth;
        float z = isIncoming ? rotationDirection * (horizontal - 0.5f) * sideWidth : sideWidth * 0.5f;
        float rotatedX = x * cosine + z * sine;
        float rotatedDepth = -x * sine + z * cosine;
        float projectionScale = viewDistance / (viewDistance + nearestDepth - rotatedDepth);

        // Extend only the joining edge to cover the transparent borders of both sprites.
        float seamWeight = rotationDirection > 0 ? horizontal : 1f - horizontal;
        if (!isIncoming)
        {
            seamWeight = 1f - seamWeight;
        }
        seamWeight *= seamWeight;
        seamWeight *= seamWeight;
        float seamOffset = rotationDirection * seamShift * seamWeight * (isIncoming ? 1f : -1f);

        return new Vector3(
            center.x + rotatedX * projectionScale + seamOffset,
            center.y + (vertical - 0.5f) * height * projectionScale,
            center.z);
    }

    private Color32 Shade(Color32 color)
    {
        return new Color(color.r / 255f * brightness, color.g / 255f * brightness, color.b / 255f * brightness, color.a / 255f);
    }
}
