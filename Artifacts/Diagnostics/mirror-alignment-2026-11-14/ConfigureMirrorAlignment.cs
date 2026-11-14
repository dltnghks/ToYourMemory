using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEditor;
using UnityEngine;

public static class ConfigureMirrorAlignment
{
    private const string PrefabPath = "Assets/04.Prefabs/UI/Popup/Puzzle/MirrorPuzzlePopup.prefab";
    private const string MeshPath = "Assets/04.Prefabs/UI/Popup/Puzzle/MirrorAlignedMarkOverlay.asset";
    private const string Output = "Artifacts/Diagnostics/mirror-alignment-2026-11-14/";

    public static object Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            throw new InvalidOperationException("Stop Play before updating mirror framing.");
        }

        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            Transform[] children = root.GetComponentsInChildren<Transform>(true);
            Camera camera = children.First(child => child.name == "MirrorStageCamera").GetComponent<Camera>();
            Transform background = children.First(child => child.name == "MirrorArtworkBackground");
            Transform overlay = children.First(child => child.name == "StainOverlay");
            MeshFilter filter = overlay.GetComponent<MeshFilter>();
            string sourceMesh = AssetDatabase.GetAssetPath(filter.sharedMesh);

            Vector3[] vertices = new Vector3[8];
            Vector2[] uv = new Vector2[8];
            // Preserve the original colored marks while matching each mark's 2D artwork bounds.
            AddQuad(vertices, uv, 0, new Rect(1186f, 675f, 30f, 38f), new Rect(632f, 367f, 25f, 27f));
            AddQuad(vertices, uv, 4, new Rect(1229f, 706f, 52f, 52f), new Rect(665f, 409f, 30f, 30f));

            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
            bool created = mesh == null;
            if (created)
            {
                mesh = new Mesh();
                mesh.name = "MirrorAlignedMarkOverlay";
            }
            mesh.Clear();
            mesh.vertices = vertices;
            mesh.uv = uv;
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3, 4, 5, 6, 4, 6, 7 };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            if (created)
            {
                AssetDatabase.CreateAsset(mesh, MeshPath);
            }
            else
            {
                EditorUtility.SetDirty(mesh);
            }

            camera.orthographicSize = 2.086f;
            background.localScale = Vector3.one;
            filter.sharedMesh = mesh;
            overlay.localPosition = new Vector3(0f, 0f, -0.161f);
            overlay.localRotation = Quaternion.identity;
            overlay.localScale = Vector3.one;
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            AssetDatabase.SaveAssets();

            object report = new
            {
                orthographicSize = camera.orthographicSize,
                backgroundScale = new[] { background.localScale.x, background.localScale.y, background.localScale.z },
                originalMarkMesh = sourceMesh,
                markMesh = MeshPath,
                markMaterial = AssetDatabase.GetAssetPath(overlay.GetComponent<Renderer>().sharedMaterial),
                sourceTextureSize = new[] { 1920, 1080 },
                artworkSize = new[] { 1050, 730 },
                lineArtworkRect = new[] { 632, 367, 25, 27 },
                dotArtworkRect = new[] { 665, 409, 30, 30 }
            };
            File.WriteAllText(Output + "applied.json", JsonConvert.SerializeObject(report, Formatting.Indented));
            return report;
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void AddQuad(Vector3[] vertices, Vector2[] uv, int start, Rect source, Rect artwork)
    {
        vertices[start] = ArtworkPoint(artwork.xMin, artwork.yMin);
        vertices[start + 1] = ArtworkPoint(artwork.xMax, artwork.yMin);
        vertices[start + 2] = ArtworkPoint(artwork.xMax, artwork.yMax);
        vertices[start + 3] = ArtworkPoint(artwork.xMin, artwork.yMax);
        uv[start] = TexturePoint(source.xMin, source.yMin);
        uv[start + 1] = TexturePoint(source.xMax, source.yMin);
        uv[start + 2] = TexturePoint(source.xMax, source.yMax);
        uv[start + 3] = TexturePoint(source.xMin, source.yMax);
    }

    private static Vector3 ArtworkPoint(float x, float y)
    {
        return new Vector3((x / 1050f - 0.5f) * 6f, (0.5f - y / 730f) * 4.172f, 0f);
    }

    private static Vector2 TexturePoint(float x, float y)
    {
        return new Vector2(x / 1920f, 1f - y / 1080f);
    }
}
