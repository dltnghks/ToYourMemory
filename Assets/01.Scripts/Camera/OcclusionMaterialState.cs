using System;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Never modifies source materials; restores slots and destroys only owned clones.</summary>
public sealed class OcclusionMaterialState : IDisposable
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int GltfColorId = Shader.PropertyToID("baseColorFactor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private readonly Renderer renderer;
    private readonly Material[] originals;
    private readonly Material[] instances;
    private readonly int[] colorIds;
    private readonly Color[] colors;
    private bool disposed;

    public OcclusionMaterialState(Renderer renderer)
    {
        this.renderer = renderer;
        originals = renderer.sharedMaterials;
        instances = new Material[originals.Length];
        colorIds = new int[originals.Length];
        colors = new Color[originals.Length];
        for (int i = 0; i < originals.Length; i++)
        {
            Material source = originals[i];
            if (source == null)
            {
                continue;
            }

            int colorId = source.HasProperty(GltfColorId) ? GltfColorId :
                source.HasProperty(BaseColorId) ? BaseColorId : ColorId;
            if (!source.HasProperty(colorId) || !source.HasProperty("_Surface") ||
                !source.HasProperty("_SrcBlend") || !source.HasProperty("_DstBlend"))
            {
                instances[i] = source;
                continue;
            }

            Material instance = new Material(source)
            {
                name = source.name + " (Camera Occlusion)",
                hideFlags = HideFlags.DontSave
            };
            instances[i] = instance;
            colorIds[i] = colorId;
            colors[i] = source.GetColor(colorId);
            SetFloat(instance, "_Surface", 1f);
            SetFloat(instance, "_Blend", 0f);
            SetFloat(instance, "_SrcBlend", (float)BlendMode.SrcAlpha);
            SetFloat(instance, "_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            SetFloat(instance, "_SrcBlendAlpha", (float)BlendMode.One);
            SetFloat(instance, "_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            SetFloat(instance, "_ZWrite", 0f);
            SetFloat(instance, "_AlphaClip", 0f);
            SetFloat(instance, "_AlphaToMask", 0f);
            instance.SetOverrideTag("RenderType", "Transparent");
            instance.renderQueue = (int)RenderQueue.Transparent;
            instance.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            instance.DisableKeyword("_ALPHATEST_ON");
            instance.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            instance.DisableKeyword("_ALPHAMODULATE_ON");
            instance.SetShaderPassEnabled("DepthOnly", false);
            instance.SetShaderPassEnabled("DepthNormals", false);
            instance.SetShaderPassEnabled("DepthNormalsOnly", false);
        }

        renderer.sharedMaterials = instances;
    }

    public void SetOpacity(float amount)
    {
        if (disposed)
        {
            return;
        }

        for (int i = 0; i < instances.Length; i++)
        {
            if (instances[i] == null || instances[i] == originals[i])
            {
                continue;
            }

            Color color = colors[i];
            color.a *= Mathf.Clamp01(amount);
            instances[i].SetColor(colorIds[i], color);
        }
    }

    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;
        if (renderer != null)
        {
            Material[] current = renderer.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < current.Length && i < instances.Length; i++)
            {
                if (current[i] == instances[i] && instances[i] != originals[i])
                {
                    current[i] = originals[i];
                    changed = true;
                }
            }

            if (changed)
            {
                renderer.sharedMaterials = current;
            }
        }

        for (int i = 0; i < instances.Length; i++)
        {
            if (instances[i] == null || instances[i] == originals[i])
            {
                continue;
            }

            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(instances[i]);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(instances[i]);
            }
        }
    }

    private static void SetFloat(Material material, string property, float value)
    {
        if (material.HasProperty(property))
        {
            material.SetFloat(property, value);
        }
    }
}
