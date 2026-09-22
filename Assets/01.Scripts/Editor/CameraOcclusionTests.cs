using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public sealed class CameraOcclusionTests
{
    private GameObject visual;
    private Renderer renderer;
    private Material source;
    private CameraOcclusionFader fader;

    [SetUp]
    public void SetUp()
    {
        visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
        renderer = visual.GetComponent<Renderer>();
        source = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        source.SetColor("_BaseColor", new Color(0.2f, 0.3f, 0.4f, 0.8f));
        renderer.sharedMaterial = source;
        fader = new CameraOcclusionFader();
    }

    [TearDown]
    public void TearDown()
    {
        fader.Dispose();
        Object.DestroyImmediate(visual);
        Object.DestroyImmediate(source);
    }

    [Test]
    public void FadeAndRelease_AreGradualAndRestoreOriginalMaterial()
    {
        HashSet<Renderer> blocked = new HashSet<Renderer> { renderer };
        fader.Tick(blocked, 0.35f, 2f, 0.12f, 0.1f);
        Material clone = renderer.sharedMaterial;
        Assert.AreNotSame(source, clone);
        Assert.That(clone.GetColor("_BaseColor").a, Is.InRange(0.28f, 0.79f));
        Assert.AreEqual(0.8f, source.GetColor("_BaseColor").a);
        float faded = clone.GetColor("_BaseColor").a;

        blocked.Clear();
        fader.Tick(blocked, 0.35f, 2f, 0.12f, 0.05f);
        Assert.LessOrEqual(clone.GetColor("_BaseColor").a, faded);
        float held = clone.GetColor("_BaseColor").a;
        fader.Tick(blocked, 0.35f, 2f, 0.12f, 0.1f);
        Assert.Greater(clone.GetColor("_BaseColor").a, held);
        for (int i = 0; i < 80; i++)
        {
            fader.Tick(blocked, 0.35f, 2f, 0.12f, 0.1f);
        }

        Assert.AreSame(source, renderer.sharedMaterial);
        Assert.IsTrue(clone == null, "Owned clone must be destroyed.");
    }

    [Test]
    public void Dispose_RestoresMaterialsAndIsIdempotent()
    {
        fader.Tick(new HashSet<Renderer> { renderer }, 0.35f, 12f, 0.12f, 0.1f);
        Material clone = renderer.sharedMaterial;
        fader.Dispose();
        fader.Dispose();
        Assert.AreSame(source, renderer.sharedMaterial);
        Assert.IsTrue(clone == null);
        Assert.AreEqual(0f, source.GetFloat("_Surface"));
    }

    [Test]
    public void Dispose_DoesNotOverwriteExternalMaterialReplacement()
    {
        fader.Tick(new HashSet<Renderer> { renderer }, 0.35f, 12f, 0.12f, 0.1f);
        Material replacement = new Material(source);
        try
        {
            renderer.sharedMaterial = replacement;
            fader.Dispose();
            Assert.AreSame(replacement, renderer.sharedMaterial);
        }
        finally
        {
            Object.DestroyImmediate(replacement);
        }
    }

    [Test]
    public void GltfMaterial_UsesBaseColorFactorWithoutChangingSource()
    {
        Shader shader = Shader.Find("Shader Graphs/glTF-pbrMetallicRoughness");
        Assert.IsNotNull(shader);
        Material gltf = new Material(shader);
        try
        {
            gltf.SetColor("baseColorFactor", new Color(1f, 1f, 1f, 0.6f));
            renderer.sharedMaterial = gltf;
            using (OcclusionMaterialState state = new OcclusionMaterialState(renderer))
            {
                state.SetOpacity(0.5f);
                Assert.AreEqual(0.3f, renderer.sharedMaterial.GetColor("baseColorFactor").a, 0.001f);
                Assert.AreEqual(0.6f, gltf.GetColor("baseColorFactor").a, 0.001f);
                Assert.AreEqual(1f, renderer.sharedMaterial.GetFloat("_Surface"));
                Assert.AreEqual(0f, renderer.sharedMaterial.GetFloat("_ZWrite"));
            }
            Assert.AreSame(gltf, renderer.sharedMaterial);
        }
        finally
        {
            renderer.sharedMaterial = source;
            Object.DestroyImmediate(gltf);
        }
    }

    [Test]
    public void ExplicitMapping_ResolvesSeparateVisualHierarchyAndDeduplicates()
    {
        GameObject proxy = new GameObject("OcclusionProxy");
        try
        {
            CameraOccluder occluder = proxy.AddComponent<CameraOccluder>();
            SerializedObject serialized = new SerializedObject(occluder);
            SerializedProperty entries = serialized.FindProperty("renderers");
            entries.arraySize = 2;
            entries.GetArrayElementAtIndex(0).objectReferenceValue = renderer;
            entries.GetArrayElementAtIndex(1).objectReferenceValue = renderer;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            HashSet<Renderer> results = new HashSet<Renderer>();
            occluder.CollectRenderers(results, null);
            Assert.AreEqual(1, results.Count);
            results.Clear();
            occluder.CollectRenderers(results, visual.transform);
            Assert.IsEmpty(results);
            serialized.FindProperty("fadeEnabled").boolValue = false;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            occluder.CollectRenderers(results, null);
            Assert.IsEmpty(results);
        }
        finally
        {
            Object.DestroyImmediate(proxy);
        }
    }

    [Test]
    public void MissingCamera_RestoresExistingFadeImmediately()
    {
        fader.Tick(new HashSet<Renderer> { renderer }, 0.35f, 12f, 0.12f, 0.1f);
        fader.Update(null, visual.transform, null, 0.25f, ~0, 0.35f, 12f, 0.12f, 0.1f);
        Assert.AreSame(source, renderer.sharedMaterial);
    }

    [Test]
    public void DestroyedRenderer_ReleasesOwnedMaterials()
    {
        fader.Tick(new HashSet<Renderer> { renderer }, 0.35f, 12f, 0.12f, 0.1f);
        Material clone = renderer.sharedMaterial;
        Object.DestroyImmediate(visual);
        fader.Tick(new HashSet<Renderer>(), 0.35f, 12f, 0.12f, 0.1f);
        Assert.IsTrue(clone == null);
    }

    [Test]
    public void PhysicsQuery_SeparateProxyAndOverlappingCameraFadeOnce()
    {
        GameObject camera = new GameObject("TestCamera");
        GameObject target = new GameObject("TestTarget");
        GameObject proxy = new GameObject("TestProxy");
        try
        {
            Vector3 origin = new Vector3(50000f, 50000f, 50000f);
            camera.transform.position = origin;
            target.transform.position = origin + Vector3.forward * 5f;
            proxy.transform.position = origin;
            proxy.AddComponent<BoxCollider>();
            proxy.AddComponent<BoxCollider>();
            CameraOccluder occluder = proxy.AddComponent<CameraOccluder>();
            SerializedObject serialized = new SerializedObject(occluder);
            SerializedProperty entries = serialized.FindProperty("renderers");
            entries.arraySize = 1;
            entries.GetArrayElementAtIndex(0).objectReferenceValue = renderer;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            Physics.SyncTransforms();

            fader.Update(camera.transform, target.transform, null, 0.25f, ~0, 0.35f, 2f, 0.12f, 0.1f);
            float expected = 0.8f * Mathf.Lerp(1f, 0.35f, 1f - Mathf.Exp(-0.2f));
            Assert.AreEqual(expected, renderer.sharedMaterial.GetColor("_BaseColor").a, 0.001f);

            proxy.transform.position = origin + Vector3.forward * 2f;
            fader.Dispose();
            Physics.SyncTransforms();
            fader.Update(camera.transform, target.transform, null, 0.25f, ~0, 0.35f, 2f, 0.12f, 0.1f);
            Assert.AreEqual(expected, renderer.sharedMaterial.GetColor("_BaseColor").a, 0.001f);
        }
        finally
        {
            Object.DestroyImmediate(camera);
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(proxy);
        }
    }

    [Test]
    public void CH1_AllCollidersHaveExplicitLocalMappingOrExclusion()
    {
        GameObject map = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/04.Prefabs/Chapter01/CH1Map.prefab");
        int excluded = 0;
        foreach (Collider collider in map.GetComponentsInChildren<Collider>(true))
        {
            CameraOccluder occluder = collider.GetComponentInParent<CameraOccluder>(true);
            Assert.IsNotNull(occluder, collider.name);
            if (!occluder.FadeEnabled)
            {
                excluded++;
                Assert.IsTrue(collider.name == "FrontBoundary" || collider.name == "CH01_BG_Floor_01_Collision");
                continue;
            }

            Assert.Greater(occluder.Renderers.Count, 0, collider.name);
            foreach (Renderer target in occluder.Renderers)
            {
                Assert.IsNotNull(target, collider.name);
                Assert.IsTrue(target.transform.IsChildOf(map.transform), collider.name);
                Assert.IsFalse(target.transform.IsChildOf(map.transform.Find("Gameplay")), collider.name);
            }
        }
        Assert.AreEqual(2, excluded);
    }
}
