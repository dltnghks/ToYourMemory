using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEditor;
using UnityEngine;

public static class UseBlockMesh
{
    public static object Apply()
    {
        if (EditorApplication.isPlaying || UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty)
        {
            throw new InvalidOperationException("Expected stopped Editor and a clean scene.");
        }
        const string MapPath = "Assets/04.Prefabs/Chapter02/CH02_Map.prefab";
        GameObject map = PrefabUtility.LoadPrefabContents(MapPath);
        try
        {
            Transform block = map.transform.Find("RoomGeometry/CH02_PROP_Block");
            Collider[] previous = block.GetComponentsInChildren<Collider>(true);
            if (previous.Length != 1 || previous[0] is not BoxCollider ||
                previous[0].transform != block.Find("Collision") ||
                map.GetComponentsInChildren<Rigidbody>(true).Length > 0)
            {
                throw new InvalidOperationException("Block collision baseline changed.");
            }
            UnityEngine.Object.DestroyImmediate(previous[0]);
            MeshCollider collider = block.gameObject.AddComponent<MeshCollider>();
            collider.sharedMesh = block.GetComponent<MeshFilter>().sharedMesh;
            collider.convex = false;
            collider.isTrigger = false;
            CameraOccluder policy = collider.GetComponentInParent<CameraOccluder>(true);
            if (!policy.BlocksCamera || policy.FadeEnabled)
            {
                throw new InvalidOperationException("Structural camera policy changed.");
            }
            if (PrefabUtility.SaveAsPrefabAsset(map, MapPath) == null)
            {
                throw new InvalidOperationException("Could not save map.");
            }
            object report = new
            {
                removedBoxes = 1,
                addedMeshes = 1,
                policy.BlocksCamera,
                policy.FadeEnabled,
                colliders = map.GetComponentsInChildren<Collider>(true)
                    .GroupBy(c => c.GetType().Name).Select(g => new { type = g.Key, count = g.Count() }).ToArray()
            };
            File.WriteAllText("Artifacts/Diagnostics/ch2-block-grounding-2026-11-14/applied.json",
                JsonConvert.SerializeObject(report, Formatting.Indented));
            return report;
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(map);
        }
    }
}
