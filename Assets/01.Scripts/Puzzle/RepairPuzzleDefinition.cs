using UnityEngine;

[CreateAssetMenu(menuName = "ToYourMemory/Puzzle/Repair Puzzle Definition", fileName = "RepairPuzzleDefinition")]
public sealed class RepairPuzzleDefinition : PuzzleDefinition
{
    [Header("Repair Suit Answer")]
    [SerializeField] private FabricType cardiganAnswer = FabricType.Striped;
    [SerializeField] private FabricType necktieAnswer = FabricType.Dot;
    [SerializeField] private FabricType pantsAnswer = FabricType.Check;

    public bool IsCorrect(RepairedSuitFabricData suitData)
    {
        return suitData != null && suitData.Matches(cardiganAnswer, necktieAnswer, pantsAnswer);
    }
}
