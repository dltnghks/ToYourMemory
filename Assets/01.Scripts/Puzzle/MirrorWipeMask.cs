using System;
using UnityEngine;

public sealed class MirrorWipeMask
{
    private const byte VisibleAlphaThreshold = 12;
    private readonly int width;
    private readonly int height;
    private readonly Color32[] pixels;
    private readonly long originalVisibleAlpha;
    private long removedVisibleAlpha;

    public MirrorWipeMask(int width, int height, Color32[] originalPixels)
    {
        if (width <= 0 || height <= 0 || (long)width * height > int.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(width), "Image dimensions must be positive and fit in an array.");
        }

        if (originalPixels == null)
        {
            throw new ArgumentNullException(nameof(originalPixels));
        }

        if (originalPixels.Length != width * height)
        {
            throw new ArgumentException("Pixel count must match image dimensions.", nameof(originalPixels));
        }

        this.width = width;
        this.height = height;
        pixels = (Color32[])originalPixels.Clone();
        for (int i = 0; i < pixels.Length; i++)
        {
            if (pixels[i].a > VisibleAlphaThreshold)
            {
                originalVisibleAlpha += pixels[i].a;
            }
        }
    }

    public float CleanedFraction => originalVisibleAlpha == 0
        ? 1f
        : (float)((double)removedVisibleAlpha / originalVisibleAlpha);

    public bool EraseStroke(Vector2 fromNormalized, Vector2 toNormalized, Vector2 radiusNormalized)
    {
        if (!IsFinite(fromNormalized.x) || !IsFinite(fromNormalized.y) ||
            !IsFinite(toNormalized.x) || !IsFinite(toNormalized.y) ||
            !IsFinite(radiusNormalized.x) || !IsFinite(radiusNormalized.y) ||
            radiusNormalized.x <= 0f || radiusNormalized.y <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(radiusNormalized), "Stroke coordinates and positive radii must be finite.");
        }

        float minX = Mathf.Min(fromNormalized.x, toNormalized.x) - radiusNormalized.x;
        float maxX = Mathf.Max(fromNormalized.x, toNormalized.x) + radiusNormalized.x;
        float minY = Mathf.Min(fromNormalized.y, toNormalized.y) - radiusNormalized.y;
        float maxY = Mathf.Max(fromNormalized.y, toNormalized.y) + radiusNormalized.y;
        if (maxX < 0f || minX > 1f || maxY < 0f || minY > 1f)
        {
            return false;
        }

        int firstX = Mathf.Clamp(Mathf.FloorToInt(Mathf.Clamp01(minX) * width), 0, width - 1);
        int lastX = Mathf.Clamp(Mathf.CeilToInt(Mathf.Clamp01(maxX) * width), 0, width - 1);
        int firstY = Mathf.Clamp(Mathf.FloorToInt(Mathf.Clamp01(minY) * height), 0, height - 1);
        int lastY = Mathf.Clamp(Mathf.CeilToInt(Mathf.Clamp01(maxY) * height), 0, height - 1);
        Vector2 start = new Vector2(fromNormalized.x / radiusNormalized.x, fromNormalized.y / radiusNormalized.y);
        Vector2 end = new Vector2(toNormalized.x / radiusNormalized.x, toNormalized.y / radiusNormalized.y);
        Vector2 segment = end - start;
        float lengthSquared = segment.sqrMagnitude;
        bool changed = false;

        for (int y = firstY; y <= lastY; y++)
        {
            float normalizedY = (y + 0.5f) / height;
            for (int x = firstX; x <= lastX; x++)
            {
                int index = y * width + x;
                byte alpha = pixels[index].a;
                if (alpha == 0)
                {
                    continue;
                }

                Vector2 point = new Vector2((x + 0.5f) / width / radiusNormalized.x, normalizedY / radiusNormalized.y);
                float projection = lengthSquared > 0f ? Mathf.Clamp01(Vector2.Dot(point - start, segment) / lengthSquared) : 0f;
                if ((point - (start + projection * segment)).sqrMagnitude > 1f)
                {
                    continue;
                }

                if (alpha > VisibleAlphaThreshold)
                {
                    removedVisibleAlpha += alpha;
                }

                pixels[index].a = 0;
                changed = true;
            }
        }

        return changed;
    }

    public Color32 GetPixel(int x, int y)
    {
        if (x < 0 || x >= width || y < 0 || y >= height)
        {
            throw new ArgumentOutOfRangeException(nameof(x), "Pixel coordinates are outside the image.");
        }

        return pixels[y * width + x];
    }

    public void ApplyTo(Texture2D texture)
    {
        if (texture == null)
        {
            throw new ArgumentNullException(nameof(texture));
        }

        if (texture.width != width || texture.height != height)
        {
            throw new ArgumentException("Texture dimensions must match the mask.", nameof(texture));
        }

        texture.SetPixels32(pixels);
        texture.Apply(false, false);
    }

    private static bool IsFinite(float value)
    {
        return !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
