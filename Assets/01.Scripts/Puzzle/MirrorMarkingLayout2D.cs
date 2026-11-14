using UnityEngine;

public sealed class MirrorMarkingLayout2D : ScriptableObject
{
    [SerializeField, HideInInspector] private Vector4 lineMappingX = new Vector4(1f, 0f, 0f, 0f);
    [SerializeField, HideInInspector] private Vector4 lineMappingY = new Vector4(0f, 1f, 0f, 0f);
    [SerializeField, HideInInspector] private Vector4 dotMappingX = new Vector4(1f, 0f, 0f, 0f);
    [SerializeField, HideInInspector] private Vector4 dotMappingY = new Vector4(0f, 1f, 0f, 0f);
    [SerializeField, HideInInspector] private bool lineVisible = true;
    [SerializeField, HideInInspector] private bool dotVisible = true;

    public event System.Action Changed;

    public Vector4 LineMappingX { get { return lineMappingX; } }
    public Vector4 LineMappingY { get { return lineMappingY; } }
    public Vector4 DotMappingX { get { return dotMappingX; } }
    public Vector4 DotMappingY { get { return dotMappingY; } }
    public bool LineVisible { get { return lineVisible; } }
    public bool DotVisible { get { return dotVisible; } }

    public void SetLineProjection(Vector4 rowX, Vector4 rowY, bool visible = true)
    {
        lineMappingX = rowX;
        lineMappingY = rowY;
        lineVisible = visible;
        NotifyChanged();
    }

    public void SetDotProjection(Vector4 rowX, Vector4 rowY, bool visible = true)
    {
        dotMappingX = rowX;
        dotMappingY = rowY;
        dotVisible = visible;
        NotifyChanged();
    }

    private void OnValidate() { NotifyChanged(); }

    private void NotifyChanged()
    {
        System.Action changed = Changed;
        if (changed != null) { changed(); }
    }

    public void ApplyTo(Material material)
    {
        if (material == null) { return; }
        material.SetVector("_LineMappingX", lineMappingX);
        material.SetVector("_LineMappingY", lineMappingY);
        material.SetVector("_DotMappingX", dotMappingX);
        material.SetVector("_DotMappingY", dotMappingY);
        material.SetFloat("_LineVisible", lineVisible ? 1f : 0f);
        material.SetFloat("_DotVisible", dotVisible ? 1f : 0f);
        material.SetFloat("_MarkingEnabled", 1f);
    }
}
