using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Serialization;

[DisallowMultipleComponent]
[RequireComponent(typeof(RectTransform))]
public sealed class UIParticleEffect : MonoBehaviour
{
    [SerializeField] private GameObject effectPrefab;
    [FormerlySerializedAs("alphaMaterial")]
    [SerializeField] private Material compositeMaterial;
    [SerializeField, Min(0.01f)] private float effectScale = 28f;
    [SerializeField, Min(0f)] private float prewarmSeconds;
    [SerializeField, Range(128, 1024)] private int textureResolution = 512;
    [Tooltip("Extra UI units on each capture edge. The camera and output expand together to preserve effect size.")]
    [SerializeField, Min(0f)] private float capturePadding;

    private static readonly int whiteTextureId = Shader.PropertyToID("_WhiteTex");
    private static readonly List<UIParticleEffect> renderSlots = new List<UIParticleEffect>();

    private readonly UniversalRenderPipeline.SingleCameraRequest renderRequest = new UniversalRenderPipeline.SingleCameraRequest();
    private ParticleSystem[] particleSystems = Array.Empty<ParticleSystem>();
    private RectTransform effectRect;
    private GameObject runtimeRoot;
    private GameObject sourceInstance;
    private Camera renderCamera;
    private RenderTexture blackTexture;
    private RenderTexture whiteTexture;
    private UnityEngine.UI.RawImage outputImage;
    private Material outputMaterial;
    private int renderSlot = -1;
    private int lastRenderedFrame = -1;
    private bool isPlaying;
    private bool isWarmedUp;

    public bool IsPlaying => isPlaying;

    public void Configure(GameObject prefab, Material compositeTemplate, float scale, float prewarm = 0f, int resolution = 512, float padding = 0f)
    {
        ReleaseResources();
        effectPrefab = prefab;
        compositeMaterial = compositeTemplate;
        effectScale = Mathf.Max(0.01f, scale);
        prewarmSeconds = Mathf.Max(0f, prewarm);
        textureResolution = Mathf.Clamp(resolution, 128, 1024);
        capturePadding = Mathf.Max(0f, padding);
    }

    public void Play()
    {
        Stop();
        if (!Application.isPlaying || !isActiveAndEnabled || !Prepare())
        {
            return;
        }

        StartPlayback();
    }

    public bool Prepare()
    {
        return Application.isPlaying && CreateRuntimeResources();
    }

    public IEnumerator WarmUp()
    {
        if (isPlaying || isWarmedUp || !Prepare())
        {
            yield break;
        }

        try
        {
            StartPlayback();
            // Let the real capture and composite render once behind the loading fade.
            yield return null;
            isWarmedUp = true;
        }
        finally
        {
            Stop();
        }
    }

    private void StartPlayback()
    {
        runtimeRoot.SetActive(true);
        outputImage.gameObject.SetActive(true);
        for (int i = 0; i < particleSystems.Length; i++)
        {
            ParticleSystem system = particleSystems[i];
            system.Simulate(prewarmSeconds, false, true, false);
            system.Play(false);
        }

        isPlaying = true;
        RenderFrame();
    }

    public void Stop()
    {
        StopPlayback();
    }

    private void StopPlayback()
    {
        isPlaying = false;
        lastRenderedFrame = -1;
        for (int i = 0; i < particleSystems.Length; i++)
        {
            if (particleSystems[i] != null)
            {
                particleSystems[i].Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        if (outputImage != null)
        {
            outputImage.gameObject.SetActive(false);
        }

        if (runtimeRoot != null)
        {
            runtimeRoot.SetActive(false);
        }

        if (renderCamera != null)
        {
            renderCamera.targetTexture = null;
        }
    }

    public void ReleaseResources()
    {
        StopPlayback();
        if (outputImage != null)
        {
            outputImage.texture = null;
            outputImage.material = null;
            outputImage.gameObject.SetActive(false);
            DestroyOwned(outputImage.gameObject);
        }

        if (renderCamera != null)
        {
            renderCamera.targetTexture = null;
        }

        if (runtimeRoot != null)
        {
            runtimeRoot.SetActive(false);
            DestroyOwned(runtimeRoot);
        }

        ReleaseTexture(blackTexture);
        ReleaseTexture(whiteTexture);
        DestroyOwned(outputMaterial);
        if (renderSlot >= 0 && renderSlot < renderSlots.Count && renderSlots[renderSlot] == this)
        {
            renderSlots[renderSlot] = null;
        }

        renderSlot = -1;
        lastRenderedFrame = -1;
        renderRequest.destination = null;
        particleSystems = Array.Empty<ParticleSystem>();
        runtimeRoot = null;
        sourceInstance = null;
        renderCamera = null;
        blackTexture = null;
        whiteTexture = null;
        outputImage = null;
        outputMaterial = null;
        isWarmedUp = false;
    }

    private void OnDisable()
    {
        Stop();
    }

    private void OnDestroy()
    {
        ReleaseResources();
    }

    private void LateUpdate()
    {
        if (!isPlaying)
        {
            return;
        }

        for (int i = 0; i < particleSystems.Length; i++)
        {
            if (particleSystems[i] != null && particleSystems[i].IsAlive(false))
            {
                RenderFrame();
                return;
            }
        }

        Stop();
    }

    private bool CreateRuntimeResources()
    {
        effectRect = (RectTransform)transform;
        GetCaptureSize(out int pixelWidth, out int pixelHeight);
        if (runtimeRoot != null && sourceInstance != null && renderCamera != null && outputImage != null &&
            outputMaterial != null && blackTexture != null && whiteTexture != null &&
            blackTexture.IsCreated() && whiteTexture.IsCreated() &&
            blackTexture.width == pixelWidth && blackTexture.height == pixelHeight &&
            whiteTexture.width == pixelWidth && whiteTexture.height == pixelHeight)
        {
            UpdateCameraBounds();
            return true;
        }

        ReleaseResources();
        if (effectPrefab == null || compositeMaterial == null)
        {
            Debug.LogWarning("UI particle camera effect requires a source prefab and a composite material.", this);
            return false;
        }

        if (!SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBHalf))
        {
            Debug.LogWarning("UI particle camera effect requires HDR render texture support.", this);
            return false;
        }

        renderSlot = AcquireRenderSlot();
        runtimeRoot = new GameObject(name + " VFX Camera Source (Runtime)");
        runtimeRoot.hideFlags = HideFlags.DontSave;
        // Separate capture volumes keep both effects isolated without changing gameplay cameras or layers.
        runtimeRoot.transform.position = new Vector3(10000f + renderSlot * 1000f, 10000f, 10000f);
        runtimeRoot.SetActive(false);
        sourceInstance = Instantiate(effectPrefab, runtimeRoot.transform, false);
        sourceInstance.name = effectPrefab.name;
        sourceInstance.SetActive(true);

        int uiLayer = LayerMask.NameToLayer("UI");
        Transform[] sourceTransforms = sourceInstance.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < sourceTransforms.Length; i++)
        {
            sourceTransforms[i].gameObject.layer = uiLayer;
        }

        ParticleSystem[] authoredSystems = sourceInstance.GetComponentsInChildren<ParticleSystem>(true);
        List<ParticleSystem> activeSystems = new List<ParticleSystem>(authoredSystems.Length);
        for (int i = 0; i < authoredSystems.Length; i++)
        {
            ParticleSystem system = authoredSystems[i];
            system.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = system.main;
            main.playOnAwake = false;
            main.useUnscaledTime = true;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            main.stopAction = ParticleSystemStopAction.None;
            if (IsActiveInSource(system.transform))
            {
                activeSystems.Add(system);
            }
        }

        particleSystems = activeSystems.ToArray();
        if (particleSystems.Length == 0)
        {
            Debug.LogWarning("UI particle source contains no active particle systems.", this);
            ReleaseResources();
            return false;
        }

        GameObject cameraObject = new GameObject("VFX Render Camera");
        cameraObject.transform.SetParent(runtimeRoot.transform, false);
        cameraObject.transform.localPosition = new Vector3(0f, 0f, -50f);
        renderCamera = cameraObject.AddComponent<Camera>();
        renderCamera.enabled = false;
        renderCamera.cullingMask = 1 << uiLayer;
        renderCamera.clearFlags = CameraClearFlags.SolidColor;
        renderCamera.orthographic = true;
        renderCamera.nearClipPlane = 0.01f;
        renderCamera.farClipPlane = 100f;
        renderCamera.allowHDR = true;
        renderCamera.allowMSAA = false;
        UniversalAdditionalCameraData cameraData = cameraObject.AddComponent<UniversalAdditionalCameraData>();
        cameraData.renderPostProcessing = false;
        cameraData.renderShadows = false;
        cameraData.volumeLayerMask = 0;
        cameraData.requiresColorOption = CameraOverrideOption.Off;
        cameraData.requiresDepthOption = CameraOverrideOption.Off;

        blackTexture = CreateTexture(pixelWidth, pixelHeight, " Black Capture");
        whiteTexture = CreateTexture(pixelWidth, pixelHeight, " White Capture");
        outputMaterial = new Material(compositeMaterial);
        outputMaterial.name = name + " VFX Composite (Runtime)";
        outputMaterial.hideFlags = HideFlags.DontSave;
        outputMaterial.SetTexture(whiteTextureId, whiteTexture);

        GameObject imageObject = new GameObject("VFX Render Output", typeof(RectTransform), typeof(CanvasRenderer));
        imageObject.hideFlags = HideFlags.DontSave;
        imageObject.layer = gameObject.layer;
        RectTransform imageRect = (RectTransform)imageObject.transform;
        imageRect.SetParent(transform, false);
        imageRect.anchorMin = Vector2.zero;
        imageRect.anchorMax = Vector2.one;
        imageRect.offsetMin = Vector2.one * -capturePadding;
        imageRect.offsetMax = Vector2.one * capturePadding;
        outputImage = imageObject.AddComponent<UnityEngine.UI.RawImage>();
        outputImage.texture = blackTexture;
        outputImage.material = outputMaterial;
        outputImage.raycastTarget = false;
        UpdateCameraBounds();
        StopPlayback();
        return true;
    }

    private void GetCaptureSize(out int pixelWidth, out int pixelHeight)
    {
        float width = Mathf.Max(1f, effectRect.rect.width + 2f * capturePadding);
        float height = Mathf.Max(1f, effectRect.rect.height + 2f * capturePadding);
        pixelWidth = width >= height ? textureResolution : Mathf.Max(1, Mathf.RoundToInt(textureResolution * width / height));
        pixelHeight = height >= width ? textureResolution : Mathf.Max(1, Mathf.RoundToInt(textureResolution * height / width));
    }

    private void RenderFrame()
    {
        int frame = Time.frameCount;
        // Play renders immediately, so LateUpdate must not capture the same effect again this frame.
        if (renderCamera == null || blackTexture == null || whiteTexture == null || lastRenderedFrame == frame)
        {
            return;
        }

        UpdateCameraBounds();
        RenderTexture previousActive = RenderTexture.active;
        try
        {
            // Two background captures recover coverage while preserving the original alpha/additive shaders.
            renderCamera.backgroundColor = Color.black;
            renderRequest.destination = blackTexture;
            RenderPipeline.SubmitRenderRequest(renderCamera, renderRequest);
            renderCamera.backgroundColor = Color.white;
            renderRequest.destination = whiteTexture;
            RenderPipeline.SubmitRenderRequest(renderCamera, renderRequest);
            lastRenderedFrame = frame;
        }
        finally
        {
            renderCamera.targetTexture = null;
            RenderTexture.active = previousActive;
        }
    }

    private void UpdateCameraBounds()
    {
        // Match the padded output so capture margin never shrinks the visible particles.
        Rect bounds = outputImage.rectTransform.rect;
        renderCamera.orthographicSize = Mathf.Max(0.01f, bounds.height / (2f * effectScale));
        renderCamera.aspect = Mathf.Max(1f, bounds.width) / Mathf.Max(1f, bounds.height);
    }

    private RenderTexture CreateTexture(int width, int height, string suffix)
    {
        RenderTexture texture = new RenderTexture(width, height, 16, RenderTextureFormat.ARGBHalf);
        texture.name = name + suffix;
        texture.hideFlags = HideFlags.DontSave;
        texture.filterMode = FilterMode.Bilinear;
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.useMipMap = false;
        texture.autoGenerateMips = false;
        texture.Create();
        return texture;
    }

    private int AcquireRenderSlot()
    {
        for (int i = 0; i < renderSlots.Count; i++)
        {
            if (renderSlots[i] == null)
            {
                renderSlots[i] = this;
                return i;
            }
        }

        renderSlots.Add(this);
        return renderSlots.Count - 1;
    }

    private bool IsActiveInSource(Transform source)
    {
        Transform current = source;
        while (current != null && current != runtimeRoot.transform)
        {
            if (!current.gameObject.activeSelf)
            {
                return false;
            }

            current = current.parent;
        }

        return true;
    }

    private static void ReleaseTexture(RenderTexture texture)
    {
        if (texture != null)
        {
            texture.Release();
            DestroyOwned(texture);
        }
    }

    private static void DestroyOwned(UnityEngine.Object ownedObject)
    {
        if (ownedObject == null)
        {
            return;
        }

        if (Application.isPlaying)
        {
            Destroy(ownedObject);
        }
        else
        {
            DestroyImmediate(ownedObject);
        }
    }
}
