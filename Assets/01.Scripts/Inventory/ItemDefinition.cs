using UnityEngine;

[CreateAssetMenu(menuName = "ToYourMemory/Inventory/Item Definition", fileName = "ItemDefinition")]
public sealed class ItemDefinition : ScriptableObject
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
    public bool Stackable => stackable;
    public int MaxStack => stackable ? Mathf.Max(1, maxStack) : 1;
}
