using UnityEngine;

[ExecuteAlways]
[DisallowMultipleComponent]
[RequireComponent(typeof(UnityEngine.UI.Image))]
public sealed class MirrorMarkingBackground : MonoBehaviour, UnityEngine.UI.IMaterialModifier
{
    [SerializeField] private UnityEngine.UI.Image targetImage;
    [SerializeField] private MirrorMarkingLayout2D layout;
    [SerializeField] private Material backgroundMaterial;
    [SerializeField] private MirrorPuzzlePopup sourcePopup;

    private Material runtimeMaterial;
    private Material baseMaterial;
    private MirrorMarkingLayout2D subscribedLayout;
    private MirrorMarkingLayout2D projectedLayout;

    public MirrorMarkingLayout2D Layout
    {
        get { return layout; }
        set
        {
            layout = value;
            SubscribeLayout();
            ApplyLayout();
            SetMaterialDirty();
        }
    }

    public Material GetModifiedMaterial(Material sourceMaterial)
    {
        if (!isActiveAndEnabled || sourceMaterial == null) { return sourceMaterial; }
        if (runtimeMaterial == null || baseMaterial != sourceMaterial)
        {
            ReleaseMaterial();
            baseMaterial = sourceMaterial;
            runtimeMaterial = new Material(sourceMaterial) { hideFlags = HideFlags.DontSave };
        }
        ApplyLayout();
        return runtimeMaterial;
    }

    private void OnEnable() { SubscribeLayout(); SetMaterialDirty(); }
    private void LateUpdate() { ApplyLayout(); }
    private void OnValidate() { if (isActiveAndEnabled) { SubscribeLayout(); SetMaterialDirty(); } }

    private void OnDisable()
    {
        UnsubscribeLayout();
        ReleaseMaterial();
        ReleaseProjection();
        SetMaterialDirty();
    }

    private void OnDestroy() { ReleaseMaterial(); ReleaseProjection(); }

    private void SubscribeLayout()
    {
        if (subscribedLayout == layout) { return; }
        UnsubscribeLayout();
        subscribedLayout = layout;
        if (subscribedLayout != null) { subscribedLayout.Changed += OnLayoutChanged; }
    }

    private void UnsubscribeLayout()
    {
        if (subscribedLayout != null) { subscribedLayout.Changed -= OnLayoutChanged; }
        subscribedLayout = null;
    }

    private void OnLayoutChanged()
    {
        ApplyLayout();
        SetMaterialDirty();
    }

    private void ApplyLayout()
    {
        if (runtimeMaterial == null) { return; }
        MirrorMarkingLayout2D appliedLayout = layout;
        if (sourcePopup != null)
        {
            if (projectedLayout == null)
            {
                projectedLayout = ScriptableObject.CreateInstance<MirrorMarkingLayout2D>();
                projectedLayout.hideFlags = HideFlags.DontSave;
            }
            if (sourcePopup.ProjectMarkingsTo(projectedLayout)) { appliedLayout = projectedLayout; }
        }
        if (appliedLayout != null) { appliedLayout.ApplyTo(runtimeMaterial); }
        else { runtimeMaterial.SetFloat("_MarkingEnabled", 0f); }
    }

    private void SetMaterialDirty()
    {
        if (targetImage == null) { targetImage = GetComponent<UnityEngine.UI.Image>(); }
        if (targetImage != null) { targetImage.SetMaterialDirty(); }
    }

    private void ReleaseMaterial()
    {
        baseMaterial = null;
        if (runtimeMaterial != null)
        {
            if (Application.isPlaying) { Destroy(runtimeMaterial); }
            else { DestroyImmediate(runtimeMaterial); }
            runtimeMaterial = null;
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
