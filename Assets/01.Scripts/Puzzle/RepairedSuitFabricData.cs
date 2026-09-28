using System.Collections.Generic;

public sealed class RepairedSuitFabricData : IInventoryItemData
{
    public const string CardiganId = "Cardigan";
    public const string NecktieId = "Necktie";
    public const string PantsId = "Pants";

    private readonly Dictionary<string, FabricType> fabricByGarment;

    public RepairedSuitFabricData(IReadOnlyDictionary<string, FabricType> fabrics)
    {
        fabricByGarment = new Dictionary<string, FabricType>(fabrics);
    }

    public bool TryGetFabric(string garmentId, out FabricType fabricType)
    {
        if (!string.IsNullOrWhiteSpace(garmentId) &&
            fabricByGarment.TryGetValue(garmentId, out fabricType))
        {
            return true;
        }

        fabricType = FabricType.None;
        return false;
    }

    public bool Matches(FabricType cardigan, FabricType necktie, FabricType pants)
    {
        return TryGetFabric(CardiganId, out FabricType cardiganFabric) &&
               TryGetFabric(NecktieId, out FabricType necktieFabric) &&
               TryGetFabric(PantsId, out FabricType pantsFabric) &&
               cardiganFabric == cardigan &&
               necktieFabric == necktie &&
               pantsFabric == pants;
    }
}
