using System.Collections.Generic;
using StarterAssets;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;

[DefaultExecutionOrder(100)]
public sealed class QuarterViewCameraController : MonoBehaviour
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int SurfaceId = Shader.PropertyToID("_Surface");
    private static readonly int SrcBlendId = Shader.PropertyToID("_SrcBlend");
    private static readonly int DstBlendId = Shader.PropertyToID("_DstBlend");
    private static readonly int ZWriteId = Shader.PropertyToID("_ZWrite");
    private static readonly int AlphaClipId = Shader.PropertyToID("_AlphaClip");

    [Header("Quarter View")]
    [SerializeField] private Transform cameraTransform;
    [SerializeField] private CinemachineThirdPersonFollow thirdPersonFollow;
    [SerializeField] private Transform target;
    [SerializeField] private Transform targetRoot;
    [SerializeField] private float pitch = 45f;
    [SerializeField] private float yaw = 45f;
    [SerializeField] private float fixedCameraDistance = 3f;

    [Header("Obstruction Fade")]
    [SerializeField] private float obstructionRadius = 0.25f;
    [SerializeField, Range(0.05f, 1f)] private float fadeAlpha = 0.35f;
    [SerializeField] private float fadeSpeed = 12f;
    [SerializeField] private LayerMask obstructionLayers = ~0;

    private readonly RaycastHit[] hits = new RaycastHit[32];
    private readonly HashSet<Renderer> blockedRenderers = new HashSet<Renderer>();
    private readonly List<Renderer> restoreBuffer = new List<Renderer>();
    private readonly Dictionary<Renderer, RendererFadeState> fadedRenderers = new Dictionary<Renderer, RendererFadeState>();
    private ThirdPersonController thirdPersonController;
    private float zoomDistance;

    private void Awake()
    {
        zoomDistance = Mathf.Max(0.01f, fixedCameraDistance);
        thirdPersonController = GetComponent<ThirdPersonController>();

        if (thirdPersonController != null)
        {
            thirdPersonController.LockCameraPosition = true;

            if (target == null && thirdPersonController.CinemachineCameraTarget != null)
            {
                target = thirdPersonController.CinemachineCameraTarget.transform;
            }
        }

        if (cameraTransform == null && Camera.main != null)
        {
            cameraTransform = Camera.main.transform;
        }

        if (thirdPersonFollow == null)
        {
            thirdPersonFollow = FindAnyObjectByType<CinemachineThirdPersonFollow>();
        }

        if (targetRoot == null)
        {
            targetRoot = transform;
        }
    }

    private void LateUpdate()
    {
        UpdateZoomInput();
        ApplyQuarterViewRotation();
        ApplyFixedCameraDistance();
        UpdateObstructionFade();
    }

    private void OnDisable()
    {
        foreach (RendererFadeState state in fadedRenderers.Values)
        {
            state.Restore();
        }

        fadedRenderers.Clear();
        blockedRenderers.Clear();
        restoreBuffer.Clear();
    }

    private void ApplyQuarterViewRotation()
    {
        if (thirdPersonController != null)
        {
            thirdPersonController.LockCameraPosition = true;
        }

        if (target != null)
        {
            target.rotation = Quaternion.Euler(pitch, yaw, 0f);
        }
    }

    private void ApplyFixedCameraDistance()
    {
        if (thirdPersonFollow == null)
        {
            return;
        }

        thirdPersonFollow.CameraDistance = zoomDistance;
        thirdPersonFollow.AvoidObstacles.Enabled = false;
    }

    private void UpdateZoomInput()
    {
        UIManager ui = GameServices.UI;
        if (Mouse.current == null || Time.timeScale <= 0f || (ui != null && ui.HasOpenPopup) ||
            (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()))
        {
            return;
        }

        float scroll = Mouse.current.scroll.ReadValue().y;
        if (Mathf.Abs(scroll) > 0.01f)
        {
            AdjustZoom(Mathf.Sign(scroll));
        }
    }

    public void AdjustZoom(float steps)
    {
        SettingsManager settings = GameServices.Settings;
        float speed = settings != null ? settings.Current.Control.CameraZoomSpeed : 1f;
        float baseDistance = Mathf.Max(0.01f, fixedCameraDistance);
        zoomDistance = Mathf.Clamp(zoomDistance - steps * Mathf.Lerp(0.1f, 0.5f, speed),
            baseDistance * 0.5f, baseDistance * 2f);
    }

    private void UpdateObstructionFade()
    {
        if (cameraTransform == null || target == null)
        {
            return;
        }

        blockedRenderers.Clear();

        Vector3 origin = cameraTransform.position;
        Vector3 destination = target.position;
        Vector3 direction = destination - origin;
        float distance = direction.magnitude;

        if (distance <= 0.01f)
        {
            RestoreUnblockedRenderers();
            return;
        }

        int hitCount = Physics.SphereCastNonAlloc(
            origin,
            obstructionRadius,
            direction.normalized,
            hits,
            distance,
            obstructionLayers,
            QueryTriggerInteraction.Ignore);

        for (int i = 0; i < hitCount; i++)
        {
            Collider hitCollider = hits[i].collider;
            if (hitCollider == null || IsIgnoredTransform(hitCollider.transform))
            {
                continue;
            }

            Renderer renderer = hitCollider.GetComponentInParent<Renderer>();
            if (renderer == null || IsIgnoredTransform(renderer.transform))
            {
                continue;
            }

            blockedRenderers.Add(renderer);
            FadeRenderer(renderer);
        }

        RestoreUnblockedRenderers();
    }

    private bool IsIgnoredTransform(Transform candidate)
    {
        if (candidate == null)
        {
            return true;
        }

        return targetRoot != null && candidate.IsChildOf(targetRoot);
    }

    private void FadeRenderer(Renderer renderer)
    {
        RendererFadeState state;
        if (!fadedRenderers.TryGetValue(renderer, out state))
        {
            state = new RendererFadeState(renderer);
            fadedRenderers.Add(renderer, state);
        }

        state.FadeTo(fadeAlpha, fadeSpeed);
    }

    private void RestoreUnblockedRenderers()
    {
        restoreBuffer.Clear();

        foreach (Renderer renderer in fadedRenderers.Keys)
        {
            if (!blockedRenderers.Contains(renderer))
            {
                restoreBuffer.Add(renderer);
            }
        }

        for (int i = 0; i < restoreBuffer.Count; i++)
        {
            Renderer renderer = restoreBuffer[i];
            RendererFadeState state = fadedRenderers[renderer];
            state.Restore();
            fadedRenderers.Remove(renderer);
        }
    }

    private sealed class RendererFadeState
    {
        private readonly MaterialSnapshot[] snapshots;

        public RendererFadeState(Renderer renderer)
        {
            Material[] materials = renderer.materials;
            snapshots = new MaterialSnapshot[materials.Length];

            for (int i = 0; i < materials.Length; i++)
            {
                snapshots[i] = new MaterialSnapshot(materials[i]);
            }
        }

        public void FadeTo(float alpha, float speed)
        {
            float lerp = Mathf.Clamp01(Time.deltaTime * Mathf.Max(0f, speed));

            for (int i = 0; i < snapshots.Length; i++)
            {
                snapshots[i].FadeTo(alpha, lerp);
            }
        }

        public void Restore()
        {
            for (int i = 0; i < snapshots.Length; i++)
            {
                snapshots[i].Restore();
            }
        }
    }

    private sealed class MaterialSnapshot
    {
        private readonly Material material;
        private readonly bool hasBaseColor;
        private readonly Color baseColor;
        private readonly bool hasColor;
        private readonly Color color;
        private readonly bool hasSurface;
        private readonly float surface;
        private readonly bool hasSrcBlend;
        private readonly float srcBlend;
        private readonly bool hasDstBlend;
        private readonly float dstBlend;
        private readonly bool hasZWrite;
        private readonly float zWrite;
        private readonly bool hasAlphaClip;
        private readonly float alphaClip;
        private readonly int renderQueue;
        private readonly string renderTypeTag;
        private readonly bool transparentKeyword;
        private readonly bool alphaTestKeyword;

        public MaterialSnapshot(Material material)
        {
            this.material = material;

            hasBaseColor = material.HasProperty(BaseColorId);
            baseColor = hasBaseColor ? material.GetColor(BaseColorId) : Color.white;
            hasColor = material.HasProperty(ColorId);
            color = hasColor ? material.GetColor(ColorId) : Color.white;
            hasSurface = material.HasProperty(SurfaceId);
            surface = hasSurface ? material.GetFloat(SurfaceId) : 0f;
            hasSrcBlend = material.HasProperty(SrcBlendId);
            srcBlend = hasSrcBlend ? material.GetFloat(SrcBlendId) : 0f;
            hasDstBlend = material.HasProperty(DstBlendId);
            dstBlend = hasDstBlend ? material.GetFloat(DstBlendId) : 0f;
            hasZWrite = material.HasProperty(ZWriteId);
            zWrite = hasZWrite ? material.GetFloat(ZWriteId) : 0f;
            hasAlphaClip = material.HasProperty(AlphaClipId);
            alphaClip = hasAlphaClip ? material.GetFloat(AlphaClipId) : 0f;
            renderQueue = material.renderQueue;
            renderTypeTag = material.GetTag("RenderType", false, string.Empty);
            transparentKeyword = material.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT");
            alphaTestKeyword = material.IsKeywordEnabled("_ALPHATEST_ON");
        }

        public void FadeTo(float alpha, float lerp)
        {
            ConfigureTransparent();
            SetAlpha(Mathf.Lerp(GetCurrentAlpha(), alpha, lerp));
        }

        public void Restore()
        {
            if (hasBaseColor)
            {
                material.SetColor(BaseColorId, baseColor);
            }

            if (hasColor)
            {
                material.SetColor(ColorId, color);
            }

            if (hasSurface)
            {
                material.SetFloat(SurfaceId, surface);
            }

            if (hasSrcBlend)
            {
                material.SetFloat(SrcBlendId, srcBlend);
            }

            if (hasDstBlend)
            {
                material.SetFloat(DstBlendId, dstBlend);
            }

            if (hasZWrite)
            {
                material.SetFloat(ZWriteId, zWrite);
            }

            if (hasAlphaClip)
            {
                material.SetFloat(AlphaClipId, alphaClip);
            }

            material.SetOverrideTag("RenderType", renderTypeTag);
            material.renderQueue = renderQueue;
            SetKeyword("_SURFACE_TYPE_TRANSPARENT", transparentKeyword);
            SetKeyword("_ALPHATEST_ON", alphaTestKeyword);
        }

        private void ConfigureTransparent()
        {
            if (hasSurface)
            {
                material.SetFloat(SurfaceId, 1f);
            }

            if (hasSrcBlend)
            {
                material.SetFloat(SrcBlendId, (float)BlendMode.SrcAlpha);
            }

            if (hasDstBlend)
            {
                material.SetFloat(DstBlendId, (float)BlendMode.OneMinusSrcAlpha);
            }

            if (hasZWrite)
            {
                material.SetFloat(ZWriteId, 0f);
            }

            if (hasAlphaClip)
            {
                material.SetFloat(AlphaClipId, 0f);
            }

            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = (int)RenderQueue.Transparent;
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.DisableKeyword("_ALPHATEST_ON");
        }

        private float GetCurrentAlpha()
        {
            if (hasBaseColor)
            {
                return material.GetColor(BaseColorId).a;
            }

            if (hasColor)
            {
                return material.GetColor(ColorId).a;
            }

            return 1f;
        }

        private void SetAlpha(float alpha)
        {
            if (hasBaseColor)
            {
                Color nextBaseColor = material.GetColor(BaseColorId);
                nextBaseColor.a = alpha;
                material.SetColor(BaseColorId, nextBaseColor);
            }

            if (hasColor)
            {
                Color nextColor = material.GetColor(ColorId);
                nextColor.a = alpha;
                material.SetColor(ColorId, nextColor);
            }
        }

        private void SetKeyword(string keyword, bool enabled)
        {
            if (enabled)
            {
                material.EnableKeyword(keyword);
            }
            else
            {
                material.DisableKeyword(keyword);
            }
        }
    }
}
