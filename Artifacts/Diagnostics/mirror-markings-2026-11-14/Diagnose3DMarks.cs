using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Newtonsoft.Json;
using UnityEditor;
using UnityEngine;

public static class Diagnose3DMarks
{
    public static async Task<object> Run()
    {
        MirrorPuzzlePopup popup = Object.FindObjectsByType<MirrorPuzzlePopup>(FindObjectsInactive.Include).Single();
        popup.Show();
        await Task.Delay(800);
        SerializedObject data = new SerializedObject(popup);
        Camera camera = (Camera)data.FindProperty("stageCamera").objectReferenceValue;
        Transform pivot = (Transform)data.FindProperty("mirrorPivot").objectReferenceValue;
        pivot.localRotation = Quaternion.identity;
        Transform stage = ((GameObject)data.FindProperty("stageRoot").objectReferenceValue).transform;
        Transform marks = pivot.Find("StainOverlay");
        Vector3 originalPosition = marks.localPosition;
        Vector3 stagePosition = stage.position;
        object report = marks.Cast<Transform>().Select(child => new
        {
            name = child.name,
            forceOff = child.GetComponent<Renderer>().forceRenderingOff,
            bounds = child.GetComponent<Renderer>().bounds.ToString(),
            inFrustum = GeometryUtility.TestPlanesAABB(GeometryUtility.CalculateFrustumPlanes(camera), child.GetComponent<Renderer>().bounds)
        }).ToArray();
        Capture(popup, camera, "diagnostic-original.png");
        camera.useOcclusionCulling = false;
        Capture(popup, camera, "diagnostic-no-occlusion.png");
        marks.localPosition += new Vector3(0f, 0f, -0.02f);
        Capture(popup, camera, "diagnostic-depth-gap.png");
        marks.localPosition = originalPosition;
        stage.position = new Vector3(0f, 50f, 0f);
        Capture(popup, camera, "diagnostic-near-origin.png");
        stage.position = stagePosition;
        File.WriteAllText("Artifacts/Diagnostics/mirror-markings-2026-11-14/render-diagnosis.json", JsonConvert.SerializeObject(report, Formatting.Indented));
        popup.Hide();
        return report;
    }

    private static void Capture(MirrorPuzzlePopup popup, Camera camera, string name)
    {
        typeof(MirrorPuzzlePopup).GetMethod("RenderStage", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(popup, null);
        RenderTexture previous = RenderTexture.active;
        RenderTexture texture = camera.targetTexture;
        Texture2D pixels = new Texture2D(texture.width, texture.height, TextureFormat.RGBA32, false);
        RenderTexture.active = texture;
        pixels.ReadPixels(new Rect(0f, 0f, texture.width, texture.height), 0, 0);
        pixels.Apply();
        File.WriteAllBytes("Artifacts/Diagnostics/mirror-markings-2026-11-14/" + name, pixels.EncodeToPNG());
        RenderTexture.active = previous;
        Object.Destroy(pixels);
    }
}
