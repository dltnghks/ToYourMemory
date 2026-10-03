using UnityEngine;

[CreateAssetMenu(menuName = "ToYourMemory/Inventory/Repaired Suit Item Definition", fileName = "RepairedSuitItemDefinition")]
public sealed class RepairedSuitItemDefinition : ItemDefinition
{
    [Header("Repaired Suit Images")]
    [Tooltip("The inventory image for each cardigan, necktie and pants fabric combination.")]
    [SerializeField] private RepairedSuitIconVariant[] suitIconVariants = new RepairedSuitIconVariant[0];

    public override Sprite GetIcon(IInventoryItemData data)
    {
        Sprite variant = FindSuitIcon(data as RepairedSuitFabricData);
        return variant != null ? variant : base.GetIcon(data);
    }

    public override Sprite GetPreview(IInventoryItemData data)
    {
        Sprite variant = FindSuitIcon(data as RepairedSuitFabricData);
        return variant != null ? variant : base.GetPreview(data);
    }

    private Sprite FindSuitIcon(RepairedSuitFabricData suitData)
    {
        if (suitData == null || suitIconVariants == null)
        {
            return null;
        }

        for (int i = 0; i < suitIconVariants.Length; i++)
        {
            RepairedSuitIconVariant variant = suitIconVariants[i];
            if (variant != null && variant.Icon != null && variant.Matches(suitData))
            {
                return variant.Icon;
            }
        }

        return null;
    }
}
