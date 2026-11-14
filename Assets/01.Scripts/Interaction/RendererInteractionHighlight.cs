using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class RendererInteractionHighlight : MonoBehaviour, IInteractionHighlight
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int GltfColorId = Shader.PropertyToID("baseColorFactor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int HighlightColorId = Shader.PropertyToID("_InteractionHighlightColor");
    private static readonly int HighlightStrengthId = Shader.PropertyToID("_InteractionHighlightStrength");
    private static readonly List<RendererInteractionHighlight> activeHighlights = new List<RendererInteractionHighlight>();

    [Tooltip("Visual renderers for this interaction. Leave empty to use renderers on this object and its children.")]
    [SerializeField] private Renderer[] targetRenderers;
    [SerializeField] private Color highlightColor = new Color(1f, 0.97f, 0.75f, 1f);
    [Tooltip("Strength of the outline. Does not change the original material color.")]
    [Range(0f, 1f)]
    [SerializeField] private float highlightStrength = 0.55f;

    private readonly List<RendererState> rendererStates = new List<RendererState>();
    private MonoBehaviour[] interactionBehaviours;
    private Collider[] interactionColliders;
    private bool isHighlighted;

    internal static IReadOnlyList<RendererInteractionHighlight> ActiveHighlights => activeHighlights;
    internal Renderer[] TargetRenderers => targetRenderers;
    internal bool IsHighlighted => isHighlighted && EffectsEnabled;
    private static bool EffectsEnabled => GameServices.Settings == null || GameServices.Settings.Runtime.Game.OutlineEffects;

    private void Awake()
    {
        if (targetRenderers == null || targetRenderers.Length == 0)
        {
            targetRenderers = GetComponentsInChildren<Renderer>(true);
        }
    }

    private void OnEnable()
    {
        if (!activeHighlights.Contains(this))
        {
            activeHighlights.Add(this);
        }
    }

    private void OnDisable()
    {
        activeHighlights.Remove(this);
        SetHighlighted(false);
    }

    private void LateUpdate()
    {
        if (!EffectsEnabled)
        {
            SetHighlighted(false);
            return;
        }

        if (isHighlighted)
        {
            RefreshColors();
        }
    }

    internal bool IsForPuzzle(PuzzleController controller)
    {
        if (controller == null)
        {
            return false;
        }

        if (interactionBehaviours == null)
        {
            interactionBehaviours = GetComponents<MonoBehaviour>();
        }

        for (int i = 0; i < interactionBehaviours.Length; i++)
        {
            if (interactionBehaviours[i] is PuzzleInteractable puzzle && puzzle.PuzzleController == controller)
            {
                return true;
            }
        }

        return false;
    }

    internal bool CanHighlight(GameObject actor, Vector3 playerPosition, float range, LayerMask interactionLayers)
    {
        if (!isActiveAndEnabled || !EffectsEnabled || actor == null)
        {
            return false;
        }

        if (interactionBehaviours == null)
        {
            interactionBehaviours = GetComponents<MonoBehaviour>();
        }

        if (!HasEnabledInteractionCollider(interactionLayers))
        {
            return false;
        }

        float squaredRange = range * range;
        for (int i = 0; i < interactionBehaviours.Length; i++)
        {
            MonoBehaviour behaviour = interactionBehaviours[i];
            if (behaviour == null || !behaviour.isActiveAndEnabled || !(behaviour is IInteractionTarget target))
            {
                continue;
            }

            Transform interactionTransform = target.InteractionTransform;
            if (interactionTransform == null || (interactionTransform.position - playerPosition).sqrMagnitude > squaredRange)
            {
                continue;
            }

            if (behaviour is IPointerInteractable pointerTarget && pointerTarget.CanPointerInteract(actor))
            {
                return true;
            }

            if (behaviour is IForwardInteractable forwardTarget && forwardTarget.CanForwardInteract(actor))
            {
                return true;
            }
        }

        return false;
    }

    private bool HasEnabledInteractionCollider(LayerMask interactionLayers)
    {
        if (interactionColliders == null)
        {
            interactionColliders = GetComponentsInChildren<Collider>(true);
        }

        for (int i = 0; i < interactionColliders.Length; i++)
        {
            Collider interactionCollider = interactionColliders[i];
            if (interactionCollider != null && interactionCollider.enabled && interactionCollider.gameObject.activeInHierarchy &&
                (interactionLayers.value & (1 << interactionCollider.gameObject.layer)) != 0)
            {
                return true;
            }
        }

        return false;
    }

    public void SetHighlighted(bool highlighted)
    {
        highlighted = highlighted && isActiveAndEnabled && EffectsEnabled;
        if (isHighlighted == highlighted)
        {
            return;
        }

        isHighlighted = highlighted;
        if (highlighted)
        {
            CaptureRendererStates();
            RefreshColors();
            return;
        }

        for (int i = 0; i < rendererStates.Count; i++)
        {
            RendererState state = rendererStates[i];
            if (state.Renderer == null)
            {
                continue;
            }

            for (int j = 0; j < state.Slots.Count; j++)
            {
                MaterialSlot slot = state.Slots[j];
                state.Renderer.SetPropertyBlock(slot.OriginalBlock.isEmpty ? null : slot.OriginalBlock, slot.MaterialIndex);
            }
        }

        rendererStates.Clear();
    }

    private void CaptureRendererStates()
    {
        if (targetRenderers == null)
        {
            return;
        }

        for (int i = 0; i < targetRenderers.Length; i++)
        {
            Renderer targetRenderer = targetRenderers[i];
            if (targetRenderer == null || rendererStates.Exists(state => state.Renderer == targetRenderer))
            {
                continue;
            }

            RendererState state = new RendererState(targetRenderer);
            targetRenderer.GetSharedMaterials(state.Materials);
            for (int j = 0; j < state.Materials.Count; j++)
            {
                Material material = state.Materials[j];
                if (material == null)
                {
                    continue;
                }

                int colorId = material.HasProperty(GltfColorId) ? GltfColorId :
                    material.HasProperty(BaseColorId) ? BaseColorId : ColorId;
                MaterialPropertyBlock originalBlock = new MaterialPropertyBlock();
                MaterialPropertyBlock highlightBlock = new MaterialPropertyBlock();
                targetRenderer.GetPropertyBlock(originalBlock, j);
                targetRenderer.GetPropertyBlock(highlightBlock, j);
                if (highlightBlock.isEmpty)
                {
                    // A material block replaces the renderer block, so preserve its other values too.
                    targetRenderer.GetPropertyBlock(highlightBlock);
                }

                state.Slots.Add(new MaterialSlot(j, colorId, originalBlock, highlightBlock));
            }

            rendererStates.Add(state);
        }
    }

    private void RefreshColors()
    {
        for (int i = 0; i < rendererStates.Count; i++)
        {
            RendererState state = rendererStates[i];
            if (state.Renderer == null)
            {
                continue;
            }

            state.Renderer.GetSharedMaterials(state.Materials);
            for (int j = 0; j < state.Slots.Count; j++)
            {
                MaterialSlot slot = state.Slots[j];
                if (slot.MaterialIndex >= state.Materials.Count)
                {
                    continue;
                }

                Material material = state.Materials[slot.MaterialIndex];
                if (material == null)
                {
                    continue;
                }

                Color baseColor = slot.HasOriginalColor ? slot.OriginalColor :
                    material.HasProperty(slot.ColorId) ? material.GetColor(slot.ColorId) : Color.white;
                Color color = highlightColor;
                // Camera occlusion can change material alpha while the object is highlighted.
                color.a *= baseColor.a;
                if (slot.HasAppliedColor && slot.AppliedColor == color && Mathf.Approximately(slot.AppliedStrength, highlightStrength))
                {
                    continue;
                }

                slot.HighlightBlock.SetColor(HighlightColorId, color);
                slot.HighlightBlock.SetFloat(HighlightStrengthId, highlightStrength);
                state.Renderer.SetPropertyBlock(slot.HighlightBlock, slot.MaterialIndex);
                slot.AppliedColor = color;
                slot.AppliedStrength = highlightStrength;
                slot.HasAppliedColor = true;
            }
        }
    }

    private sealed class RendererState
    {
        public readonly Renderer Renderer;
        public readonly List<Material> Materials = new List<Material>();
        public readonly List<MaterialSlot> Slots = new List<MaterialSlot>();

        public RendererState(Renderer renderer)
        {
            Renderer = renderer;
        }
    }

    private sealed class MaterialSlot
    {
        public readonly int MaterialIndex;
        public readonly int ColorId;
        public readonly MaterialPropertyBlock OriginalBlock;
        public readonly MaterialPropertyBlock HighlightBlock;
        public readonly bool HasOriginalColor;
        public readonly Color OriginalColor;
        public bool HasAppliedColor;
        public Color AppliedColor;
        public float AppliedStrength;

        public MaterialSlot(int materialIndex, int colorId, MaterialPropertyBlock originalBlock, MaterialPropertyBlock highlightBlock)
        {
            MaterialIndex = materialIndex;
            ColorId = colorId;
            OriginalBlock = originalBlock;
            HighlightBlock = highlightBlock;
            HasOriginalColor = highlightBlock.HasColor(colorId);
            OriginalColor = HasOriginalColor ? highlightBlock.GetColor(colorId) : Color.white;
        }
    }
}
