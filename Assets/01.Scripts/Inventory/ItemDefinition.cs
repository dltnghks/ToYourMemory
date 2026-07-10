using UnityEngine;

[CreateAssetMenu(menuName = "ToYourMemory/Inventory/Item Definition", fileName = "ItemDefinition")]
public sealed class ItemDefinition : ScriptableObject
{
    [Header("Identity")]
    [Tooltip("Stable id used by inventory saves and item lookups.")]
    [SerializeField] private string itemId;
    [Tooltip("Name shown in inventory UI and feedback messages.")]
    [SerializeField] private string displayName = "New Item";
    [SerializeField] private LocalizedText localizedDisplayName;
    [TextArea]
    [Tooltip("Short player-facing description of the item.")]
    [SerializeField] private string description;
    [SerializeField] private LocalizedText localizedDescription;
    [Tooltip("Optional icon shown by inventory UI.")]
    [SerializeField] private Sprite icon;

    [Header("Inventory")]
    [Tooltip("When enabled, multiple copies can occupy one inventory slot.")]
    [SerializeField] private bool stackable = true;
    [Min(1)]
    [Tooltip("Maximum quantity allowed when this item stacks.")]
    [SerializeField] private int maxStack = 99;

    public string ItemId => itemId;
    public string DisplayName => LocalizationManager.ResolveText(DisplayNameText, string.IsNullOrWhiteSpace(displayName) ? name : displayName);
    public LocalizedText DisplayNameText => localizedDisplayName.IsEmpty
        ? new LocalizedText(GetDefaultKey("name"), string.IsNullOrWhiteSpace(displayName) ? name : displayName)
        : localizedDisplayName;
    public string Description => LocalizationManager.ResolveText(DescriptionText, description);
    public LocalizedText DescriptionText => localizedDescription.IsEmpty
        ? new LocalizedText(GetDefaultKey("description"), description)
        : localizedDescription;
    public Sprite Icon => icon;
    public bool Stackable => stackable;
    public int MaxStack => stackable ? Mathf.Max(1, maxStack) : 1;

    private string GetDefaultKey(string suffix)
    {
        string id = string.IsNullOrWhiteSpace(itemId) ? name : itemId;
        return $"item.{id}.{suffix}";
    }
}
