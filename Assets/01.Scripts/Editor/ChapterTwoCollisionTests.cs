using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public sealed class ChapterTwoCollisionTests
{
    private const string MapPath = "Assets/04.Prefabs/Chapter02/CH02_Map.prefab";

    [Test]
    public void Props_UseTheirVisualMeshesAndExplicitCameraPolicies()
    {
        GameObject map = AssetDatabase.LoadAssetAtPath<GameObject>(MapPath);
        Transform props = map.transform.Find("Props");
        foreach (Transform group in props)
        {
            MeshFilter[] meshes = group.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null).ToArray();
            if (meshes.Length == 0) { continue; }
            bool blocks = group.name == "door_01" || group.name.StartsWith("moulding_classic_006", System.StringComparison.Ordinal);
            CameraOccluder policy = group.GetComponent<CameraOccluder>();
            Assert.That(policy, Is.Not.Null, group.name);
            Assert.That(policy.FadeEnabled, Is.False, group.name);
            Assert.That(policy.BlocksCamera, Is.EqualTo(blocks), group.name);
            Assert.That(new SerializedObject(policy).FindProperty("cameraCollision").enumValueIndex, Is.EqualTo(blocks ? 1 : 2));
            CollectionAssert.AreEquivalent(group.GetComponentsInChildren<Renderer>(true), policy.Renderers);
            if (group.name == "door_01") { continue; }
            foreach (MeshFilter visual in meshes)
            {
                Collider[] colliders = visual.GetComponents<Collider>();
                Assert.That(colliders.Length, Is.EqualTo(1), visual.name);
                Assert.That(colliders[0], Is.TypeOf<MeshCollider>(), visual.name);
                MeshCollider mesh = (MeshCollider)colliders[0];
                Assert.That(mesh.sharedMesh, Is.SameAs(visual.sharedMesh), visual.name);
                Assert.That(mesh.convex || mesh.isTrigger || !mesh.enabled, Is.False, visual.name);
                Assert.That(mesh.attachedRigidbody, Is.Null, visual.name);
            }
            Assert.That(group.GetComponentsInChildren<Collider>(true).Length, Is.EqualTo(meshes.Length), group.name);
        }
    }

    [Test]
    public void StructureAndDoors_BlockCameraWithoutFading_AndStairsUseTheirMesh()
    {
        GameObject map = AssetDatabase.LoadAssetAtPath<GameObject>(MapPath);
        Transform railing = map.transform.Find("RoomGeometry/CH02_PROP_Stair_hoding");
        List<Collider> structural = map.transform.Find("RoomGeometry").GetComponentsInChildren<Collider>(true)
            .Where(c => !c.transform.IsChildOf(railing)).ToList();
        foreach (Transform group in map.transform.Find("Props"))
        {
            if (group.name == "door_01") { structural.AddRange(group.GetComponentsInChildren<Collider>(true)); }
        }
        Assert.That(structural.Count, Is.EqualTo(51));
        foreach (Collider collider in structural)
        {
            CameraOccluder policy = collider.GetComponentInParent<CameraOccluder>(true);
            Assert.That(policy, Is.Not.Null, collider.name);
            Assert.That(policy.BlocksCamera, Is.True, collider.name);
            Assert.That(policy.FadeEnabled, Is.False, collider.name);
            Assert.That(new SerializedObject(policy).FindProperty("cameraCollision").enumValueIndex, Is.EqualTo(1));
        }
        Transform stairs = map.transform.Find("RoomGeometry/CH02_PROP_Stair");
        MeshCollider stairMesh = stairs.GetComponent<MeshCollider>();
        Assert.That(stairMesh, Is.Not.Null);
        Assert.That(stairMesh.sharedMesh, Is.SameAs(stairs.GetComponent<MeshFilter>().sharedMesh));
        Assert.That(stairMesh.enabled && !stairMesh.convex && !stairMesh.isTrigger, Is.True);
        foreach (string name in new[] { "LowerFlightRamp", "UpperFlightRamp" })
        {
            Assert.That(stairs.Find("Collision/" + name).GetComponent<Collider>(), Is.Null, name);
        }
        foreach (string name in new[] { "TurningLanding", "UpperLanding" })
        {
            BoxCollider collider = stairs.Find("Collision/" + name).GetComponent<BoxCollider>();
            Assert.That(collider != null && collider.enabled && !collider.isTrigger, Is.True, name);
        }
    }

    [Test]
    public void StairRailing_UsesItsVisualMeshAndIgnoresCameraWithoutFading()
    {
        GameObject map = AssetDatabase.LoadAssetAtPath<GameObject>(MapPath);
        Transform railing = map.transform.Find("RoomGeometry/CH02_PROP_Stair_hoding");
        Collider[] colliders = railing.GetComponentsInChildren<Collider>(true);
        Assert.That(colliders.Length, Is.EqualTo(1));
        Assert.That(colliders[0], Is.TypeOf<MeshCollider>());
        MeshCollider mesh = (MeshCollider)colliders[0];
        Assert.That(mesh.sharedMesh, Is.SameAs(railing.GetComponent<MeshFilter>().sharedMesh));
        Assert.That(mesh.enabled && !mesh.convex && !mesh.isTrigger, Is.True);
        CameraOccluder policy = mesh.GetComponentInParent<CameraOccluder>(true);
        Assert.That(policy.transform, Is.SameAs(railing));
        Assert.That(policy.BlocksCamera || policy.FadeEnabled, Is.False);
        Assert.That(new SerializedObject(policy).FindProperty("cameraCollision").enumValueIndex, Is.EqualTo(2));
        CollectionAssert.AreEquivalent(railing.GetComponentsInChildren<Renderer>(true), policy.Renderers);
    }

    [Test]
    public void StairBlock_CollisionFollowsTheLowerWalkingSurface()
    {
        UnityEngine.SceneManagement.Scene scene = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
        try
        {
            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(MapPath);
            GameObject map = (GameObject)PrefabUtility.InstantiatePrefab(source, scene);
            Transform block = map.transform.Find("RoomGeometry/CH02_PROP_Block");
            Collider[] colliders = block.GetComponentsInChildren<Collider>(true);
            Assert.That(colliders.Length, Is.EqualTo(1));
            Assert.That(colliders[0], Is.TypeOf<MeshCollider>());
            MeshCollider collider = (MeshCollider)colliders[0];
            Assert.That(collider.sharedMesh, Is.SameAs(block.GetComponent<MeshFilter>().sharedMesh));
            Assert.That(collider.enabled && !collider.convex && !collider.isTrigger, Is.True);
            Assert.That(collider.attachedRigidbody, Is.Null);
            Physics.SyncTransforms();
            Bounds bounds = block.GetComponent<Renderer>().bounds;
            Vector3 origin = new Vector3(Mathf.Lerp(bounds.min.x, bounds.max.x, 2f / 3f),
                bounds.max.y + 0.25f, Mathf.Lerp(bounds.min.z, bounds.max.z, 0.5f));
            Assert.That(collider.Raycast(new Ray(origin, Vector3.down), out RaycastHit hit,
                bounds.size.y + 0.5f), Is.True);
            Assert.That(hit.normal.y, Is.GreaterThan(0.99f));
            Assert.That(bounds.max.y - hit.point.y, Is.GreaterThan(bounds.size.y * 0.4f),
                "The lower boards must not inherit the height of the tallest board.");
            CameraOccluder policy = collider.GetComponentInParent<CameraOccluder>(true);
            Assert.That(policy.BlocksCamera, Is.True);
            Assert.That(policy.FadeEnabled, Is.False);
        }
        finally
        {
            UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);
        }
    }

    [Test]
    public void MeshProp_RemainsAPhysicalObstacleWhileExcludedFromCameraAndFade()
    {
        GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(MapPath);
        Transform visual = source.transform.Find("Props/child_stool_02_mesh");
        GameObject sample = Object.Instantiate(visual.gameObject);
        CameraOcclusionFader fader = new CameraOcclusionFader();
        try
        {
            sample.transform.position = new Vector3(12000f, 12000f, 12000f);
            sample.transform.rotation = Quaternion.identity;
            sample.transform.localScale = Vector3.one;
            CameraOccluder policy = sample.GetComponent<CameraOccluder>();
            MeshCollider collider = sample.GetComponent<MeshCollider>();
            Renderer renderer = sample.GetComponent<Renderer>();
            Material[] originals = renderer.sharedMaterials;
            Physics.SyncTransforms();
            Vector3 origin = collider.bounds.center + Vector3.up * (collider.bounds.extents.y + 1f);
            Assert.That(Physics.Raycast(origin, Vector3.down, out RaycastHit hit, collider.bounds.size.y + 2f), Is.True);
            Assert.That(hit.collider, Is.SameAs(collider));
            Assert.That(policy.BlocksCamera, Is.False);
            HashSet<Renderer> faded = new HashSet<Renderer>();
            policy.CollectRenderers(faded, null);
            Assert.That(faded, Is.Empty);
            fader.Tick(faded, 0.35f, 12f, 0.12f, 1f);
            CollectionAssert.AreEqual(originals, renderer.sharedMaterials);
        }
        finally
        {
            fader.Dispose();
            Object.DestroyImmediate(sample);
        }
    }
}
