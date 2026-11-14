using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

public static class CaptureMirrorRoom
{
    private const string Output = "Artifacts/Diagnostics/mirror-room-atmosphere-2026-11-14/";

    public static object Capture(string prefix, bool legacyAtmosphere)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            throw new InvalidOperationException("Use owned Edit Mode previews only.");
        }

        using (MirrorPuzzlePreview preview = new MirrorPuzzlePreview())
        {
            MirrorPuzzleLayoutSettings settings = preview.ReadSettings();
            preview.Render(settings, settings.InitialYaw);
            Camera reflection = Field<Camera>(preview, "reflection");
            Camera viewer = Field<Camera>(preview, "viewer");
            if (legacyAtmosphere)
            {
                reflection.GetComponent<UniversalAdditionalCameraData>().renderPostProcessing = false;
                reflection.Render();
                viewer.Render();
            }
            Write(preview.Texture, prefix + "-mirror.png");
            Write(reflection.targetTexture, prefix + "-reflection.png");
            preview.Render(settings, 6f);
            if (legacyAtmosphere)
            {
                reflection.GetComponent<UniversalAdditionalCameraData>().renderPostProcessing = false;
                reflection.Render();
                viewer.Render();
            }
            Write(preview.Texture, prefix + "-yaw6.png");
            if (!legacyAtmosphere)
            {
                CaptureChapterReference(preview, prefix);
            }

            object report = new
            {
                prefix,
                scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().path,
                sceneDirty = UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty,
                legacyAtmosphere,
                mainCamera = Camera.main != null ? Camera.main.name : null,
                lights = Field<GameObject>(preview, "environmentInstance").GetComponentsInChildren<Light>(true).Select(light => new
                {
                    path = AnimationUtility.CalculateTransformPath(light.transform, Field<GameObject>(preview, "environmentInstance").transform),
                    active = light.gameObject.activeInHierarchy && light.enabled,
                    intensity = light.intensity,
                    color = new[] { light.color.r, light.color.g, light.color.b }
                })
            };
            File.WriteAllText(Output + prefix + ".json", JsonConvert.SerializeObject(report, Formatting.Indented));
            return report;
        }
    }

    private static T Field<T>(MirrorPuzzlePreview preview, string name)
    {
        return (T)typeof(MirrorPuzzlePreview).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(preview);
    }

    private static void CaptureChapterReference(MirrorPuzzlePreview preview, string prefix)
    {
        GameObject map = GameObject.Find("CH01_Map");
        GameObject environment = Field<GameObject>(preview, "environmentInstance");
        Camera viewer = Field<Camera>(preview, "viewer");
        Camera reflection = Field<Camera>(preview, "reflection");
        Transform pivot = Field<Transform>(preview, "mirrorPivot");
        Vector3 offset = map.transform.position - environment.transform.Find("CH1MapVisuals").position;
        UnityEngine.SceneManagement.Scene ownedScene = EditorSceneManager.NewPreviewScene();
        try
        {
            GameObject owner = new GameObject("Chapter reference capture");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(owner, ownedScene);
            Camera sourceViewer = new GameObject("Viewer", typeof(Camera)).GetComponent<Camera>();
            sourceViewer.transform.SetParent(owner.transform);
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(owner, ownedScene);
            sourceViewer.enabled = false;
            sourceViewer.transform.SetPositionAndRotation(viewer.transform.position + offset, viewer.transform.rotation);
            Transform plane = new GameObject("Mirror plane").transform;
            plane.SetParent(owner.transform);
            plane.SetPositionAndRotation(pivot.position + offset, pivot.rotation);
            Camera source = new GameObject("Reflected chapter", typeof(Camera), typeof(UniversalAdditionalCameraData)).GetComponent<Camera>();
            source.transform.SetParent(owner.transform);
            source.CopyFrom(reflection);
            source.enabled = false;
            source.scene = map.scene;
            MirrorReflectionCamera.MatchAtmosphere(source, Camera.main);
            MirrorReflectionCamera.UpdatePose(sourceViewer, source, plane);
            source.Render();
            Write(source.targetTexture, prefix + "-chapter-reference-yaw6.png");
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(ownedScene);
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
