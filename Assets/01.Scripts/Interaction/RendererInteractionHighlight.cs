using UnityEngine;

[DisallowMultipleComponent]
public sealed class RendererInteractionHighlight : MonoBehaviour, IInteractionHighlight
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    [SerializeField] private Renderer[] targetRenderers;
    [SerializeField] private Color highlightColor = new Color(1f, 0.85f, 0.25f, 1f);

    private MaterialPropertyBlock propertyBlock;

    private void Awake()
    {
        propertyBlock = new MaterialPropertyBlock();

        if (targetRenderers == null || targetRenderers.Length == 0)
        {
            targetRenderers = GetComponentsInChildren<Renderer>();
        }
    }

    private void OnDisable()
    {
        SetHighlighted(false);
    }

    public void SetHighlighted(bool highlighted)
    {
        if (targetRenderers == null)
        {
            return;
        }

        for (int i = 0; i < targetRenderers.Length; i++)
        {
            Renderer targetRenderer = targetRenderers[i];
            if (targetRenderer == null)
            {
                continue;
            }

            if (!highlighted)
            {
                targetRenderer.SetPropertyBlock(null);
                continue;
            }

            targetRenderer.GetPropertyBlock(propertyBlock);
            propertyBlock.SetColor(BaseColorId, highlightColor);
            propertyBlock.SetColor(ColorId, highlightColor);
            targetRenderer.SetPropertyBlock(propertyBlock);
        }
    }
}
