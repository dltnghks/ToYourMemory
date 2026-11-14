using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Newtonsoft.Json;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

public static class ApplyMirrorRoomAtmosphere
{
    private const string Output = "Artifacts/Diagnostics/mirror-room-atmosphere-2026-11-14/";
    private const string EnvironmentPath = "Assets/04.Prefabs/UI/Popup/Puzzle/CH1MirrorEnvironment.prefab";
    private const string PopupPath = "Assets/04.Prefabs/UI/Popup/Puzzle/MirrorPuzzlePopup.prefab";

    public static object Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            throw new InvalidOperationException("Preserve user Play sessions.");
        }

        string[] protectedPaths = { "Assets/00.Scenes/Chap_01.unity", "Assets/04.Prefabs/Chapter01/CH01_Map.prefab" };
        string[] hashes = protectedPaths.Select(Hash).ToArray();
        GameObject environment = AssetDatabase.LoadAssetAtPath<GameObject>(EnvironmentPath);
        string[] hiddenPaths = environment.GetComponentsInChildren<Transform>(true).Where(child => !child.gameObject.activeSelf)
            .Select(child => AnimationUtility.CalculateTransformPath(child, environment.transform)).ToArray();
        Transform hint = environment.transform.Find("CH1MapVisuals/Props/Room_01_0528/number_187");
        Vector3 hintPosition = hint.localPosition;
        Quaternion hintRotation = hint.localRotation;
        Vector3 hintScale = hint.localScale;
        GameObject popupAsset = AssetDatabase.LoadAssetAtPath<GameObject>(PopupPath);
        Camera originalCamera = popupAsset.GetComponentsInChildren<Camera>(true).First(camera => camera.name == "MirrorStageCamera");
        Vector3 cameraPosition = originalCamera.transform.localPosition;
        float cameraSize = originalCamera.orthographicSize;

        CH1MirrorEnvironmentSetup.Synchronize();
        GameObject popup = PrefabUtility.LoadPrefabContents(PopupPath);
        try
        {
            Camera reflection = popup.GetComponentsInChildren<Camera>(true).First(camera => camera.name == "MirrorReflectionCamera");
            UniversalAdditionalCameraData data = reflection.GetComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.volumeLayerMask = 1;
            PrefabUtility.SaveAsPrefabAsset(popup, PopupPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(popup);
        }
        AssetDatabase.SaveAssets();

        environment = AssetDatabase.LoadAssetAtPath<GameObject>(EnvironmentPath);
        hint = environment.transform.Find("CH1MapVisuals/Props/Room_01_0528/number_187");
        popupAsset = AssetDatabase.LoadAssetAtPath<GameObject>(PopupPath);
        Camera finalCamera = popupAsset.GetComponentsInChildren<Camera>(true).First(camera => camera.name == "MirrorStageCamera");
        bool hiddenPreserved = hiddenPaths.All(path => environment.transform.Find(path) != null && !environment.transform.Find(path).gameObject.activeSelf);
        bool hintPreserved = hint.localPosition == hintPosition && hint.localRotation == hintRotation && hint.localScale == hintScale;
        bool framingPreserved = finalCamera.transform.localPosition == cameraPosition && finalCamera.orthographicSize == cameraSize;
        bool sourcesUnchanged = protectedPaths.Select(Hash).SequenceEqual(hashes);
        object report = new
        {
            sourceMapAndSceneUnchanged = sourcesUnchanged,
            hiddenObjectCount = hiddenPaths.Length,
            hiddenPreserved,
            hintPreserved,
            framingPreserved,
            sourceLights = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/04.Prefabs/Chapter01/CH01_Map.prefab").GetComponentsInChildren<Light>(true).Length,
            reflectionLights = environment.transform.Find("CH1MapVisuals").GetComponentsInChildren<Light>(true).Length,
            passed = sourcesUnchanged && hiddenPreserved && hintPreserved && framingPreserved
        };
        File.WriteAllText(Output + "apply.json", JsonConvert.SerializeObject(report, Formatting.Indented));
        if (!sourcesUnchanged || !hiddenPreserved || !hintPreserved || !framingPreserved)
        {
            throw new InvalidOperationException("Mirror room preservation checks failed. See apply.json.");
        }
        return report;
    }

    private static string Hash(string path)
    {
        using (SHA256 hash = SHA256.Create())
        {
            return BitConverter.ToString(hash.ComputeHash(File.ReadAllBytes(path)));
        }
    }
}
