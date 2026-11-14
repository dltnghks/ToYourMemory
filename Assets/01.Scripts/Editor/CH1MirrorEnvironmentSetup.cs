using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

public static class CH1MirrorEnvironmentSetup
{
    private const string MapPath = "Assets/04.Prefabs/Chapter01/CH01_Map.prefab";
    private const string VisualsPath = "Assets/04.Prefabs/Chapter01/CH1MapVisuals.prefab";
    private const string EnvironmentPath = "Assets/04.Prefabs/UI/Popup/Puzzle/CH1MirrorEnvironment.prefab";
    private const string PopupPath = "Assets/04.Prefabs/UI/Popup/Puzzle/MirrorPuzzlePopup.prefab";

    [MenuItem("ToYourMemory/Setup/Mirror/Sync Visuals From CH01 Map", false, 620)]
    public static void Synchronize()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            throw new InvalidOperationException("Synchronize the mirror environment in Edit Mode.");
        }

        GameObject source = LoadAsset(MapPath);
        LoadAsset(VisualsPath);
        LoadAsset(EnvironmentPath);
        LoadAsset(PopupPath);
        Transform sourceMirror = source.transform.Find("Gameplay/Mirror/Visual/CH01_PROP_Mirror");
        Transform sourceHint = source.transform.Find("Props/Room_01_0528/number_187");
        if (sourceMirror == null || sourceHint == null)
        {
            throw new InvalidOperationException("CH01_Map must contain its mirror model and number_187 hint.");
        }

        Vector3 mirrorCenter = source.transform.InverseTransformPoint(sourceMirror.GetComponent<Renderer>().bounds.center);
        Vector3 hintCenter = source.transform.InverseTransformPoint(sourceHint.GetComponent<Renderer>().bounds.center);
        SynchronizeVisuals(source);
        SynchronizeEnvironment(mirrorCenter, hintCenter);
        Debug.Log("Mirror visuals synchronized from CH01_Map, including number_187. Adjust the popup cameras and glass markings to compose the hint.");
    }

    [MenuItem("ToYourMemory/Setup/Mirror/Sync Visuals From CH01 Map", true, 620)]
    private static bool CanSynchronize()
    {
        return !EditorApplication.isPlayingOrWillChangePlaymode;
    }

    private static void SynchronizeVisuals(GameObject source)
    {
        HashSet<Transform> required = new HashSet<Transform> { source.transform };
        foreach (MeshRenderer renderer in source.GetComponentsInChildren<MeshRenderer>(true))
        {
            MeshFilter filter = renderer.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null)
            {
                continue;
            }

            Transform node = renderer.transform;
            while (node != null && required.Add(node))
            {
                node = node.parent;
            }
        }

        foreach (Light light in source.GetComponentsInChildren<Light>(true))
        {
            Transform node = light.transform;
            while (node != null && required.Add(node))
            {
                node = node.parent;
            }
        }

        GameObject contents = PrefabUtility.LoadPrefabContents(VisualsPath);
        try
        {
            foreach (Transform child in contents.GetComponentsInChildren<Transform>(true))
            {
                if (PrefabUtility.IsOutermostPrefabInstanceRoot(child.gameObject))
                {
                    PrefabUtility.UnpackPrefabInstance(child.gameObject, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                }
            }

            SynchronizeNode(source.transform, contents.transform, required);
            contents.name = "CH1MapVisuals";
            SavePrefab(contents, VisualsPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    private static void SynchronizeNode(Transform source, Transform target, HashSet<Transform> required)
    {
        target.localPosition = source.localPosition;
        target.localRotation = source.localRotation;
        target.localScale = source.localScale;
        target.gameObject.SetActive(source.gameObject.activeSelf);
        target.gameObject.layer = 0;

        MeshRenderer sourceRenderer = source.GetComponent<MeshRenderer>();
        MeshFilter sourceFilter = source.GetComponent<MeshFilter>();
        Light sourceLight = source.GetComponent<Light>();
        UniversalAdditionalLightData sourceLightData = source.GetComponent<UniversalAdditionalLightData>();
        bool hasMesh = sourceRenderer != null && sourceFilter != null && sourceFilter.sharedMesh != null;
        Component[] components = target.GetComponents<Component>();
        for (int i = components.Length - 1; i >= 0; i--)
        {
            Component component = components[i];
            if (component is Transform || (hasMesh && (component is MeshRenderer || component is MeshFilter)) ||
                (sourceLight != null && component is Light) ||
                (sourceLight != null && sourceLightData != null && component is UniversalAdditionalLightData))
            {
                continue;
            }

            UnityEngine.Object.DestroyImmediate(component);
        }

        if (sourceLight != null)
        {
            Light light = target.GetComponent<Light>();
            if (light == null)
            {
                light = target.gameObject.AddComponent<Light>();
            }

            EditorUtility.CopySerialized(sourceLight, light);
            if (sourceLightData != null)
            {
                UniversalAdditionalLightData lightData = target.GetComponent<UniversalAdditionalLightData>();
                if (lightData == null)
                {
                    lightData = target.gameObject.AddComponent<UniversalAdditionalLightData>();
                }

                EditorUtility.CopySerialized(sourceLightData, lightData);
            }
        }

        if (hasMesh)
        {
            MeshFilter filter = target.GetComponent<MeshFilter>();
            if (filter == null)
            {
                filter = target.gameObject.AddComponent<MeshFilter>();
            }

            MeshRenderer renderer = target.GetComponent<MeshRenderer>();
            if (renderer == null)
            {
                renderer = target.gameObject.AddComponent<MeshRenderer>();
            }
            filter.sharedMesh = sourceFilter.sharedMesh;
            EditorUtility.CopySerialized(sourceRenderer, renderer);
            renderer.probeAnchor = null;
            renderer.lightProbeProxyVolumeOverride = null;
        }

        List<Transform> previousChildren = new List<Transform>();
        foreach (Transform child in target)
        {
            previousChildren.Add(child);
        }

        int siblingIndex = 0;
        foreach (Transform sourceChild in source)
        {
            if (!required.Contains(sourceChild))
            {
                continue;
            }

            Transform targetChild = previousChildren.Find(child => child.name == sourceChild.name);
            if (targetChild == null)
            {
                targetChild = new GameObject(sourceChild.name).transform;
                targetChild.SetParent(target, false);
            }
            else
            {
                previousChildren.Remove(targetChild);
            }

            targetChild.SetSiblingIndex(siblingIndex++);
            SynchronizeNode(sourceChild, targetChild, required);
        }

        foreach (Transform obsoleteChild in previousChildren)
        {
            UnityEngine.Object.DestroyImmediate(obsoleteChild.gameObject);
        }
    }

    private static void SynchronizeEnvironment(Vector3 mirrorCenter, Vector3 hintCenter)
    {
        GameObject contents = PrefabUtility.LoadPrefabContents(EnvironmentPath);
        try
        {
            Transform visuals = contents.transform.Find("CH1MapVisuals");
            if (visuals == null)
            {
                throw new InvalidOperationException("The mirror environment must reference CH1MapVisuals.");
            }

            HideBranch(visuals, "Gameplay/Mirror");
            HideBranch(visuals, "RoomGeometry/FrontWall");
            contents.transform.Find("MirrorSurfaceAnchor").localPosition = mirrorCenter;
            contents.transform.Find("RearWallTarget").localPosition = hintCenter;
            Light fillLight = contents.transform.Find("ReflectionFillLight").GetComponent<Light>();
            fillLight.enabled = false;
            SavePrefab(contents, EnvironmentPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    private static void HideBranch(Transform visuals, string path)
    {
        Transform branch = visuals.Find(path);
        if (branch != null)
        {
            branch.gameObject.SetActive(false);
            PrefabUtility.RecordPrefabInstancePropertyModifications(branch.gameObject);
        }
    }

    private static GameObject LoadAsset(string path)
    {
        GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (asset == null)
        {
            throw new InvalidOperationException("Required prefab is missing: " + path);
        }

        return asset;
    }

    private static void SavePrefab(GameObject contents, string path)
    {
        PrefabUtility.SaveAsPrefabAsset(contents, path, out bool saved);
        if (!saved)
        {
            throw new InvalidOperationException("Could not save prefab: " + path);
        }
    }
}
