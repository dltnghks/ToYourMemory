using UnityEngine;

[CreateAssetMenu(menuName = "ToYourMemory/Puzzle/Keypad Puzzle Definition", fileName = "KeypadPuzzleDefinition")]
public sealed class KeypadPuzzleDefinition : PuzzleDefinition
{
    [Header("Keypad Answer")]
    [Tooltip("Enter digits in keypad order. The length must match the number of keypads in the popup.")]
    [SerializeField] private string answerCode;

    public string AnswerCode => answerCode;
}
