using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

public sealed class ItemAcquiredPopupVfxTests
{
    private GameObject root;
    private GameObject sourcePrefab;
    private UIParticleEffect effect;
    private ParticleSystemRenderer authoredRenderer;
    private Material compositeMaterial;

    [SetUp]
    public void SetUp()
    {
        Shader compositeShader = Shader.Find("ToYourMemory/UI/ParticleCameraComposite");
        Assert.That(compositeShader, Is.Not.Null);
        compositeMaterial = new Material(compositeShader);

        GameObject original = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/Lana Studio/Hyper Casual FX/Prefabs/Flash/Flash_ellow.prefab");
        Assert.That(original, Is.Not.Null);
        Material originalMaterial = original.GetComponent<ParticleSystemRenderer>().sharedMaterial;
        Assert.That(originalMaterial, Is.Not.Null);

        sourcePrefab = new GameObject("Authored UI Particle Source");
        sourcePrefab.SetActive(false);
        ParticleSystem system = sourcePrefab.AddComponent<ParticleSystem>();
        ParticleSystem.MainModule main = system.main;
        main.playOnAwake = false;
        main.loop = true;
        main.startLifetime = 1f;
        main.startSpeed = 0f;
        main.maxParticles = 16;
        authoredRenderer = sourcePrefab.GetComponent<ParticleSystemRenderer>();
        authoredRenderer.sharedMaterial = originalMaterial;
        authoredRenderer.renderMode = ParticleSystemRenderMode.Stretch;
        authoredRenderer.lengthScale = 1.37f;
        authoredRenderer.velocityScale = 0.23f;
        authoredRenderer.cameraVelocityScale = 0.11f;
        authoredRenderer.sortingOrder = 17;

        root = new GameObject("UIParticleCameraTests", typeof(RectTransform), typeof(Canvas));
        root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        GameObject effectObject = new GameObject("ParticleEffect", typeof(RectTransform));
        effectObject.transform.SetParent(root.transform, false);
        effect = effectObject.AddComponent<UIParticleEffect>();
        effect.Configure(sourcePrefab, compositeMaterial, 28f, 0f, 256);
    }

    [TearDown]
    public void TearDown()
    {
        if (effect != null)
        {
            effect.Stop();
        }

        Object.DestroyImmediate(root);
        Object.DestroyImmediate(sourcePrefab);
        Object.DestroyImmediate(compositeMaterial);
    }

    [Test]
    public void NativeParticleSource_PreservesOriginalMaterialAndStretchedBillboardSettings()
    {
        Assert.That(CreateResources(), Is.True);
        GameObject source = RuntimeField<GameObject>("sourceInstance");
        Assert.That(source, Is.Not.Null);
        Assert.That(source, Is.Not.SameAs(sourcePrefab));
        ParticleSystemRenderer renderer = source.GetComponent<ParticleSystemRenderer>();

        Assert.That(renderer.sharedMaterial, Is.SameAs(authoredRenderer.sharedMaterial));
        Assert.That(renderer.renderMode, Is.EqualTo(ParticleSystemRenderMode.Stretch));
        Assert.That(renderer.lengthScale, Is.EqualTo(1.37f).Within(0.0001f));
        Assert.That(renderer.velocityScale, Is.EqualTo(0.23f).Within(0.0001f));
        Assert.That(renderer.cameraVelocityScale, Is.EqualTo(0.11f).Within(0.0001f));
        Assert.That(renderer.sortingOrder, Is.EqualTo(17));
        Assert.That(authoredRenderer.sharedMaterial.shader.name, Is.EqualTo("Mobile/Particles/Alpha Blended"));
        Assert.That(source.GetComponent<ParticleSystem>().main.useUnscaledTime, Is.True);
    }

    [Test]
    public void CameraOutput_UsesTwoOwnedTexturesAndDoesNotBlockPopupInput()
    {
        Assert.That(CreateResources(), Is.True);
        Camera camera = RuntimeField<Camera>("renderCamera");
        RenderTexture black = RuntimeField<RenderTexture>("blackTexture");
        RenderTexture white = RuntimeField<RenderTexture>("whiteTexture");
        UnityEngine.UI.RawImage image = RuntimeField<UnityEngine.UI.RawImage>("outputImage");
        Material material = RuntimeField<Material>("outputMaterial");

        Assert.That(camera, Is.Not.Null);
        Assert.That(camera.enabled, Is.False);
        Assert.That(black, Is.Not.Null);
        Assert.That(white, Is.Not.Null);
        Assert.That(black, Is.Not.SameAs(white));
        Assert.That(black.width, Is.EqualTo(256));
        Assert.That(black.height, Is.EqualTo(256));
        Assert.That(white.width, Is.EqualTo(256));
        Assert.That(white.height, Is.EqualTo(256));
        Assert.That(black.IsCreated(), Is.True);
        Assert.That(white.IsCreated(), Is.True);
        Assert.That(image, Is.Not.Null);
        Assert.That(image.raycastTarget, Is.False);
        Assert.That(image.rectTransform.IsChildOf(effect.transform), Is.True);
        Assert.That(image.texture, Is.SameAs(black));
        Assert.That(image.material, Is.SameAs(material));
        Assert.That(material, Is.Not.SameAs(compositeMaterial));
        Assert.That(material.shader.name, Is.EqualTo("ToYourMemory/UI/ParticleCameraComposite"));
    }

    [TestCase(520f, 520f)]
    [TestCase(640f, 360f)]
    public void CapturePadding_ExpandsOutputWithoutChangingParticleScaleOrLayout(float width, float height)
    {
        RectTransform owner = (RectTransform)effect.transform;
        owner.sizeDelta = new Vector2(width, height);
        effect.Configure(sourcePrefab, compositeMaterial, 55f, 0f, 256, padding: 400f);

        Assert.That(CreateResources(), Is.True);
        Camera camera = RuntimeField<Camera>("renderCamera");
        RectTransform output = RuntimeField<UnityEngine.UI.RawImage>("outputImage").rectTransform;
        float verticalScale = output.rect.height / (2f * camera.orthographicSize);
        float horizontalScale = output.rect.width / (2f * camera.orthographicSize * camera.aspect);

        Assert.That(output.rect.width, Is.EqualTo(width + 800f));
        Assert.That(output.rect.height, Is.EqualTo(height + 800f));
        Assert.That(output.localPosition, Is.EqualTo(Vector3.zero));
        Assert.That(owner.sizeDelta, Is.EqualTo(new Vector2(width, height)));
        Assert.That(verticalScale, Is.EqualTo(55f).Within(0.0001f));
        Assert.That(horizontalScale, Is.EqualTo(55f).Within(0.0001f));
    }

    [Test]
    public void Stop_ReleasesOwnedRenderingResourcesAndAllowsASecondActivation()
    {
        Assert.That(CreateResources(), Is.True);
        GameObject firstSource = RuntimeField<GameObject>("sourceInstance");
        Camera firstCamera = RuntimeField<Camera>("renderCamera");
        RenderTexture firstBlack = RuntimeField<RenderTexture>("blackTexture");
        RenderTexture firstWhite = RuntimeField<RenderTexture>("whiteTexture");
        Material firstMaterial = RuntimeField<Material>("outputMaterial");

        effect.Stop();

        Assert.That(firstSource == null, Is.True);
        Assert.That(firstCamera == null, Is.True);
        Assert.That(firstBlack == null, Is.True);
        Assert.That(firstWhite == null, Is.True);
        Assert.That(firstMaterial == null, Is.True);
        Assert.That(effect.IsPlaying, Is.False);
        AssertOutputCleared();

        Assert.That(CreateResources(), Is.True);
        Assert.That(RuntimeField<GameObject>("sourceInstance"), Is.Not.SameAs(firstSource));
        Assert.That(RuntimeField<RenderTexture>("blackTexture").IsCreated(), Is.True);
        Assert.That(authoredRenderer.sharedMaterial != null, Is.True);
    }

    [Test]
    public void Disable_CleansRenderingResourcesAndRepeatedCleanupIsSafe()
    {
        Assert.That(CreateResources(), Is.True);
        GameObject runtime = RuntimeField<GameObject>("runtimeRoot");
        RenderTexture black = RuntimeField<RenderTexture>("blackTexture");
        RenderTexture white = RuntimeField<RenderTexture>("whiteTexture");

        Invoke("OnDisable");
        Assert.DoesNotThrow(() => Invoke("OnDisable"));
        Assert.DoesNotThrow(effect.Stop);

        Assert.That(runtime == null, Is.True);
        Assert.That(black == null, Is.True);
        Assert.That(white == null, Is.True);
        Assert.That(effect.IsPlaying, Is.False);
        AssertOutputCleared();
    }

    [TestCase(true)]
    [TestCase(false)]
    public void MissingConfiguration_FailsWithoutCreatingPartialRenderingResources(bool missingPrefab)
    {
        effect.Configure(missingPrefab ? null : sourcePrefab, missingPrefab ? compositeMaterial : null, 28f);
        LogAssert.Expect(LogType.Warning, "UI particle camera effect requires a source prefab and a composite material.");

        Assert.That(CreateResources(), Is.False);
        Assert.That(RuntimeField<GameObject>("runtimeRoot") == null, Is.True);
        Assert.That(RuntimeField<RenderTexture>("blackTexture") == null, Is.True);
        Assert.That(RuntimeField<RenderTexture>("whiteTexture") == null, Is.True);
        Assert.That(effect.IsPlaying, Is.False);
        Assert.DoesNotThrow(effect.Stop);
    }

    [TestCase(-256, 128)]
    [TestCase(2048, 1024)]
    public void InvalidNumericSettings_ClampResolutionAndKeepOutputSizePositive(int requestedResolution, int expectedResolution)
    {
        effect.Configure(sourcePrefab, compositeMaterial, 0f, -1f, requestedResolution, padding: -100f);

        Assert.That(CreateResources(), Is.True);
        RenderTexture black = RuntimeField<RenderTexture>("blackTexture");
        RenderTexture white = RuntimeField<RenderTexture>("whiteTexture");
        UnityEngine.UI.RawImage image = RuntimeField<UnityEngine.UI.RawImage>("outputImage");
        Camera camera = RuntimeField<Camera>("renderCamera");

        Assert.That(black.width, Is.EqualTo(expectedResolution));
        Assert.That(white.width, Is.EqualTo(expectedResolution));
        Assert.That(image.rectTransform.rect.width, Is.GreaterThan(0f));
        Assert.That(image.rectTransform.rect.height, Is.GreaterThan(0f));
        Assert.That(image.rectTransform.rect.size, Is.EqualTo(((RectTransform)effect.transform).rect.size));
        Assert.That(camera.orthographicSize, Is.GreaterThan(0f));
        Assert.That(float.IsNaN(camera.orthographicSize), Is.False);
        Assert.That(float.IsInfinity(camera.orthographicSize), Is.False);
    }

    [Test]
    public void PublicPlay_InEditModeDoesNotCreateRuntimeEffects()
    {
        Assert.That(Application.isPlaying, Is.False);
        effect.Play();

        Assert.That(effect.IsPlaying, Is.False);
        Assert.That(RuntimeField<GameObject>("runtimeRoot") == null, Is.True);
        Assert.That(RuntimeField<UnityEngine.UI.RawImage>("outputImage") == null, Is.True);
    }

    private bool CreateResources()
    {
        return (bool)Invoke("CreateRuntimeResources");
    }

    private void AssertOutputCleared()
    {
        UnityEngine.UI.RawImage output = RuntimeField<UnityEngine.UI.RawImage>("outputImage");
        if (output != null)
        {
            Assert.That(output.texture == null, Is.True);
            Assert.That(output.material == null || output.material == UnityEngine.UI.Graphic.defaultGraphicMaterial, Is.True);
        }
    }

    private object Invoke(string method)
    {
        MethodInfo target = typeof(UIParticleEffect).GetMethod(method,
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
        Assert.That(target, Is.Not.Null, method);
        return target.Invoke(effect, null);
    }

    private T RuntimeField<T>(string field) where T : Object
    {
        FieldInfo target = typeof(UIParticleEffect).GetField(field,
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
        Assert.That(target, Is.Not.Null, field);
        return (T)target.GetValue(effect);
    }
}
