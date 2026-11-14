using System;
using System.IO;
using System.Reflection;
using Newtonsoft.Json;
using UnityEditor;
using UnityEngine;

public static class VerifyCameraPolicy
{
    public static object Run()
    {
        if (!Application.isPlaying) { throw new InvalidOperationException("Run in the agent-owned Play session."); }
        CameraMinimumDistanceResolver resolver = UnityEngine.Object.FindAnyObjectByType<CameraMinimumDistanceResolver>();
        GameObject map = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/04.Prefabs/Chapter02/CH02_Map.prefab");
        GameObject sample = UnityEngine.Object.Instantiate(map.transform.Find("Props/child_stool_02_mesh").gameObject);
        GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        GameObject eye = new GameObject("CameraPolicyProbe");
        GameObject target = new GameObject("CameraPolicyTarget");
        CameraOcclusionFader fader = new CameraOcclusionFader();
        try
        {
            sample.transform.position = new Vector3(11000f, 11000f, 11000f);
            sample.transform.rotation = Quaternion.identity;
            sample.transform.localScale = Vector3.one;
            Physics.SyncTransforms();
            MeshCollider mesh = sample.GetComponent<MeshCollider>();
            Bounds bounds = mesh.bounds;
            wall.transform.position = bounds.center - Vector3.up * (bounds.extents.y + 0.4f);
            wall.transform.localScale = new Vector3(2f, 0.1f, 2f);
            CameraOccluder policy = wall.AddComponent<CameraOccluder>();
            SerializedObject settings = new SerializedObject(policy);
            settings.FindProperty("fadeEnabled").boolValue = false;
            settings.FindProperty("cameraCollision").enumValueIndex = 1;
            settings.ApplyModifiedPropertiesWithoutUndo();
            eye.transform.position = bounds.center + Vector3.up * (bounds.extents.y + 0.5f);
            target.transform.position = wall.transform.position + Vector3.down;
            Physics.SyncTransforms();
            bool physicalHit = Physics.Raycast(eye.transform.position, Vector3.down, out RaycastHit physical, 3f) && physical.collider == mesh;
            object[] args = { eye.transform.position, Vector3.down, 3f, default(RaycastHit) };
            bool blocked = (bool)typeof(CameraMinimumDistanceResolver).GetMethod("TryGetBlockingHit", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(resolver, args);
            RaycastHit cameraHit = (RaycastHit)args[3];
            Material[] sourceMaterials = sample.GetComponent<Renderer>().sharedMaterials;
            fader.Update(eye.transform, target.transform, null, 0.05f, ~0, 0.35f, 12f, 0f, 1f);
            bool untouched = System.Linq.Enumerable.SequenceEqual(sourceMaterials, sample.GetComponent<Renderer>().sharedMaterials);
            object result = new { physicalMeshHit = physicalHit, cameraIgnoredMeshAndHitBlock = blocked && cameraHit.collider == wall.GetComponent<Collider>(),
                noFadeMaterialSwap = untouched };
            if (!physicalHit || !blocked || cameraHit.collider != wall.GetComponent<Collider>() || !untouched)
            {
                throw new InvalidOperationException(JsonConvert.SerializeObject(result));
            }
            File.WriteAllText("Artifacts/Diagnostics/ch2-collision-camera-2026-11-14/play-camera-policy.json", JsonConvert.SerializeObject(result, Formatting.Indented));
            return result;
        }
        finally
        {
            fader.Dispose();
            UnityEngine.Object.DestroyImmediate(sample);
            UnityEngine.Object.DestroyImmediate(wall);
            UnityEngine.Object.DestroyImmediate(eye);
            UnityEngine.Object.DestroyImmediate(target);
        }
    }
}
