using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(UnityEngine.UI.Image))]
public sealed class UIPickupOutline : UnityEngine.UI.BaseMeshEffect, UnityEngine.UI.IMaterialModifier
{
    [SerializeField] private Material outlineMaterial;
    [Min(0f)]
    [SerializeField] private float outlineWidth = 3f;

    private const int OutlineDirectionCount = 8;
    private readonly List<UIVertex> sourceVertices = new List<UIVertex>();
    private readonly List<UIVertex> outlinedVertices = new List<UIVertex>();
    private Material renderingMaterial;
    private bool isHighlighted;
    private static bool EffectsEnabled => GameServices.Settings == null || GameServices.Settings.Runtime.Game.OutlineEffects;

    public void SetHighlighted(bool highlighted)
    {
        highlighted = highlighted && isActiveAndEnabled && EffectsEnabled && outlineMaterial != null;
        if (isHighlighted == highlighted)
        {
            return;
        }

        isHighlighted = highlighted;
        if (graphic != null)
        {
            graphic.SetVerticesDirty();
            graphic.SetMaterialDirty();
        }
    }

    public Material GetModifiedMaterial(Material baseMaterial)
    {
        if (!IsActive() || !isHighlighted || !EffectsEnabled || outlineMaterial == null || baseMaterial == null)
        {
            return baseMaterial;
        }

        if (renderingMaterial == null)
        {
            renderingMaterial = new Material(outlineMaterial)
            {
                name = "Pickup Outline (Instance)",
                hideFlags = HideFlags.HideAndDontSave
            };
        }

        // Preserve the Image's tint, stencil and clipping properties after UI masking.
        renderingMaterial.CopyPropertiesFromMaterial(baseMaterial);
        return renderingMaterial;
    }

    public override void ModifyMesh(UnityEngine.UI.VertexHelper vertexHelper)
    {
        if (!IsActive() || !isHighlighted || !EffectsEnabled || outlineMaterial == null || outlineWidth <= 0f)
        {
            return;
        }

        sourceVertices.Clear();
        outlinedVertices.Clear();
        vertexHelper.GetUIVertexStream(sourceVertices);
        int vertexCount = sourceVertices.Count;
        int requiredCapacity = vertexCount * (OutlineDirectionCount + 1);
        if (outlinedVertices.Capacity < requiredCapacity)
        {
            outlinedVertices.Capacity = requiredCapacity;
        }

        for (int direction = 0; direction < OutlineDirectionCount; direction++)
        {
            float angle = direction * Mathf.PI * 2f / OutlineDirectionCount;
            Vector3 offset = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * outlineWidth;
            for (int i = 0; i < vertexCount; i++)
            {
                UIVertex vertex = sourceVertices[i];
                vertex.position += offset;
                vertex.color = new Color32(255, 255, 255, vertex.color.a);
                // UV0.z marks silhouette copies without requiring extra Canvas channels.
                vertex.uv0.z = 1f;
                outlinedVertices.Add(vertex);
            }
        }

        for (int i = 0; i < vertexCount; i++)
        {
            UIVertex vertex = sourceVertices[i];
            vertex.uv0.z = 0f;
            outlinedVertices.Add(vertex);
        }

        vertexHelper.Clear();
        vertexHelper.AddUIVertexTriangleStream(outlinedVertices);
    }

    protected override void OnDisable()
    {
        isHighlighted = false;
        base.OnDisable();
        if (graphic != null)
        {
            graphic.SetMaterialDirty();
        }

        ReleaseMaterial();
    }

    protected override void OnDestroy()
    {
        ReleaseMaterial();
        base.OnDestroy();
    }

    private void ReleaseMaterial()
    {
        if (renderingMaterial == null)
        {
            return;
        }

        if (Application.isPlaying)
        {
            Destroy(renderingMaterial);
        }
        else
        {
            DestroyImmediate(renderingMaterial);
        }

        renderingMaterial = null;
    }
}
