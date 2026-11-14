using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEditor;
using UnityEngine;

public static class ConfigureChapterTwoCollisions
{
    private const string MapPath = "Assets/04.Prefabs/Chapter02/CH02_Map.prefab";

    public static object Apply()
    {
        if (EditorApplication.isPlaying || UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty)
        {
            throw new InvalidOperationException("Expected Edit Mode and a clean active scene.");
        }
        GameObject map = PrefabUtility.LoadPrefabContents(MapPath);
        try
        {
            if (map.GetComponentsInChildren<CameraOccluder>(true).Length > 0)
            {
                throw new InvalidOperationException("Camera policies already exist. Review before reapplying.");
            }
            if (map.GetComponentsInChildren<Rigidbody>(true).Length > 0)
            {
                throw new InvalidOperationException("Review Rigidbody ownership before creating non-convex meshes.");
            }
            Transform geometry = map.transform.Find("RoomGeometry");
            Transform props = map.transform.Find("Props");
            Dictionary<Transform, Matrix4x4> transforms = map.GetComponentsInChildren<Transform>(true).ToDictionary(t => t, t => t.localToWorldMatrix);
            Dictionary<Renderer, Material[]> materials = map.GetComponentsInChildren<Renderer>(true).ToDictionary(r => r, r => r.sharedMaterials);
            Collider[] protectedColliders = geometry.GetComponentsInChildren<Collider>(true)
                .Concat(props.Cast<Transform>().Where(IsDoor).SelectMany(t => t.GetComponentsInChildren<Collider>(true))).ToArray();
            List<object> groups = new List<object>();
            ConfigureCamera(geometry, true);
            int removed = 0;
            int added = 0;
            foreach (Transform group in props)
            {
                bool door = IsDoor(group);
                bool blocks = door || group.name.StartsWith("moulding_classic_006", StringComparison.Ordinal);
                MeshFilter[] filters = group.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null).ToArray();
                if (filters.Length == 0) { continue; }
                ConfigureCamera(group, blocks);
                if (door)
                {
                    groups.Add(new { path = Path(group, map.transform), blocks, meshColliders = 0, preservedDoor = true });
                    continue;
                }
                Collider[] old = group.GetComponentsInChildren<Collider>(true);
                if (old.Any(c => c.isTrigger || !c.enabled || c.gameObject.layer != 0 || c.sharedMaterial != null))
                {
                    throw new InvalidOperationException("Review custom collision settings: " + group.name);
                }
                foreach (Collider collider in old)
                {
                    UnityEngine.Object.DestroyImmediate(collider);
                    removed++;
                }
                foreach (MeshFilter filter in filters)
                {
                    MeshCollider collider = filter.gameObject.AddComponent<MeshCollider>();
                    collider.convex = false;
                    collider.isTrigger = false;
                    collider.sharedMesh = filter.sharedMesh;
                    added++;
                }
                groups.Add(new { path = Path(group, map.transform), blocks, meshColliders = filters.Length, preservedDoor = false });
            }
            if (protectedColliders.Any(c => c == null) || transforms.Any(p => p.Key.localToWorldMatrix != p.Value) ||
                materials.Any(p => !p.Key.sharedMaterials.SequenceEqual(p.Value)))
            {
                throw new InvalidOperationException("A protected collider, transform, or renderer changed.");
            }
            if (PrefabUtility.SaveAsPrefabAsset(map, MapPath) == null) { throw new InvalidOperationException("Could not save CH02_Map."); }
            object report = new { removed, added, protectedColliders = protectedColliders.Length, groups,
                policies = map.GetComponentsInChildren<CameraOccluder>(true).Select(o => new {
                    path = Path(o.transform, map.transform), o.FadeEnabled, o.BlocksCamera, renderers = o.Renderers.Count }).ToArray(),
                colliderTypes = map.GetComponentsInChildren<Collider>(true).GroupBy(c => c.GetType().Name).Select(g => new { type = g.Key, count = g.Count() }).ToArray() };
            File.WriteAllText("Artifacts/Diagnostics/ch2-collision-camera-2026-11-14/applied.json", JsonConvert.SerializeObject(report, Formatting.Indented));
            return new { removed, added, protectedColliders = protectedColliders.Length, cameraGroups = groups.Count + 1 };
        }
        finally { PrefabUtility.UnloadPrefabContents(map); }
    }

    private static void ConfigureCamera(Transform group, bool blocks)
    {
        CameraOccluder occluder = group.gameObject.AddComponent<CameraOccluder>();
        SerializedObject settings = new SerializedObject(occluder);
        settings.FindProperty("fadeEnabled").boolValue = false;
        settings.FindProperty("cameraCollision").enumValueIndex = blocks ? 1 : 2;
        Renderer[] renderers = group.GetComponentsInChildren<Renderer>(true);
        SerializedProperty targets = settings.FindProperty("renderers");
        targets.arraySize = renderers.Length;
        for (int i = 0; i < renderers.Length; i++) { targets.GetArrayElementAtIndex(i).objectReferenceValue = renderers[i]; }
        settings.ApplyModifiedPropertiesWithoutUndo();
    }

    private static bool IsDoor(Transform t) { return t.name == "door_01"; }
    private static string Path(Transform t, Transform root) { return AnimationUtility.CalculateTransformPath(t, root); }
}
