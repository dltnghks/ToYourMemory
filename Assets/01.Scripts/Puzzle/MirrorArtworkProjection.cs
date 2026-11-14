using UnityEngine;

public static class MirrorArtworkProjection
{
    public const float ArtworkWidth = 1050f;
    public const float ArtworkHeight = 730f;

    public static bool AlignCamera(Camera viewer, Renderer frame)
    {
        if (viewer == null || !TryGetMesh(frame, out Mesh mesh))
        {
            return false;
        }

        Bounds bounds = mesh.bounds;
        Transform artwork = frame.transform;
        float width = artwork.TransformVector(Vector3.right * bounds.size.x).magnitude;
        float height = artwork.TransformVector(Vector3.up * bounds.size.y).magnitude;
        if (width <= 0.0001f || height <= 0.0001f)
        {
            return false;
        }

        Vector3 center = artwork.TransformPoint(bounds.center);
        float distance = Vector3.Dot(center - viewer.transform.position, artwork.forward);
        distance = Mathf.Max(distance, viewer.nearClipPlane + 0.1f);
        viewer.transform.SetPositionAndRotation(center - artwork.forward * distance, artwork.rotation);
        viewer.orthographic = true;
        viewer.orthographicSize = height * 0.5f;
        viewer.aspect = width / height;
        return true;
    }

    public static bool Project(Renderer frame, Transform line, Transform dot, MirrorMarkingLayout2D target)
    {
        if (target == null || line == null || dot == null || !TryGetMesh(frame, out Mesh frameMesh) ||
            !TryGetMarkMesh(line, out Mesh lineMesh) || !TryGetMarkMesh(dot, out Mesh dotMesh))
        {
            return false;
        }

        Bounds artwork = frameMesh.bounds;
        if (artwork.size.x <= 0.0001f || artwork.size.y <= 0.0001f)
        {
            return false;
        }

        ProjectMark(frame.transform, artwork, line, lineMesh.bounds, new Vector2(644.5f, 349.5f), new Vector2(25f, 27f),
            out Vector4 lineX, out Vector4 lineY, out bool lineVisible);
        ProjectMark(frame.transform, artwork, dot, dotMesh.bounds, new Vector2(680f, 306f), new Vector2(30f, 30f),
            out Vector4 dotX, out Vector4 dotY, out bool dotVisible);
        target.SetLineProjection(lineX, lineY, lineVisible);
        target.SetDotProjection(dotX, dotY, dotVisible);
        return true;
    }

    private static void ProjectMark(Transform frame, Bounds artwork, Transform mark, Bounds mesh, Vector2 originalCenter,
        Vector2 originalSize, out Vector4 rowX, out Vector4 rowY, out bool visible)
    {
        Matrix4x4 toArtwork = frame.worldToLocalMatrix * mark.localToWorldMatrix;
        Vector2 center = ToPixels(toArtwork.MultiplyPoint3x4(mesh.center), artwork);
        Vector2 horizontal = (ToPixels(toArtwork.MultiplyPoint3x4(mesh.center + Vector3.right * mesh.size.x), artwork) - center) / originalSize.x;
        Vector2 vertical = (ToPixels(toArtwork.MultiplyPoint3x4(mesh.center + Vector3.up * mesh.size.y), artwork) - center) / originalSize.y;
        float determinant = horizontal.x * vertical.y - horizontal.y * vertical.x;
        visible = Mathf.Abs(determinant) > 0.000001f && IsMarkEnabled(mark, frame.parent, determinant);
        rowX = new Vector4(1f, 0f, 0f, 0f);
        rowY = new Vector4(0f, 1f, 0f, 0f);
        if (!visible)
        {
            return;
        }

        Vector2 inverseX = new Vector2(vertical.y, -vertical.x) / determinant;
        Vector2 inverseY = new Vector2(-horizontal.y, horizontal.x) / determinant;
        rowX = new Vector4(inverseX.x, inverseX.y, originalCenter.x - Vector2.Dot(inverseX, center), 0f);
        rowY = new Vector4(inverseY.x, inverseY.y, originalCenter.y - Vector2.Dot(inverseY, center), 0f);
    }

    private static Vector2 ToPixels(Vector3 point, Bounds artwork)
    {
        return new Vector2((point.x - artwork.min.x) / artwork.size.x * ArtworkWidth,
            (point.y - artwork.min.y) / artwork.size.y * ArtworkHeight);
    }

    private static bool IsMarkEnabled(Transform mark, Transform pivot, float determinant)
    {
        Renderer renderer = mark.GetComponent<Renderer>();
        if (renderer == null || !renderer.enabled)
        {
            return false;
        }
        Material material = renderer.sharedMaterial;
        if (material != null && material.HasProperty("_Cull"))
        {
            int cull = Mathf.RoundToInt(material.GetFloat("_Cull"));
            if ((cull == (int)UnityEngine.Rendering.CullMode.Back && determinant < 0f) ||
                (cull == (int)UnityEngine.Rendering.CullMode.Front && determinant > 0f))
            {
                return false;
            }
        }
        for (Transform node = mark; node != null && node != pivot; node = node.parent)
        {
            if (!node.gameObject.activeSelf)
            {
                return false;
            }
        }
        return true;
    }

    private static bool TryGetMesh(Renderer renderer, out Mesh mesh)
    {
        mesh = null;
        return renderer != null && TryGetMarkMesh(renderer.transform, out mesh);
    }

    private static bool TryGetMarkMesh(Transform node, out Mesh mesh)
    {
        mesh = null;
        if (!node.TryGetComponent(out MeshFilter filter) || filter.sharedMesh == null)
        {
            return false;
        }
        mesh = filter.sharedMesh;
        return true;
    }
}
