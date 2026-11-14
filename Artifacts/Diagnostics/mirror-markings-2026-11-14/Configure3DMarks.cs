using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEditor;
using UnityEngine;

public static class Configure3DMarks
{
    private const string PopupPath = "Assets/04.Prefabs/UI/Popup/Puzzle/MirrorPuzzlePopup.prefab";
    private const string Folder = "Assets/04.Prefabs/UI/Popup/Puzzle/";

    public static object Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            throw new InvalidOperationException("Preserve user Play sessions.");
        }
        GameObject root = PrefabUtility.LoadPrefabContents(PopupPath);
        try
        {
            Transform group = root.GetComponentsInChildren<Transform>(true).First(child => child.name == "StainOverlay");
            MeshFilter originalFilter = group.GetComponent<MeshFilter>();
            MeshRenderer originalRenderer = group.GetComponent<MeshRenderer>();
            if (originalFilter == null || originalRenderer == null || group.Find("Line") != null)
            {
                throw new InvalidOperationException("Expected the original combined mark mesh once.");
            }
            Mesh source = originalFilter.sharedMesh;
            if (source.vertexCount != 8)
            {
                throw new InvalidOperationException("Expected two authored mark quads.");
            }
            AddMark(group, originalRenderer, source, 0, "Line", "MirrorLineMark.asset");
            AddMark(group, originalRenderer, source, 4, "Dot", "MirrorDotMark.asset");
            UnityEngine.Object.DestroyImmediate(originalRenderer);
            UnityEngine.Object.DestroyImmediate(originalFilter);
            PrefabUtility.SaveAsPrefabAsset(root, PopupPath);
            Material glass = AssetDatabase.LoadAssetAtPath<Material>(Folder + "MirrorIllustratedSurface.mat");
            glass.SetFloat("_SheenStrength", 0f);
            EditorUtility.SetDirty(glass);
            AssetDatabase.SaveAssets();
            object report = new
            {
                sheenStrength = glass.GetFloat("_SheenStrength"),
                groupPosition = group.localPosition.ToString(),
                groupScale = group.localScale.ToString(),
                children = group.Cast<Transform>().Select(child => new { name = child.name, position = child.localPosition.ToString(), scale = child.localScale.ToString() }).ToArray()
            };
            File.WriteAllText("Artifacts/Diagnostics/mirror-markings-2026-11-14/3d-applied.json", JsonConvert.SerializeObject(report, Formatting.Indented));
            return report;
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void AddMark(Transform group, MeshRenderer sourceRenderer, Mesh source, int start, string name, string meshName)
    {
        Vector3[] sourceVertices = source.vertices;
        Vector2[] sourceUV = source.uv;
        Vector3 center = Vector3.zero;
        for (int i = 0; i < 4; i++)
        {
            center += sourceVertices[start + i] * 0.25f;
        }
        Vector3[] vertices = new Vector3[4];
        Vector2[] uv = new Vector2[4];
        for (int i = 0; i < 4; i++)
        {
            vertices[i] = sourceVertices[start + i] - center;
            uv[i] = sourceUV[start + i];
        }
        Mesh mesh = new Mesh { name = Path.GetFileNameWithoutExtension(meshName) };
        mesh.vertices = vertices;
        mesh.uv = uv;
        mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, Folder + meshName);
        Transform mark = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)).transform;
        mark.SetParent(group, false);
        mark.gameObject.layer = group.gameObject.layer;
        mark.localPosition = center;
        mark.GetComponent<MeshFilter>().sharedMesh = mesh;
        EditorUtility.CopySerialized(sourceRenderer, mark.GetComponent<MeshRenderer>());
    }
}
