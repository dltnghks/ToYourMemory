using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEditor;
using UnityEngine;

public static class UseStairMeshes
{
    public static object Apply()
    {
        if (EditorApplication.isPlaying || UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty)
        {
            throw new InvalidOperationException("Expected stopped Editor and a clean scene.");
        }
        GameObject map = PrefabUtility.LoadPrefabContents("Assets/04.Prefabs/Chapter02/CH02_Map.prefab");
        try
        {
            Transform stairs = map.transform.Find("RoomGeometry/CH02_PROP_Stair");
            Transform railing = map.transform.Find("RoomGeometry/CH02_PROP_Stair_hoding");
            if (stairs.GetComponent<MeshCollider>() != null || railing.GetComponent<CameraOccluder>() != null)
            {
                throw new InvalidOperationException("Stair overrides already exist; review before applying twice.");
            }
            BoxCollider[] ramps = new[] { "LowerFlightRamp", "UpperFlightRamp" }
                .Select(name => stairs.Find("Collision/" + name).GetComponent<BoxCollider>()).ToArray();
            Collider[] oldRailing = railing.GetComponentsInChildren<Collider>(true);
            if (ramps.Any(c => c == null) || oldRailing.Length != 32 || oldRailing.Any(c => c is not BoxCollider))
            {
                throw new InvalidOperationException("The stair collision baseline changed.");
            }
            if (map.GetComponentsInChildren<Rigidbody>(true).Length > 0) { throw new InvalidOperationException("Review Rigidbody ownership."); }
            foreach (Collider c in ramps.Concat(oldRailing)) { UnityEngine.Object.DestroyImmediate(c); }
            foreach (Transform t in new[] { stairs, railing })
            {
                MeshCollider collider = t.gameObject.AddComponent<MeshCollider>();
                collider.sharedMesh = t.GetComponent<MeshFilter>().sharedMesh;
                collider.convex = false;
                collider.isTrigger = false;
            }
            CameraOccluder policy = railing.gameObject.AddComponent<CameraOccluder>();
            SerializedObject settings = new SerializedObject(policy);
            settings.FindProperty("cameraCollision").enumValueIndex = 2;
            settings.FindProperty("fadeEnabled").boolValue = false;
            settings.FindProperty("renderers").arraySize = 1;
            settings.FindProperty("renderers").GetArrayElementAtIndex(0).objectReferenceValue = railing.GetComponent<Renderer>();
            settings.ApplyModifiedPropertiesWithoutUndo();
            if (PrefabUtility.SaveAsPrefabAsset(map, "Assets/04.Prefabs/Chapter02/CH02_Map.prefab") == null)
            {
                throw new InvalidOperationException("Could not save map.");
            }
            object report = new { removedRamps = ramps.Length, replacedRailingBoxes = oldRailing.Length,
                addedMeshes = 2, railingBlocksCamera = policy.BlocksCamera, railingFade = policy.FadeEnabled,
                retainedLandings = new[] { "TurningLanding", "UpperLanding" },
                colliders = map.GetComponentsInChildren<Collider>(true).GroupBy(c => c.GetType().Name).Select(g => new { type = g.Key, count = g.Count() }).ToArray() };
            File.WriteAllText("Artifacts/Diagnostics/ch2-collision-camera-2026-11-14/stair-mesh-update/applied.json", JsonConvert.SerializeObject(report, Formatting.Indented));
            return report;
        }
        finally { PrefabUtility.UnloadPrefabContents(map); }
    }
}
