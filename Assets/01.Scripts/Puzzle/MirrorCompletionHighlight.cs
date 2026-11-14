using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(UnityEngine.UI.Image))]
public sealed class MirrorCompletionHighlight : MonoBehaviour
{
    [SerializeField] private UnityEngine.UI.Image highlightImage;
    [SerializeField] private Material highlightMaterial;
    [SerializeField] private MirrorMarkingLayout2D markingLayout;
    [SerializeField] private MirrorPuzzlePopup sourcePopup;
    [SerializeField] private float fadeInDuration = 0.2f;
    [SerializeField] private float fadeOutDuration = 0.25f;

    private static readonly int ElapsedTimeId = Shader.PropertyToID("_ElapsedTime");
    private static readonly int IntensityId = Shader.PropertyToID("_Intensity");

    private Material runtimeMaterial;
    private Material originalMaterial;
    private MirrorMarkingLayout2D projectedLayout;
    private float elapsedTime;
    private float playDuration;

    public bool IsPlaying { get; private set; }

    public void Play(float duration)
    {
        ResetPresentation();
        if (!isActiveAndEnabled || highlightImage == null || highlightMaterial == null || duration <= 0f)
        {
            return;
        }

        if (runtimeMaterial == null)
        {
            runtimeMaterial = new Material(highlightMaterial) { hideFlags = HideFlags.DontSave };
        }

        originalMaterial = highlightImage.material;
        highlightImage.material = runtimeMaterial;
        elapsedTime = 0f;
        playDuration = duration;
        IsPlaying = true;
        highlightImage.enabled = true;
        ApplyParameters(0f);
    }

    public void ResetPresentation()
    {
        IsPlaying = false;
        if (highlightImage != null)
        {
            highlightImage.enabled = false;
            if (runtimeMaterial != null && highlightImage.material == runtimeMaterial)
            {
                highlightImage.material = originalMaterial;
            }
        }
        originalMaterial = null;
    }

    private void Update()
    {
        if (!IsPlaying)
        {
            return;
        }

        elapsedTime += Time.unscaledDeltaTime;
        if (elapsedTime >= playDuration)
        {
            ResetPresentation();
            return;
        }

        float fadeIn = fadeInDuration > 0f ? Mathf.Clamp01(elapsedTime / fadeInDuration) : 1f;
        float fadeOut = fadeOutDuration > 0f ? Mathf.Clamp01((playDuration - elapsedTime) / fadeOutDuration) : 1f;
        ApplyParameters(Mathf.Min(fadeIn, fadeOut));
    }

    private void ApplyParameters(float intensity)
    {
        runtimeMaterial.SetFloat(ElapsedTimeId, elapsedTime);
        runtimeMaterial.SetFloat(IntensityId, intensity);
        ApplyMarkingLayout(runtimeMaterial);

        Material renderingMaterial = highlightImage.materialForRendering;
        if (renderingMaterial != null && renderingMaterial != runtimeMaterial)
        {
            renderingMaterial.SetFloat(ElapsedTimeId, elapsedTime);
            renderingMaterial.SetFloat(IntensityId, intensity);
            ApplyMarkingLayout(renderingMaterial);
        }
    }

    private void ApplyMarkingLayout(Material material)
    {
        MirrorMarkingLayout2D appliedLayout = markingLayout;
        if (sourcePopup != null)
        {
            if (projectedLayout == null)
            {
                projectedLayout = ScriptableObject.CreateInstance<MirrorMarkingLayout2D>();
                projectedLayout.hideFlags = HideFlags.DontSave;
            }
            if (sourcePopup.ProjectMarkingsTo(projectedLayout)) { appliedLayout = projectedLayout; }
        }
        if (appliedLayout != null) { appliedLayout.ApplyTo(material); }
        else { material.SetFloat("_MarkingEnabled", 0f); }
    }

    private void OnDisable()
    {
        ResetPresentation();
        ReleaseProjection();
    }

    private void OnDestroy()
    {
        ResetPresentation();
        ReleaseProjection();
        if (runtimeMaterial != null)
        {
            if (Application.isPlaying) { Destroy(runtimeMaterial); }
            else { DestroyImmediate(runtimeMaterial); }
        }
    }

    private void ReleaseProjection()
    {
        if (projectedLayout == null) { return; }
        if (Application.isPlaying) { Destroy(projectedLayout); }
        else { DestroyImmediate(projectedLayout); }
        projectedLayout = null;
    }
}
