using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public sealed class SoftToonMaterialTests
{
    private readonly List<Object> owned = new List<Object>();
    private readonly Dictionary<string, Vector4> temporaryVectors = new Dictionary<string, Vector4>();
    private Shader shader;

    [SetUp]
    public void SetUp()
    {
        shader = AssetDatabase.LoadAssetAtPath<Shader>(ChapterSoftToonSetup.ShaderPath);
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
        Assert.That(AssetDatabase.GetDependencies(ChapterSoftToonSetup.ShaderPath),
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

    [TestCase(true, false, 0.25f, 0.8125f)]
    [TestCase(false, false, 1f, 1f)]
    [TestCase(true, true, 1f, 1f)]
    public void Lighting_ScreenSpaceOcclusionAffectsAmbientAndDirectLight_ExceptTransparentSurfaces(
        bool screenSpaceOcclusion, bool transparent, float expectedAmbient, float expectedDirect)
    {
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
        {
            Assert.Ignore("The lighting regression requires a graphics device.");
        }
        string defines = (screenSpaceOcclusion ? "#define _SCREEN_SPACE_OCCLUSION 1\n" : "") +
            (transparent ? "#define _SURFACE_TYPE_TRANSPARENT 1\n" : "");
        Shader probeShader = Own(ShaderUtil.CreateShaderAsset(@"
Shader ""Hidden/ToYourMemory/SoftToonOcclusionTest""
{
    SubShader
    {
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
" + defines + @"
            #include ""Assets/02.Art/Common/Shaders/SoftToonLighting.hlsl""
            float4 Vert(uint id : SV_VertexID) : SV_POSITION
            {
                return float4(id == 2 ? 3 : -1, id == 1 ? 3 : -1, 0, 1);
            }
            float4 Frag() : SV_Target
            {
                float3 direction, radiance, additional, ambient;
                float specular;
                MemoryToonLighting_float(0, float3(0, 0, 1), float3(0, 0, 1), float2(0.5, 0.5),
                    0.23, 0.67, 0.035, 0.52, 0, direction, radiance, additional, ambient, specular);
                return float4(ambient.r, radiance.r, 0, 1);
            }
            ENDHLSL
        }
    }
}
"));
        Assert.That(ShaderUtil.ShaderHasError(probeShader), Is.False);
        Material probe = Own(new Material(probeShader));
        Texture2D aoTexture = Own(new Texture2D(1, 1, TextureFormat.RGBAFloat, false, true));
        aoTexture.SetPixel(0, 0, new Color(0.25f, 0.25f, 0.25f, 1f));
        aoTexture.Apply();
        RenderTexture output = Own(new RenderTexture(4, 4, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear));
        output.Create();
        Texture2D pixels = Own(new Texture2D(4, 4, TextureFormat.RGBAFloat, false, true));
        RenderTexture previous = RenderTexture.active;
        bool asyncCompilation = ShaderUtil.allowAsyncCompilation;
        Texture oldTexture = Shader.GetGlobalTexture("_ScreenSpaceOcclusionTexture");
        using (CommandBuffer commands = new CommandBuffer())
        {
            try
            {
                ShaderUtil.allowAsyncCompilation = false;
                commands.SetRenderTarget(output);
                commands.ClearRenderTarget(false, true, Color.black);
                SetTemporaryVector(commands, "unity_SHAr", new Vector4(0f, 0f, 0f, 1f));
                SetTemporaryVector(commands, "unity_SHAg", new Vector4(0f, 0f, 0f, 1f));
                SetTemporaryVector(commands, "unity_SHAb", new Vector4(0f, 0f, 0f, 1f));
                foreach (string property in new[] { "unity_SHBr", "unity_SHBg", "unity_SHBb", "unity_SHC" })
                {
                    SetTemporaryVector(commands, property, Vector4.zero);
                }
                SetTemporaryVector(commands, "_AmbientOcclusionParam", new Vector4(1f, 0f, 0f, 0.25f));
                SetTemporaryVector(commands, "_MainLightColor", Vector4.one);
                SetTemporaryVector(commands, "unity_LightData", new Vector4(0f, 0f, 1f, 0f));
                commands.SetGlobalTexture("_ScreenSpaceOcclusionTexture", aoTexture);
                commands.DrawProcedural(Matrix4x4.identity, probe, 0, MeshTopology.Triangles, 3);
                commands.SetGlobalTexture("_ScreenSpaceOcclusionTexture", oldTexture);
                foreach (KeyValuePair<string, Vector4> pair in temporaryVectors)
                {
                    commands.SetGlobalVector(pair.Key, pair.Value);
                }
                Graphics.ExecuteCommandBuffer(commands);
                RenderTexture.active = output;
                pixels.ReadPixels(new Rect(0, 0, 4, 4), 0, 0);
                pixels.Apply();
                Color sample = pixels.GetPixel(2, 2);
                Assert.That(sample.r, Is.EqualTo(expectedAmbient).Within(0.002f), "Ambient SSAO");
                Assert.That(sample.g, Is.EqualTo(expectedDirect).Within(0.002f), "Direct SSAO strength");
            }
            finally
            {
                RenderTexture.active = previous;
                ShaderUtil.allowAsyncCompilation = asyncCompilation;
                Shader.SetGlobalTexture("_ScreenSpaceOcclusionTexture", oldTexture);
                foreach (KeyValuePair<string, Vector4> pair in temporaryVectors)
                {
                    Shader.SetGlobalVector(pair.Key, pair.Value);
                }
                temporaryVectors.Clear();
            }
        }
    }

    private void SetTemporaryVector(CommandBuffer commands, string property, Vector4 value)
    {
        temporaryVectors.Add(property, Shader.GetGlobalVector(property));
        commands.SetGlobalVector(property, value);
    }

    private T Own<T>(T value) where T : Object
    {
        owned.Add(value);
        return value;
    }
}
