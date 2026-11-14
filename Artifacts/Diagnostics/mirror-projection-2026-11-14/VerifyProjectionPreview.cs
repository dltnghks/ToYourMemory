using System;
using System.IO;
using Newtonsoft.Json;
using UnityEditor;
using UnityEngine;

public static class VerifyProjectionPreview
{
    private const string Output = "Artifacts/Diagnostics/mirror-projection-2026-11-14/";

    public static object Capture()
    {
        using (MirrorPuzzlePreview preview = new MirrorPuzzlePreview())
        {
            MirrorPuzzleLayoutSettings settings = preview.ReadSettings();
            File.WriteAllText(Output + "original-settings.json", JsonUtility.ToJson(settings));
            preview.Render(settings, 0f);
            Write(preview.Texture, "3d-default.png");
            Write(preview.Texture2D, "2d-default.png");
            settings.LinePosition += new Vector3(-0.35f, 0.2f, 0f);
            settings.LineRotation += new Vector3(0f, 0f, 25f);
            settings.LineScale = new Vector3(1.3f, 1.2f, 1f);
            settings.DotPosition += new Vector3(0.18f, -0.25f, 0f);
            settings.DotRotation += new Vector3(0f, 0f, -20f);
            settings.DotScale = new Vector3(1.45f, 0.85f, 1f);
            preview.Render(settings, 0f);
            Write(preview.Texture, "3d-adjusted.png");
            Write(preview.Texture2D, "2d-adjusted.png");
            File.WriteAllText(Output + "adjusted-settings.json", JsonUtility.ToJson(settings));
            return new { sceneDirty = UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty };
        }
    }

    public static object SaveAdjusted()
    {
        return Save("adjusted-settings.json");
    }

    public static object RestoreOriginal()
    {
        return Save("original-settings.json");
    }

    private static object Save(string file)
    {
        MirrorPuzzleLayoutSettings settings = JsonUtility.FromJson<MirrorPuzzleLayoutSettings>(File.ReadAllText(Output + file));
        using (MirrorPuzzlePreview preview = new MirrorPuzzlePreview())
        {
            string backup = preview.Save(settings);
            string persisted;
            using (MirrorPuzzlePreview fresh = new MirrorPuzzlePreview())
            {
                persisted = JsonUtility.ToJson(fresh.ReadSettings());
            }
            File.WriteAllText(Output + file.Replace(".json", "-persisted.json"), persisted);
            return new { backup, saved = persisted };
        }
    }

    private static void Write(RenderTexture texture, string name)
    {
        RenderTexture previous = RenderTexture.active;
        Texture2D pixels = new Texture2D(texture.width, texture.height, TextureFormat.RGBA32, false);
        try
        {
            RenderTexture.active = texture;
            pixels.ReadPixels(new Rect(0f, 0f, texture.width, texture.height), 0, 0);
            pixels.Apply();
            File.WriteAllBytes(Output + name, pixels.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = previous;
            UnityEngine.Object.DestroyImmediate(pixels);
        }
    }
}
