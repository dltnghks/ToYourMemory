using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Owns one gameplay camera's detection and temporary renderer material state.</summary>
public sealed class CameraOcclusionFader : IDisposable
{
    private RaycastHit[] hits = new RaycastHit[32];
    private Collider[] overlaps = new Collider[16];
    private readonly HashSet<Renderer> blockedRenderers = new HashSet<Renderer>();
    private readonly HashSet<Renderer> interactionRenderers = new HashSet<Renderer>();
    private readonly Dictionary<Renderer, FadeState> states = new Dictionary<Renderer, FadeState>();
    private readonly List<Renderer> releaseBuffer = new List<Renderer>();

    public void Update(Transform camera, Transform target, Transform ignoredRoot, float radius,
        LayerMask layers, float alpha, float speed, float releaseDelay, float deltaTime)
    {
        blockedRenderers.Clear();
        if (camera == null || target == null)
        {
            Dispose();
            return;
        }

        CollectInteractionRenderers();
        Vector3 direction = target.position - camera.position;
        float distance = direction.magnitude;
        radius = Mathf.Max(0.001f, radius);
        if (distance > 0.01f)
        {
            int count;
            // Grow only on saturation so dense areas do not silently lose blockers.
            while ((count = Physics.SphereCastNonAlloc(camera.position, radius, direction / distance,
                hits, distance, layers, QueryTriggerInteraction.Ignore)) == hits.Length)
            {
                Array.Resize(ref hits, hits.Length * 2);
            }

            for (int i = 0; i < count; i++)
            {
                Collect(hits[i].collider, ignoredRoot);
            }

            // A cast does not detect colliders already overlapping its starting sphere.
            while ((count = Physics.OverlapSphereNonAlloc(camera.position, radius, overlaps,
                layers, QueryTriggerInteraction.Ignore)) == overlaps.Length)
            {
                Array.Resize(ref overlaps, overlaps.Length * 2);
            }

            for (int i = 0; i < count; i++)
            {
                Collect(overlaps[i], ignoredRoot);
            }
        }

        Tick(blockedRenderers, alpha, speed, releaseDelay, deltaTime);
    }

    private void Collect(Collider collider, Transform ignoredRoot)
    {
        if (collider == null || (ignoredRoot != null && collider.transform.IsChildOf(ignoredRoot)))
        {
            return;
        }

        CameraOccluder occluder = collider.GetComponentInParent<CameraOccluder>();
        if (occluder != null)
        {
            occluder.CollectRenderers(blockedRenderers, ignoredRoot);
            return;
        }

        // Preserve compatibility with older props whose collider and renderer share a hierarchy.
        Renderer renderer = collider.GetComponentInParent<Renderer>();
        if (renderer != null && renderer.enabled && renderer.gameObject.activeInHierarchy &&
            (ignoredRoot == null || !renderer.transform.IsChildOf(ignoredRoot)))
        {
            blockedRenderers.Add(renderer);
        }
    }

    public void Tick(HashSet<Renderer> blocked, float alpha, float speed, float releaseDelay, float deltaTime)
    {
        float step = Mathf.Max(0f, deltaTime);
        foreach (Renderer renderer in blocked)
        {
            if (renderer != null && !IsInteractionRenderer(renderer) && !states.ContainsKey(renderer))
            {
                states.Add(renderer, new FadeState(renderer));
            }
        }

        releaseBuffer.Clear();
        foreach (KeyValuePair<Renderer, FadeState> entry in states)
        {
            FadeState state = entry.Value;
            if (entry.Key == null)
            {
                releaseBuffer.Add(entry.Key);
                continue;
            }

            if (IsInteractionRenderer(entry.Key))
            {
                releaseBuffer.Add(entry.Key);
                continue;
            }

            bool isBlocked = blocked.Contains(entry.Key);
            state.UnblockedTime = isBlocked ? 0f : state.UnblockedTime + step;
            bool shouldFade = isBlocked || state.UnblockedTime < Mathf.Max(0f, releaseDelay);
            float targetAlpha = shouldFade ? Mathf.Clamp01(alpha) : 1f;
            float blend = 1f - Mathf.Exp(-Mathf.Max(0.01f, speed) * step);
            state.Amount = Mathf.Lerp(state.Amount, targetAlpha, blend);
            if (Mathf.Abs(state.Amount - targetAlpha) < 0.001f)
            {
                state.Amount = targetAlpha;
            }
            state.Materials.SetOpacity(state.Amount);
            if (!shouldFade && state.Amount >= 1f)
            {
                releaseBuffer.Add(entry.Key);
            }
        }

        foreach (Renderer renderer in releaseBuffer)
        {
            states[renderer].Materials.Dispose();
            states.Remove(renderer);
        }
    }

    public void Dispose()
    {
        foreach (FadeState state in states.Values)
        {
            state.Materials.Dispose();
        }

        states.Clear();
        blockedRenderers.Clear();
        interactionRenderers.Clear();
        releaseBuffer.Clear();
    }

    private void CollectInteractionRenderers()
    {
        interactionRenderers.Clear();
        // Highlight mappings also cover interactive visuals stored outside the collider hierarchy.
        IReadOnlyList<RendererInteractionHighlight> highlights = RendererInteractionHighlight.ActiveHighlights;
        for (int i = 0; i < highlights.Count; i++)
        {
            Renderer[] renderers = highlights[i].TargetRenderers;
            if (renderers == null)
            {
                continue;
            }

            for (int j = 0; j < renderers.Length; j++)
            {
                if (renderers[j] != null)
                {
                    interactionRenderers.Add(renderers[j]);
                }
            }
        }
    }

    private bool IsInteractionRenderer(Renderer renderer)
    {
        return interactionRenderers.Contains(renderer) ||
            renderer.GetComponentInParent<IInteractionTarget>(true) != null;
    }

    private sealed class FadeState
    {
        public readonly OcclusionMaterialState Materials;
        public float Amount = 1f;
        public float UnblockedTime;

        public FadeState(Renderer renderer)
        {
            Materials = new OcclusionMaterialState(renderer);
        }
    }
}
