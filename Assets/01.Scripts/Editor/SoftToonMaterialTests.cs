using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public sealed class SoftToonMaterialTests
{
    private readonly List<Object> owned = new List<Object>();
    private Shader shader;

    [SetUp]
    public void SetUp()
    {
        shader = AssetDatabase.LoadAssetAtPath<Shader>(SoftToonExampleBuilder.ShaderPath);
        Assert.That(shader, Is.Not.Null);
        Assert.That(ShaderUtil.ShaderHasError(shader), Is.False);
    }

    [TearDown]
    public void TearDown()
    {
        for (int i = owned.Count - 1; i >= 0; i--) { Object.DestroyImmediate(owned[i]); }
        owned.Clear();
    }

    [Test]
    public void Conversion_PreservesTextureCoordinatesTintAndEmission_WithoutChangingSource()
    {
        Material source = Own(new Material(Shader.Find("Universal Render Pipeline/Lit")));
        Texture2D texture = Own(new Texture2D(2, 2));
        Color tint = new Color(0.3f, 0.6f, 0.8f, 1f);
        Color emission = new Color(2f, 1f, 0.5f, 1f);
        source.SetTexture("_BaseMap", texture);
        source.SetTextureScale("_BaseMap", new Vector2(0.7f, 0.8f));
        source.SetTextureOffset("_BaseMap", new Vector2(0.1f, 0.2f));
        source.SetColor("_BaseColor", tint);
        source.SetColor("_EmissionColor", emission);
        source.EnableKeyword("_EMISSION");
        Material result = Own(SoftToonMaterialConverter.Create(source, shader));
        Assert.That(result.GetTexture("_BaseMap"), Is.SameAs(texture));
        Assert.That(result.GetTextureScale("_BaseMap"), Is.EqualTo(new Vector2(0.7f, 0.8f)));
        Assert.That(result.GetTextureOffset("_BaseMap"), Is.EqualTo(new Vector2(0.1f, 0.2f)));
        Assert.That(Vector4.Distance(result.GetColor("_BaseColor"), tint), Is.LessThan(0.00001f));
        Assert.That(Vector4.Distance(result.GetColor("_EmissionColor"), emission), Is.LessThan(0.00001f));
        Assert.That(source.shader.name, Is.EqualTo("Universal Render Pipeline/Lit"));
        Assert.That(Vector4.Distance(source.GetColor("_BaseColor"), tint), Is.LessThan(0.00001f));
    }

    [Test]
    public void GltfWithoutEmissionTexture_DoesNotBecomeSelfIlluminated()
    {
        Material source = Own(new Material(Shader.Find("Shader Graphs/glTF-pbrMetallicRoughness")));
        Texture2D texture = Own(new Texture2D(2, 2));
        source.SetTexture("baseColorTexture", texture);
        source.SetColor("baseColorFactor", new Color(0.4f, 0.5f, 0.6f, 1f));
        source.SetTexture("emissiveTexture", null);
        source.SetColor("emissiveFactor", Color.white);
        Material result = Own(SoftToonMaterialConverter.Create(source, shader));
        Assert.That(result.GetTexture("_BaseMap"), Is.SameAs(texture));
        Assert.That(Vector4.Distance(result.GetColor("_BaseColor"), source.GetColor("baseColorFactor")), Is.LessThan(0.00001f));
        Assert.That(result.GetColor("_EmissionColor").maxColorComponent, Is.Zero);
    }

    [Test]
    public void TransparentAndUnlitMaterials_AreExcluded()
    {
        Material glass = Own(new Material(Shader.Find("Universal Render Pipeline/Lit")));
        glass.SetFloat("_Surface", 1f);
        Assert.That(SoftToonMaterialConverter.CanConvert(glass, out string glassReason), Is.False);
        Assert.That(glassReason, Is.EqualTo("Transparent"));
        Material unlit = Own(new Material(Shader.Find("Universal Render Pipeline/Unlit")));
        Assert.That(SoftToonMaterialConverter.CanConvert(unlit, out string reason), Is.False);
        Assert.That(reason, Is.EqualTo("Custom or unlit shader"));
    }

    [Test]
    public void CustomGltfUvRotation_IsPreservedByExcludingTheMaterial()
    {
        Material source = Own(new Material(Shader.Find("Shader Graphs/glTF-pbrMetallicRoughness")));
        source.SetVector("baseColorTexture_Rotation", new Vector4(0.2f, 0.3f, 0f, 0f));
        Assert.That(SoftToonMaterialConverter.CanConvert(source, out string reason), Is.False);
        Assert.That(reason, Is.EqualTo("Custom UV set or rotation"));
    }

    [Test]
    public void Graph_ProvidesLightingIncludeAndCameraCompatiblePasses()
    {
        Assert.That(AssetDatabase.GetDependencies(SoftToonExampleBuilder.ShaderPath),
            Does.Contain("Assets/02.Art/Common/Shaders/SoftToonLighting.hlsl"));
        Material material = Own(new Material(shader));
        foreach (string property in new[] { "_BaseColor", "_Surface", "_SrcBlend", "_DstBlend", "_ZWrite", "_AlphaClip", "_Cutoff" })
        {
            Assert.That(material.HasProperty(property), Is.True, property);
        }
        foreach (string pass in new[] { "ShadowCaster", "DepthOnly", "DepthNormalsOnly" })
        {
            Assert.That(material.FindPass(pass), Is.GreaterThanOrEqualTo(0), pass);
        }
    }

    [Test]
    public void SwitchingToGraph_PreservesSavedToonProperties()
    {
        Shader codeShader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/02.Art/Common/Shaders/SoftToon.shader");
        Material material = Own(new Material(codeShader));
        Texture2D texture = Own(new Texture2D(2, 2));
        material.SetTexture("_BaseMap", texture);
        material.SetTextureScale("_BaseMap", new Vector2(0.6f, 0.7f));
        material.SetTextureOffset("_BaseMap", new Vector2(0.2f, 0.3f));
        material.SetFloat("_BandSoftness", 0.1f);
        material.SetFloat("_OcclusionChannel", 0f);
        Color tint = new Color(0.2f, 0.4f, 0.8f, 1f);
        material.SetColor("_BaseColor", tint);
        material.shader = shader;
        Assert.That(material.GetTexture("_BaseMap"), Is.SameAs(texture));
        Assert.That(material.GetTextureScale("_BaseMap"), Is.EqualTo(new Vector2(0.6f, 0.7f)));
        Assert.That(material.GetTextureOffset("_BaseMap"), Is.EqualTo(new Vector2(0.2f, 0.3f)));
        Assert.That(material.GetFloat("_BandSoftness"), Is.EqualTo(0.1f));
        Assert.That(material.GetFloat("_OcclusionChannel"), Is.Zero);
        Assert.That(Vector4.Distance(material.GetColor("_BaseColor"), tint), Is.LessThan(0.00001f));
    }

    [Test]
    public void CameraOcclusion_CanFadeAndRestoreSoftToon_WithoutChangingSource()
    {
        GameObject target = Own(new GameObject("SoftToonFadeTest"));
        MeshRenderer renderer = target.AddComponent<MeshRenderer>();
        Material source = Own(new Material(shader));
        renderer.sharedMaterial = source;
        using (OcclusionMaterialState state = new OcclusionMaterialState(renderer))
        {
            state.SetOpacity(0.25f);
            Material instance = renderer.sharedMaterial;
            Assert.That(instance, Is.Not.SameAs(source));
            Assert.That(instance.GetColor("_BaseColor").a, Is.EqualTo(0.25f).Within(0.001f));
            Assert.That(instance.GetFloat("_Surface"), Is.EqualTo(1f));
            Assert.That(instance.GetFloat("_ZWrite"), Is.Zero);
            Assert.That(instance.GetFloat("_SrcBlend"), Is.EqualTo((float)BlendMode.SrcAlpha));
            Assert.That(instance.GetFloat("_DstBlend"), Is.EqualTo((float)BlendMode.OneMinusSrcAlpha));
            Assert.That(source.GetColor("_BaseColor").a, Is.EqualTo(1f));
        }
        Assert.That(renderer.sharedMaterial, Is.SameAs(source));
    }

    private T Own<T>(T value) where T : Object
    {
        owned.Add(value);
        return value;
    }
}
