using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

public class CH1MirrorEnvironmentTests
{
    private const string MapPath = "Assets/04.Prefabs/Chapter01/CH01_Map.prefab";
    private const string VisualsPath = "Assets/04.Prefabs/Chapter01/CH1MapVisuals.prefab";
    private const string EnvironmentPath = "Assets/04.Prefabs/UI/Popup/Puzzle/CH1MirrorEnvironment.prefab";

    [Test]
    public void VisualsContainSourceLightsAndWallMaterialsWithoutGameplayComponents()
    {
        GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(MapPath);
        GameObject visuals = AssetDatabase.LoadAssetAtPath<GameObject>(VisualsPath);
        Assert.That(source, Is.Not.Null);
        Assert.That(visuals, Is.Not.Null);

        Light[] sourceLights = source.GetComponentsInChildren<Light>(true);
        Assert.That(sourceLights, Is.Not.Empty);
        Assert.That(visuals.GetComponentsInChildren<Light>(true).Length, Is.EqualTo(sourceLights.Length));
        foreach (Light sourceLight in sourceLights)
        {
            string path = AnimationUtility.CalculateTransformPath(sourceLight.transform, source.transform);
            Transform node = visuals.transform.Find(path);
            Assert.That(node, Is.Not.Null, path);
            Light light = node.GetComponent<Light>();
            Assert.That(light, Is.Not.Null, path);
            Assert.That(light.enabled, Is.EqualTo(sourceLight.enabled), path);
            Assert.That(light.type, Is.EqualTo(sourceLight.type), path);
            Assert.That(light.color, Is.EqualTo(sourceLight.color), path);
            Assert.That(light.intensity, Is.EqualTo(sourceLight.intensity), path);
            Assert.That(light.range, Is.EqualTo(sourceLight.range), path);
            Assert.That(light.cullingMask, Is.EqualTo(sourceLight.cullingMask), path);
            Assert.That(light.shadows, Is.EqualTo(sourceLight.shadows), path);
            Assert.That(node.GetComponent<UniversalAdditionalLightData>() != null,
                Is.EqualTo(sourceLight.GetComponent<UniversalAdditionalLightData>() != null), path);
        }

        int walls = 0;
        foreach (MeshRenderer renderer in source.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (!renderer.name.StartsWith("CH01_BG_Wall_"))
            {
                continue;
            }

            string path = AnimationUtility.CalculateTransformPath(renderer.transform, source.transform);
            Transform node = visuals.transform.Find(path);
            Assert.That(node, Is.Not.Null, path);
            MeshRenderer copy = node.GetComponent<MeshRenderer>();
            Assert.That(copy, Is.Not.Null, path);
            CollectionAssert.AreEqual(renderer.sharedMaterials, copy.sharedMaterials, path);
            walls++;
        }

        Assert.That(walls, Is.GreaterThan(0));
        Assert.That(visuals.GetComponentsInChildren<Collider>(true), Is.Empty);
        foreach (MonoBehaviour component in visuals.GetComponentsInChildren<MonoBehaviour>(true))
        {
            Assert.That(component, Is.InstanceOf<UniversalAdditionalLightData>());
        }
    }

    [Test]
    public void EnvironmentPreservesHintAndDisablesOldFillLight()
    {
        GameObject environment = AssetDatabase.LoadAssetAtPath<GameObject>(EnvironmentPath);
        Assert.That(environment, Is.Not.Null);
        Transform hint = environment.transform.Find("CH1MapVisuals/Props/Room_01_0528/number_187");
        Assert.That(hint, Is.Not.Null);
        Assert.That(hint.localScale, Is.EqualTo(Vector3.one));
        Assert.That(environment.transform.Find("ReflectionFillLight").GetComponent<Light>().enabled, Is.False);
    }
}
