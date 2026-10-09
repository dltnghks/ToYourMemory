using UnityEngine;

[System.Serializable]
public struct ItemPreviewTransform
{
    public Vector2 sizeDelta;
    public Vector2 pivot;
    public Vector3 localScale;
    public float rotationZ;
    public Vector2 pointerOffset;
    [Range(0.1f, 1f)]
    public float alpha;

    public static ItemPreviewTransform Default => new ItemPreviewTransform
    {
        sizeDelta = new Vector2(96f, 96f),
        pivot = new Vector2(0.5f, 0.5f),
        localScale = Vector3.one,
        rotationZ = 0f,
        pointerOffset = Vector2.zero,
        alpha = 0.86f
    };

    public bool IsValid => sizeDelta.x > 0f && sizeDelta.y > 0f && localScale != Vector3.zero;
}

[CreateAssetMenu(menuName = "ToYourMemory/Inventory/Item Definition", fileName = "ItemDefinition")]
public class ItemDefinition : ScriptableObject
{
    [Header("Identity")]
    [Tooltip("Stable id used by inventory saves and item lookups.")]
    [SerializeField] private string itemId;
    [Tooltip("Name shown in inventory UI and feedback messages.")]
    [SerializeField] private string displayName = "New Item";
    [TextArea]
    [Tooltip("Short player-facing description of the item.")]
    [SerializeField] private string description;
    [Tooltip("Optional icon shown by inventory UI.")]
    [SerializeField] private Sprite icon;
    [Tooltip("Optional larger sprite shown while using the item in a puzzle.")]
    [SerializeField] private Sprite preview;

    [Header("Item Acquired Popup")]
    [Tooltip("Use a custom color for this item's name in the acquisition popup.")]
    [SerializeField] private bool useCustomAcquiredTextColor;
    [SerializeField] private Color acquiredTextColor = Color.white;

    [Header("Puzzle Use Animation")]
    [Tooltip("Optional animation clip played when the item is used on a puzzle target.")]
    [SerializeField] private AnimationClip itemUseAnimationClip;

    [Header("Puzzle Interaction")]
    [Tooltip("Prevent placement puzzle pieces from being dragged while this item is selected.")]
    [SerializeField] private bool blockPuzzleObjectDrag;

    [Header("Puzzle Preview")]
    [SerializeField] private ItemPreviewTransform previewTransform = new ItemPreviewTransform
    {
        sizeDelta = new Vector2(96f, 96f),
        pivot = new Vector2(0.5f, 0.5f),
        localScale = Vector3.one,
        rotationZ = 0f,
        pointerOffset = Vector2.zero,
        alpha = 0.86f
    };

    [Header("Inventory")]
    [Tooltip("When enabled, multiple copies can occupy one inventory slot.")]
    [SerializeField] private bool stackable = true;
    [Min(1)]
    [Tooltip("Maximum quantity allowed when this item stacks.")]
    [SerializeField] private int maxStack = 99;

    public string ItemId => itemId;
    public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? name : displayName;
    public string Description => description;
    public Sprite Icon => icon;
    public Sprite Preview => preview;
    public bool UseCustomAcquiredTextColor => useCustomAcquiredTextColor;
    public Color AcquiredTextColor => acquiredTextColor;
    public AnimationClip ItemUseAnimationClip => itemUseAnimationClip;
    public bool BlockPuzzleObjectDrag => blockPuzzleObjectDrag;
    public ItemPreviewTransform PreviewTransform => previewTransform.IsValid
        ? previewTransform
        : ItemPreviewTransform.Default;
    public bool Stackable => stackable;
    public int MaxStack => stackable ? Mathf.Max(1, maxStack) : 1;

    public virtual Sprite GetIcon(IInventoryItemData data)
    {
        return icon;
    }

    public virtual Sprite GetPreview(IInventoryItemData data)
    {
        return preview != null ? preview : GetIcon(data);
    }

}
