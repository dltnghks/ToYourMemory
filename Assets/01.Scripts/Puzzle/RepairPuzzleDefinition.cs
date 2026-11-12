using UnityEngine;

[CreateAssetMenu(menuName = "ToYourMemory/Puzzle/Repair Puzzle Definition", fileName = "RepairPuzzleDefinition")]
public sealed class RepairPuzzleDefinition : PuzzleDefinition
{
    [Header("Repair Suit Answer")]
    [SerializeField] private FabricType cardiganAnswer = FabricType.Dot;
    [SerializeField] private FabricType necktieAnswer = FabricType.Striped;
    [SerializeField] private FabricType pantsAnswer = FabricType.Check;

    public bool IsCorrect(RepairedSuitFabricData suitData)
    {
        return suitData != null && suitData.Matches(cardiganAnswer, necktieAnswer, pantsAnswer);
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    internal FabricType GetDevelopmentAnswer(string garmentId)
    {
        switch (garmentId)
        {
            case RepairedSuitFabricData.CardiganId: return cardiganAnswer;
            case RepairedSuitFabricData.NecktieId: return necktieAnswer;
            case RepairedSuitFabricData.PantsId: return pantsAnswer;
            default: return FabricType.None;
        }
    }
#endif
}
