using System;
using System.IO;
using Newtonsoft.Json;
using UnityEditor;
using UnityEngine;

public static class VerifyMarkingPreview
{
    private const string Output = "Artifacts/Diagnostics/mirror-markings-2026-11-14/";

    public static object Run()
    {
        using (MirrorPuzzlePreview preview = new MirrorPuzzlePreview())
        {
            MirrorPuzzleLayoutSettings settings = preview.ReadSettings();
            string original = JsonUtility.ToJson(settings);
            preview.Render(settings, settings.InitialYaw);
            Capture(preview.Texture, "3d-default.png");
            Capture(preview.Texture2D, "2d-default.png");
            settings.LineOffset2D = new Vector2(-110f, 35f);
            settings.LineScale2D = new Vector2(1.4f, 1.2f);
            settings.LineRotation2D = 40f;
            settings.DotOffset2D = new Vector2(40f, -65f);
            settings.DotScale2D = new Vector2(1.6f, 1.3f);
            settings.DotRotation2D = -20f;
            settings.LinePosition += new Vector3(-0.6f, 0.3f, 0f);
            settings.LineRotation += new Vector3(0f, 0f, 40f);
            settings.LineScale = new Vector3(1.4f, 1.2f, 1f);
            settings.DotPosition += new Vector3(0.2f, -0.3f, 0f);
            settings.DotRotation += new Vector3(0f, 0f, -20f);
            settings.DotScale = new Vector3(1.6f, 1.3f, 1f);
            preview.Render(settings, 0f);
            Capture(preview.Texture, "3d-adjusted-preview.png");
            Capture(preview.Texture2D, "2d-adjusted-preview.png");
            bool sourceLayoutUnchanged = JsonUtility.ToJson(preview.ReadSettings()) != JsonUtility.ToJson(settings);
            File.WriteAllText(Output + "original-editor-settings.json", original);
            File.WriteAllText(Output + "adjusted-editor-settings.json", JsonUtility.ToJson(settings));
            object report = new { sourceLayoutUnchanged, sceneDirty = UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty };
            File.WriteAllText(Output + "preview.json", JsonConvert.SerializeObject(report, Formatting.Indented));
            return report;
        }
    }

    public static string SaveAdjusted()
    {
        using (MirrorPuzzlePreview preview = new MirrorPuzzlePreview())
        {
            MirrorPuzzleLayoutSettings settings = JsonUtility.FromJson<MirrorPuzzleLayoutSettings>(File.ReadAllText(Output + "adjusted-editor-settings.json"));
            return preview.Save(settings);
        }
    }

    public static string RestoreOriginal()
    {
        using (MirrorPuzzlePreview preview = new MirrorPuzzlePreview())
        {
            MirrorPuzzleLayoutSettings settings = JsonUtility.FromJson<MirrorPuzzleLayoutSettings>(File.ReadAllText(Output + "original-editor-settings.json"));
            return preview.Save(settings);
        }
    }

    private static void Capture(RenderTexture texture, string name)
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
