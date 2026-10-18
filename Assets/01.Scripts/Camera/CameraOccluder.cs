using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class CameraOccluder : MonoBehaviour
{
    private enum CameraCollisionMode
    {
        FollowFade = 0,
        Block = 1,
        Ignore = 2
    }

    [Tooltip("Fade the mapped visuals when they obstruct the player. Camera collision is configured separately.")]
    [SerializeField] private bool fadeEnabled = true;
    [Tooltip("Visuals affected by this collision group, even when stored in another hierarchy.")]
    [SerializeField] private Renderer[] renderers = new Renderer[0];
    [Tooltip("Block or ignore camera collision independently of fading. Follow Fade preserves existing settings: faded groups do not block the camera.")]
    [SerializeField] private CameraCollisionMode cameraCollision = CameraCollisionMode.FollowFade;

    public bool FadeEnabled => fadeEnabled;
    public IReadOnlyList<Renderer> Renderers => renderers;
    public bool BlocksCamera => cameraCollision == CameraCollisionMode.Block ||
        (cameraCollision == CameraCollisionMode.FollowFade && !fadeEnabled);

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
