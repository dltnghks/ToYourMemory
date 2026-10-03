using UnityEngine;

[System.Serializable]
public sealed class RepairedSuitIconVariant
{
    [SerializeField] private FabricType cardigan;
    [SerializeField] private FabricType necktie;
    [SerializeField] private FabricType pants;
    [SerializeField] private Sprite icon;

    public Sprite Icon => icon;

    public bool Matches(RepairedSuitFabricData suitData)
    {
        return suitData != null && suitData.Matches(cardigan, necktie, pants);
    }
}
