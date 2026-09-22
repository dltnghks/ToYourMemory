using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class CameraOccluder : MonoBehaviour
{
    [Tooltip("Disable for invisible boundaries and floors that must remain opaque.")]
    [SerializeField] private bool fadeEnabled = true;
    [Tooltip("Visuals affected by this collision group, even when stored in another hierarchy.")]
    [SerializeField] private Renderer[] renderers = new Renderer[0];

    public bool FadeEnabled => fadeEnabled;
    public IReadOnlyList<Renderer> Renderers => renderers;

    public void CollectRenderers(HashSet<Renderer> results, Transform ignoredRoot)
    {
        if (!isActiveAndEnabled || !fadeEnabled)
        {
            return;
        }

        foreach (Renderer renderer in renderers)
        {
            if (renderer != null && renderer.enabled && renderer.gameObject.activeInHierarchy &&
                (ignoredRoot == null || !renderer.transform.IsChildOf(ignoredRoot)))
            {
                results.Add(renderer);
            }
        }
    }
}
