using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

public sealed class InteractionHighlightRendererFeature : ScriptableRendererFeature
{
    [SerializeField] private Material maskMaterial;
    [SerializeField] private Material compositeMaterial;
    [SerializeField, Range(1f, 6f)] private float outlineWidth = 3f;
    [SerializeField, Range(0f, 2f)] private float outlineBrightness = 1f;
    [Tooltip("Radius of the soft glow in render-target pixels. Zero disables glow.")]
    [SerializeField, Range(0f, 32f)] private float glowRadius = 12f;
    [Tooltip("Additive glow strength. Zero keeps only the original outline and skips blur passes.")]
    [SerializeField, Range(0f, 4f)] private float glowIntensity = 1.25f;

    private HighlightPass highlightPass;

    public override void Create()
    {
        highlightPass = new HighlightPass
        {
            renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing
        };
        highlightPass.ConfigureInput(ScriptableRenderPassInput.Depth);
    }

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        if (maskMaterial == null || compositeMaterial == null || renderingData.cameraData.cameraType != CameraType.Game ||
            renderingData.cameraData.renderType != CameraRenderType.Base || !HasHighlightedObjects())
        {
            return;
        }

        highlightPass.Setup(maskMaterial, compositeMaterial, outlineWidth, outlineBrightness, glowRadius, glowIntensity);
        renderer.EnqueuePass(highlightPass);
    }

    private static bool HasHighlightedObjects()
    {
        IReadOnlyList<RendererInteractionHighlight> highlights = RendererInteractionHighlight.ActiveHighlights;
        for (int i = 0; i < highlights.Count; i++)
        {
            if (highlights[i] != null && highlights[i].IsHighlighted)
            {
                return true;
            }
        }

        return false;
    }

    private sealed class HighlightPass : ScriptableRenderPass
    {
        private static readonly int MaskTextureId = Shader.PropertyToID("_InteractionHighlightMask");
        private static readonly int MaskTexelSizeId = Shader.PropertyToID("_InteractionHighlightMask_TexelSize");
        private static readonly int OutlineSettingsId = Shader.PropertyToID("_InteractionOutlineSettings");
        private static readonly int GlowTextureId = Shader.PropertyToID("_InteractionGlowMask");
        private static readonly int GlowSettingsId = Shader.PropertyToID("_InteractionGlowSettings");
        private static readonly int BlurDirectionId = Shader.PropertyToID("_InteractionGlowBlurDirection");
        private static readonly int BlurSettingsId = Shader.PropertyToID("_InteractionGlowBlurSettings");
        private static readonly int BlitScaleBiasId = Shader.PropertyToID("_BlitScaleBias");

        private readonly List<Material> materialBuffer = new List<Material>();
        private readonly MaterialPropertyBlock horizontalBlurProperties = new MaterialPropertyBlock();
        private readonly MaterialPropertyBlock verticalBlurProperties = new MaterialPropertyBlock();
        private Material maskMaterial;
        private Material compositeMaterial;
        private Vector4 outlineSettings;
        private Vector4 glowSettings;

        public void Setup(Material mask, Material composite, float width, float brightness, float radius, float intensity)
        {
            maskMaterial = mask;
            compositeMaterial = composite;
            outlineSettings = new Vector4(width, brightness, 0f, 0f);
            glowSettings = new Vector4(Mathf.Max(0f, radius), Mathf.Max(0f, intensity), 0f, 0f);
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            UniversalResourceData resources = frameData.Get<UniversalResourceData>();
            UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();
            if (!resources.cameraDepthTexture.IsValid())
            {
                return;
            }

            // Keep the camera color in place; the final pass blends outline and additive glow over it.
            TextureDesc maskDescriptor = resources.activeColorTexture.GetDescriptor(renderGraph);
            maskDescriptor.name = "Interaction Highlight Mask";
            maskDescriptor.colorFormat = GraphicsFormat.R8G8B8A8_UNorm;
            maskDescriptor.depthBufferBits = DepthBits.None;
            maskDescriptor.msaaSamples = MSAASamples.None;
            maskDescriptor.bindTextureMS = false;
            maskDescriptor.filterMode = FilterMode.Bilinear;
            maskDescriptor.clearBuffer = true;
            maskDescriptor.clearColor = Color.clear;
            TextureHandle mask = renderGraph.CreateTexture(maskDescriptor);

            using (IRasterRenderGraphBuilder builder = renderGraph.AddRasterRenderPass<MaskPassData>("Interaction Highlight Mask", out MaskPassData data))
            {
                data.Material = maskMaterial;
                if (data.Draws == null)
                {
                    data.Draws = new List<DrawTarget>();
                }
                data.Draws.Clear();
                CollectDrawTargets(cameraData.camera, data.Draws);
                builder.UseTexture(resources.cameraDepthTexture, AccessFlags.Read);
                builder.SetRenderAttachment(mask, 0, AccessFlags.Write);
                builder.SetRenderFunc(static (MaskPassData passData, RasterGraphContext context) =>
                {
                    for (int i = 0; i < passData.Draws.Count; i++)
                    {
                        DrawTarget target = passData.Draws[i];
                        if (target.Renderer != null)
                        {
                            context.cmd.DrawRenderer(target.Renderer, passData.Material, target.Submesh, 0);
                        }
                    }
                });
            }

            bool glowEnabled = glowSettings.x > 0f && glowSettings.y > 0f && compositeMaterial.passCount >= 3;
            TextureHandle glowMask = mask;
            if (glowEnabled)
            {
                TextureDesc blurDescriptor = maskDescriptor;
                Vector2Int maskSize = blurDescriptor.CalculateFinalDimensions();
                blurDescriptor.sizeMode = TextureSizeMode.Explicit;
                blurDescriptor.width = Mathf.Max(1, (maskSize.x + 1) / 2);
                blurDescriptor.height = Mathf.Max(1, (maskSize.y + 1) / 2);
                blurDescriptor.clearBuffer = false;
                blurDescriptor.name = "Interaction Glow Horizontal";
                TextureHandle horizontalGlow = renderGraph.CreateTexture(blurDescriptor);
                blurDescriptor.name = "Interaction Glow Mask";
                glowMask = renderGraph.CreateTexture(blurDescriptor);

                // Keep samples at most two full-resolution pixels apart to avoid bands at larger radii.
                int sampleCount = Mathf.Clamp(Mathf.CeilToInt(glowSettings.x * 0.5f), 1, 16);
                float sampleStep = glowSettings.x / sampleCount;
                float variance = sampleCount * sampleCount;
                Vector4 blurSettings = new Vector4(sampleCount, Mathf.Exp(-4.5f / variance), Mathf.Exp(-9f / variance), 0f);
                horizontalBlurProperties.Clear();
                horizontalBlurProperties.SetVector(BlurDirectionId, new Vector4(sampleStep / maskSize.x, 0f, 0f, 0f));
                horizontalBlurProperties.SetVector(BlurSettingsId, blurSettings);
                verticalBlurProperties.Clear();
                verticalBlurProperties.SetVector(BlurDirectionId, new Vector4(0f, sampleStep / maskSize.y, 0f, 0f));
                verticalBlurProperties.SetVector(BlurSettingsId, blurSettings);

                renderGraph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(mask, horizontalGlow, compositeMaterial, 1,
                    horizontalBlurProperties, RenderGraphUtils.FullScreenGeometryType.ProceduralTriangle), "Interaction Glow Horizontal Blur");
                renderGraph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(horizontalGlow, glowMask, compositeMaterial, 2,
                    verticalBlurProperties, RenderGraphUtils.FullScreenGeometryType.ProceduralTriangle), "Interaction Glow Vertical Blur");
            }

            using (IRasterRenderGraphBuilder builder = renderGraph.AddRasterRenderPass<CompositePassData>("Interaction Outline", out CompositePassData data))
            {
                data.Material = compositeMaterial;
                data.Mask = mask;
                data.GlowMask = glowMask;
                data.OutlineSettings = outlineSettings;
                data.GlowSettings = glowEnabled ? glowSettings : Vector4.zero;
                if (data.Properties == null)
                {
                    data.Properties = new MaterialPropertyBlock();
                }
                builder.UseTexture(mask, AccessFlags.Read);
                if (glowEnabled)
                {
                    builder.UseTexture(glowMask, AccessFlags.Read);
                }
                builder.SetRenderAttachment(resources.activeColorTexture, 0, AccessFlags.ReadWrite);
                builder.SetRenderFunc(static (CompositePassData passData, RasterGraphContext context) =>
                {
                    Texture maskTexture = passData.Mask;
                    Texture glowTexture = passData.GlowMask;
                    passData.Properties.Clear();
                    passData.Properties.SetTexture(MaskTextureId, maskTexture);
                    passData.Properties.SetTexture(GlowTextureId, glowTexture);
                    passData.Properties.SetVector(MaskTexelSizeId, new Vector4(1f / maskTexture.width, 1f / maskTexture.height, maskTexture.width, maskTexture.height));
                    passData.Properties.SetVector(OutlineSettingsId, passData.OutlineSettings);
                    passData.Properties.SetVector(GlowSettingsId, passData.GlowSettings);
                    passData.Properties.SetVector(BlitScaleBiasId, new Vector4(1f, 1f, 0f, 0f));
                    context.cmd.DrawProcedural(Matrix4x4.identity, passData.Material, 0, MeshTopology.Triangles, 3, 1, passData.Properties);
                });
            }
        }

        private void CollectDrawTargets(Camera camera, List<DrawTarget> draws)
        {
            IReadOnlyList<RendererInteractionHighlight> highlights = RendererInteractionHighlight.ActiveHighlights;
            for (int i = 0; i < highlights.Count; i++)
            {
                RendererInteractionHighlight highlight = highlights[i];
                if (highlight == null || !highlight.IsHighlighted || highlight.TargetRenderers == null)
                {
                    continue;
                }

                Renderer[] renderers = highlight.TargetRenderers;
                for (int j = 0; j < renderers.Length; j++)
                {
                    Renderer target = renderers[j];
                    if (target == null || !target.enabled || !target.gameObject.activeInHierarchy ||
                        (camera.cullingMask & (1 << target.gameObject.layer)) == 0)
                    {
                        continue;
                    }

                    target.GetSharedMaterials(materialBuffer);
                    for (int k = 0; k < materialBuffer.Count; k++)
                    {
                        if (materialBuffer[k] != null)
                        {
                            draws.Add(new DrawTarget { Renderer = target, Submesh = k });
                        }
                    }
                }
            }
        }

        private sealed class MaskPassData
        {
            public Material Material;
            public List<DrawTarget> Draws;
        }

        private sealed class CompositePassData
        {
            public Material Material;
            public TextureHandle Mask;
            public TextureHandle GlowMask;
            public Vector4 OutlineSettings;
            public Vector4 GlowSettings;
            public MaterialPropertyBlock Properties;
        }

        private struct DrawTarget
        {
            public Renderer Renderer;
            public int Submesh;
        }
    }
}
