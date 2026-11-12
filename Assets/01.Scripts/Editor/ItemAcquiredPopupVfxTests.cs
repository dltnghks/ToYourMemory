using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

public sealed class ItemAcquiredPopupVfxTests
{
    private static readonly string[] resourceFields =
    {
        "runtimeRoot", "sourceInstance", "renderCamera", "blackTexture", "whiteTexture", "outputImage", "outputMaterial"
    };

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
            effect.ReleaseResources();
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
    public void Stop_ClearsPlaybackAndRetainsRenderingResourcesForReuse()
    {
        Assert.That(CreateResources(), Is.True);
        Object[] resources = CaptureResourceReferences();
        StartParticlesForStopTest();

        effect.Stop();

        AssertResourceReferencesUnchanged(resources);
        AssertStopped();
        AssertTextureDimensionsAndBindings(256, 256);
        Assert.DoesNotThrow(effect.Stop);
        AssertResourceReferencesUnchanged(resources);

        Assert.That(CreateResources(), Is.True);
        AssertResourceReferencesUnchanged(resources);
        Assert.That(authoredRenderer.sharedMaterial != null, Is.True);
    }

    [Test]
    public void ReleaseResources_DestroysOwnedResourcesAndAllowsRecreation()
    {
        Assert.That(CreateResources(), Is.True);
        Object[] resources = CaptureResourceReferences();
        StartParticlesForStopTest();

        effect.ReleaseResources();

        AssertResourcesReleased(resources);
        Assert.DoesNotThrow(effect.ReleaseResources);
        Assert.That(effect.IsPlaying, Is.False);
        Assert.That(CreateResources(), Is.True);
        Object[] recreatedResources = CaptureResourceReferences();
        for (int i = 0; i < resources.Length; i++)
        {
            Assert.That(recreatedResources[i], Is.Not.SameAs(resources[i]), resourceFields[i]);
        }

        AssertTextureDimensionsAndBindings(256, 256);
        Assert.That(sourcePrefab != null, Is.True);
        Assert.That(compositeMaterial != null, Is.True);
        Assert.That(authoredRenderer.sharedMaterial != null, Is.True);
    }

    [Test]
    public void Disable_RetainsRenderingResourcesUntilDestroyReleasesThem()
    {
        Assert.That(CreateResources(), Is.True);
        Object[] resources = CaptureResourceReferences();
        StartParticlesForStopTest();

        Invoke("OnDisable");
        Assert.DoesNotThrow(() => Invoke("OnDisable"));
        Assert.DoesNotThrow(effect.Stop);

        AssertResourceReferencesUnchanged(resources);
        AssertStopped();
        AssertTextureDimensionsAndBindings(256, 256);

        Invoke("OnDestroy");

        AssertResourcesReleased(resources);
        Assert.DoesNotThrow(() => Invoke("OnDestroy"));
        Assert.DoesNotThrow(effect.ReleaseResources);
        Assert.That(effect.IsPlaying, Is.False);
    }

    [Test]
    public void Configure_InvalidatesCachedResourcesBeforeApplyingNewSettings()
    {
        Assert.That(CreateResources(), Is.True);
        Object[] resources = CaptureResourceReferences();

        effect.Configure(sourcePrefab, compositeMaterial, 55f, 0f, 512, padding: 100f);

        AssertResourcesReleased(resources);
        Assert.That(effect.IsPlaying, Is.False);
        Assert.That(CreateResources(), Is.True);
        AssertTextureDimensionsAndBindings(512, 512);
        Camera camera = RuntimeField<Camera>("renderCamera");
        RectTransform output = RuntimeField<UnityEngine.UI.RawImage>("outputImage").rectTransform;
        Assert.That(output.rect.height / (2f * camera.orthographicSize), Is.EqualTo(55f).Within(0.0001f));
        Assert.That(output.rect.size, Is.EqualTo(((RectTransform)effect.transform).rect.size + Vector2.one * 200f));
    }

    [Test]
    public void CreateResources_ReusesExistingResourcesWhenCaptureSizeIsUnchanged()
    {
        Assert.That(CreateResources(), Is.True);
        Object[] resources = CaptureResourceReferences();
        int outputCount = effect.transform.childCount;

        Assert.That(CreateResources(), Is.True);
        Assert.That(CreateResources(), Is.True);

        AssertResourceReferencesUnchanged(resources);
        Assert.That(effect.transform.childCount, Is.EqualTo(outputCount));
        AssertTextureDimensionsAndBindings(256, 256);
    }

    [Test]
    public void CaptureResize_RecreatesTexturesWithTheNewAspectAndBindings()
    {
        RectTransform owner = (RectTransform)effect.transform;
        owner.sizeDelta = new Vector2(640f, 360f);
        Assert.That(CreateResources(), Is.True);
        AssertTextureDimensionsAndBindings(256, 144);
        RenderTexture originalBlack = RuntimeField<RenderTexture>("blackTexture");
        RenderTexture originalWhite = RuntimeField<RenderTexture>("whiteTexture");

        owner.sizeDelta = new Vector2(360f, 640f);

        Assert.That(CreateResources(), Is.True);
        AssertTextureDimensionsAndBindings(144, 256);
        Assert.That(RuntimeField<Camera>("renderCamera").aspect, Is.EqualTo(360f / 640f).Within(0.0001f));
        AssertReplacedTextureWasReleased(originalBlack, RuntimeField<RenderTexture>("blackTexture"));
        AssertReplacedTextureWasReleased(originalWhite, RuntimeField<RenderTexture>("whiteTexture"));
        Assert.That(CreateResources(), Is.True);
        AssertTextureDimensionsAndBindings(144, 256);
    }

    [TestCase(true)]
    [TestCase(false)]
    public void LostTextureStorage_IsRecreatedBeforeResourceReuse(bool releaseBlack)
    {
        Assert.That(CreateResources(), Is.True);
        RenderTexture originalBlack = RuntimeField<RenderTexture>("blackTexture");
        RenderTexture originalWhite = RuntimeField<RenderTexture>("whiteTexture");
        RenderTexture lostTexture = releaseBlack ? originalBlack : originalWhite;
        lostTexture.Release();
        Assert.That(lostTexture.IsCreated(), Is.False);

        Assert.That(CreateResources(), Is.True);

        AssertTextureDimensionsAndBindings(256, 256);
        AssertReplacedTextureWasReleased(originalBlack, RuntimeField<RenderTexture>("blackTexture"));
        AssertReplacedTextureWasReleased(originalWhite, RuntimeField<RenderTexture>("whiteTexture"));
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

    [Test]
    public void PublicPrepare_InEditModeDoesNotCreateRuntimeEffects()
    {
        Assert.That(Application.isPlaying, Is.False);

        Assert.That(effect.Prepare(), Is.False);

        Assert.That(effect.IsPlaying, Is.False);
        Assert.That(RuntimeField<GameObject>("runtimeRoot") == null, Is.True);
        Assert.That(RuntimeField<UnityEngine.UI.RawImage>("outputImage") == null, Is.True);
    }

    [Test]
    public void PublicWarmUp_InEditModeDoesNotCreateRuntimeEffects()
    {
        Assert.That(Application.isPlaying, Is.False);
        IEnumerator warmUp = effect.WarmUp();

        Assert.That(warmUp.MoveNext(), Is.False);

        Assert.That(effect.IsPlaying, Is.False);
        Assert.That(RuntimeField<GameObject>("runtimeRoot") == null, Is.True);
        Assert.That(RuntimeField<UnityEngine.UI.RawImage>("outputImage") == null, Is.True);
    }

    [Test]
    public void PopupWarmUp_ActiveHiddenPopupEndsHiddenWithoutVisibilityEvents()
    {
        Assert.That(Application.isPlaying, Is.False);
        ItemAcquiredPopup popup = CreatePopupWarmUpFixture(out UIManager manager);
        CanvasGroup group = popup.GetComponent<CanvasGroup>();
        int visibilityChanges = 0;
        popup.VisibilityChanged += (view, visible) => visibilityChanges++;
        Assert.That(popup.PresentationState, Is.EqualTo(UIPresentationState.Hidden));
        Assert.That(popup.IsOpen, Is.False);
        Assert.That(popup.gameObject.activeSelf, Is.True);
        Assert.That(group.alpha, Is.EqualTo(1f));
        Assert.That(group.interactable, Is.True);
        Assert.That(group.blocksRaycasts, Is.True);

        CompleteCoroutine(manager.WarmUpItemAcquiredPopup());

        Assert.That(popup.gameObject.activeSelf, Is.False);
        Assert.That(group.alpha, Is.Zero);
        Assert.That(group.interactable, Is.False);
        Assert.That(group.blocksRaycasts, Is.False);
        Assert.That(popup.PresentationState, Is.EqualTo(UIPresentationState.Hidden));
        Assert.That(popup.IsOpen, Is.False);
        Assert.That(visibilityChanges, Is.Zero);
        Assert.That(manager.HasOpenPopup, Is.False);
        Assert.That(effect.IsPlaying, Is.False);
        Assert.That(RuntimeField<GameObject>("runtimeRoot") == null, Is.True);
    }

    [TestCase(UIPresentationState.Visible, 1f, true)]
    [TestCase(UIPresentationState.Entering, 0.4f, false)]
    public void PopupWarmUp_OpenOrEnteringPopupIsUnchanged(UIPresentationState state, float alpha, bool acceptsInput)
    {
        ItemAcquiredPopup popup = CreatePopupWarmUpFixture(out UIManager manager);
        popup.Show();
        PropertyInfo stateProperty = typeof(UIBase).GetProperty(nameof(UIBase.PresentationState));
        Assert.That(stateProperty, Is.Not.Null);
        stateProperty.SetValue(popup, state);
        CanvasGroup group = popup.GetComponent<CanvasGroup>();
        group.alpha = alpha;
        group.interactable = acceptsInput;
        group.blocksRaycasts = acceptsInput;
        int visibilityChanges = 0;
        popup.VisibilityChanged += (view, visible) => visibilityChanges++;

        CompleteCoroutine(manager.WarmUpItemAcquiredPopup());

        Assert.That(popup.gameObject.activeSelf, Is.True);
        Assert.That(group.alpha, Is.EqualTo(alpha));
        Assert.That(group.interactable, Is.EqualTo(acceptsInput));
        Assert.That(group.blocksRaycasts, Is.EqualTo(acceptsInput));
        Assert.That(popup.PresentationState, Is.EqualTo(state));
        Assert.That(popup.IsOpen, Is.True);
        Assert.That(visibilityChanges, Is.Zero);
        Assert.That(RuntimeField<GameObject>("runtimeRoot") == null, Is.True);
    }

    private ItemAcquiredPopup CreatePopupWarmUpFixture(out UIManager manager)
    {
        UIPrefabCatalog catalog = UIPrefabCatalog.GetDefault();
        Assert.That(catalog, Is.Not.Null);
        ItemAcquiredPopup prefab = catalog.GetPrefab<ItemAcquiredPopup>();
        Assert.That(prefab, Is.Not.Null);

        GameObject managerObject = new GameObject("Inactive Popup WarmUp Manager");
        managerObject.transform.SetParent(root.transform, false);
        managerObject.SetActive(false);
        manager = managerObject.AddComponent<UIManager>();
        ManagerField("rootCanvas").SetValue(manager, root.GetComponent<Canvas>());
        ManagerField("popupRoot").SetValue(manager, (RectTransform)root.transform);
        ManagerField("prefabCatalog").SetValue(manager, catalog);

        GameObject popupObject = new GameObject("Active Hidden ItemAcquiredPopup", typeof(RectTransform), typeof(CanvasGroup));
        popupObject.transform.SetParent(root.transform, false);
        popupObject.SetActive(false);
        ItemAcquiredPopup popup = popupObject.AddComponent<ItemAcquiredPopup>();
        ItemAcquiredPopupVfx effects = popupObject.AddComponent<ItemAcquiredPopupVfx>();
        effect.transform.SetParent(popup.transform, false);
        effects.Configure(effect, null);
        SerializedObject serializedPopup = new SerializedObject(popup);
        Assert.That(serializedPopup.FindProperty("hideOnAwake").boolValue, Is.False);
        CanvasGroup group = popup.GetComponent<CanvasGroup>();
        group.alpha = 1f;
        group.interactable = true;
        group.blocksRaycasts = true;
        popupObject.SetActive(true);

        // Resolve the actual catalog prefab through the normal cache path without requiring ResourceManager or Awake.
        Dictionary<UIPopupBase, UIPopupBase> instances =
            (Dictionary<UIPopupBase, UIPopupBase>)ManagerField("popupInstancesByPrefab").GetValue(manager);
        instances.Add(prefab, popup);
        Assert.That(manager.GetPopup<ItemAcquiredPopup>(), Is.SameAs(popup));
        return popup;
    }

    private static FieldInfo ManagerField(string field)
    {
        FieldInfo target = typeof(UIManager).GetField(field,
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
        Assert.That(target, Is.Not.Null, field);
        return target;
    }

    private static void CompleteCoroutine(IEnumerator coroutine)
    {
        Stack<IEnumerator> pending = new Stack<IEnumerator>();
        pending.Push(coroutine);
        int steps = 0;
        try
        {
            while (pending.Count > 0)
            {
                Assert.That(++steps, Is.LessThan(100), "The warmup coroutine did not complete.");
                IEnumerator current = pending.Peek();
                if (!current.MoveNext())
                {
                    pending.Pop();
                    (current as System.IDisposable)?.Dispose();
                    continue;
                }

                if (current.Current is IEnumerator nested)
                {
                    pending.Push(nested);
                }
                else
                {
                    Assert.That(current.Current, Is.Null, "EditMode warmup must not await runtime operations.");
                }
            }
        }
        finally
        {
            while (pending.Count > 0)
            {
                (pending.Pop() as System.IDisposable)?.Dispose();
            }
        }
    }

    private bool CreateResources()
    {
        return (bool)Invoke("CreateRuntimeResources");
    }

    private Object[] CaptureResourceReferences()
    {
        Object[] resources = new Object[resourceFields.Length];
        for (int i = 0; i < resourceFields.Length; i++)
        {
            resources[i] = RuntimeField<Object>(resourceFields[i]);
            Assert.That(resources[i] != null, Is.True, resourceFields[i]);
        }

        return resources;
    }

    private void AssertResourceReferencesUnchanged(Object[] resources)
    {
        for (int i = 0; i < resourceFields.Length; i++)
        {
            Assert.That(RuntimeField<Object>(resourceFields[i]), Is.SameAs(resources[i]), resourceFields[i]);
        }
    }

    private void AssertResourcesReleased(Object[] resources)
    {
        for (int i = 0; i < resourceFields.Length; i++)
        {
            Assert.That(resources[i] == null, Is.True, resourceFields[i]);
            Assert.That(RuntimeField<Object>(resourceFields[i]) == null, Is.True, resourceFields[i]);
        }

        AssertOutputCleared();
    }

    private void StartParticlesForStopTest()
    {
        // EditMode refuses public Play, so seed active playback before exercising Stop.
        RuntimeField<GameObject>("runtimeRoot").SetActive(true);
        RuntimeField<UnityEngine.UI.RawImage>("outputImage").gameObject.SetActive(true);
        ParticleSystem system = RuntimeField<GameObject>("sourceInstance").GetComponent<ParticleSystem>();
        system.Play(false);
        system.Emit(4);
        Assert.That(system.particleCount, Is.GreaterThan(0));
        FieldInfo playing = typeof(UIParticleEffect).GetField("isPlaying",
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
        Assert.That(playing, Is.Not.Null);
        playing.SetValue(effect, true);
        Assert.That(effect.IsPlaying, Is.True);
    }

    private void AssertStopped()
    {
        Assert.That(effect.IsPlaying, Is.False);
        Assert.That(RuntimeField<GameObject>("runtimeRoot").activeSelf, Is.False);
        Assert.That(RuntimeField<UnityEngine.UI.RawImage>("outputImage").gameObject.activeSelf, Is.False);
        ParticleSystem[] systems = RuntimeField<GameObject>("sourceInstance").GetComponentsInChildren<ParticleSystem>(true);
        for (int i = 0; i < systems.Length; i++)
        {
            Assert.That(systems[i].particleCount, Is.Zero);
            Assert.That(systems[i].isPlaying, Is.False);
        }
    }

    private void AssertTextureDimensionsAndBindings(int width, int height)
    {
        RenderTexture black = RuntimeField<RenderTexture>("blackTexture");
        RenderTexture white = RuntimeField<RenderTexture>("whiteTexture");
        Assert.That(black, Is.Not.Null);
        Assert.That(white, Is.Not.Null);
        Assert.That(black.IsCreated(), Is.True);
        Assert.That(white.IsCreated(), Is.True);
        Assert.That(black.width, Is.EqualTo(width));
        Assert.That(black.height, Is.EqualTo(height));
        Assert.That(white.width, Is.EqualTo(width));
        Assert.That(white.height, Is.EqualTo(height));
        UnityEngine.UI.RawImage image = RuntimeField<UnityEngine.UI.RawImage>("outputImage");
        Material material = RuntimeField<Material>("outputMaterial");
        Assert.That(image.texture, Is.SameAs(black));
        Assert.That(image.material, Is.SameAs(material));
        Assert.That(material.GetTexture("_WhiteTex"), Is.SameAs(white));
    }

    private static void AssertReplacedTextureWasReleased(RenderTexture original, RenderTexture current)
    {
        if (!ReferenceEquals(original, current))
        {
            Assert.That(original == null, Is.True);
        }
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
