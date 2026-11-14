UnityEngine.Texture2D source = new UnityEngine.Texture2D(8, 8, UnityEngine.TextureFormat.RGBA32, false);
UnityEngine.Color32[] pixels = new UnityEngine.Color32[64];
for (int y = 0; y < 8; y++) { pixels[y * 8] = new UnityEngine.Color32(255, 255, 255, 255); }
source.SetPixels32(pixels);
source.Apply(false, false);
UnityEngine.RenderTexture previous = UnityEngine.RenderTexture.active;
bool previousSrgb = UnityEngine.GL.sRGBWrite;
UnityEngine.RenderTexture temporary = UnityEngine.RenderTexture.GetTemporary(2, 2, 0, UnityEngine.RenderTextureFormat.ARGB32);
UnityEngine.Texture2D legacy = new UnityEngine.Texture2D(2, 2, UnityEngine.TextureFormat.RGBA32, false);
UnityEngine.Texture2D current = null;
try
{
    UnityEngine.GL.sRGBWrite = temporary.sRGB;
    UnityEngine.Graphics.Blit(source, temporary);
    UnityEngine.RenderTexture.active = temporary;
    legacy.ReadPixels(new UnityEngine.Rect(0f, 0f, 2f, 2f), 0, 0, false);
    legacy.Apply(false, false);
    current = (UnityEngine.Texture2D)typeof(CursorManager).GetMethod("ResizeCursor", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)
        .Invoke(null, new object[] { source, new UnityEngine.Vector2Int(2, 2) });
    return new
    {
        sourcePattern = "Opaque white column x=0 on transparent black, 8x8 to 2x2",
        oldLeftAlpha = legacy.GetPixel(0, 0).a,
        newLeftAlpha = current.GetPixel(0, 0).a,
        newRightAlpha = current.GetPixel(1, 0).a,
        newEdgeColor = current.GetPixel(0, 0).ToString()
    };
}
finally
{
    UnityEngine.RenderTexture.active = previous;
    UnityEngine.GL.sRGBWrite = previousSrgb;
    UnityEngine.RenderTexture.ReleaseTemporary(temporary);
    UnityEngine.Object.DestroyImmediate(source);
    UnityEngine.Object.DestroyImmediate(legacy);
    if (current != null) { UnityEngine.Object.DestroyImmediate(current); }
}
