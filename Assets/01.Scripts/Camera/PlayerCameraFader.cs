using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Fades only the toy model when the gameplay camera gets too close.</summary>
public sealed class PlayerCameraFader : IDisposable
{
    private readonly List<Renderer> renderers = new List<Renderer>();
    private readonly List<OcclusionMaterialState> materials = new List<OcclusionMaterialState>();
    private float opacity = 1f;

    public void Initialize(Transform playerRoot, Renderer[] targets)
    {
        Dispose();
        if (playerRoot == null)
        {
            return;
        }

        Renderer[] candidates = targets != null && targets.Length > 0
            ? targets
            : playerRoot.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < candidates.Length; i++)
        {
            Renderer renderer = candidates[i];
            if (renderer != null && renderer.transform.IsChildOf(playerRoot) &&
                (renderer is MeshRenderer || renderer is SkinnedMeshRenderer) && !renderers.Contains(renderer))
            {
                renderers.Add(renderer);
            }
        }
    }

    public void Update(float distance, float startDistance, float endDistance,
        float minimumAlpha, float speed, float deltaTime)
    {
        float amount = Mathf.InverseLerp(endDistance, startDistance, distance);
        amount = Mathf.SmoothStep(0f, 1f, amount);
        float targetOpacity = Mathf.Lerp(Mathf.Clamp01(minimumAlpha), 1f, amount);
        float blend = 1f - Mathf.Exp(-Mathf.Max(0.01f, speed) * Mathf.Max(0f, deltaTime));
        opacity = Mathf.Lerp(opacity, targetOpacity, blend);
        if (targetOpacity >= 1f && opacity >= 0.999f)
        {
            Restore();
            return;
        }

        if (materials.Count == 0)
        {
            for (int i = 0; i < renderers.Count; i++)
            {
                if (renderers[i] != null)
                {
                    materials.Add(new OcclusionMaterialState(renderers[i]));
                }
            }
        }

        for (int i = 0; i < materials.Count; i++)
        {
            materials[i].SetOpacity(opacity);
        }
    }

    public void Restore()
    {
        for (int i = 0; i < materials.Count; i++)
        {
            materials[i].Dispose();
        }

        materials.Clear();
        opacity = 1f;
    }

    public void Dispose()
    {
        Restore();
        renderers.Clear();
    }
}
