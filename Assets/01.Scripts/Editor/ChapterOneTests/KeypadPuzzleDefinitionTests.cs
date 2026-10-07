using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

[Category("CH1")]
public sealed class KeypadPuzzleDefinitionTests
{
    private const string PuzzleDirectory = "Assets/08.ScriptableObjects/Core/ChapterContent/Attic/Puzzle/";

    [TestCase("Attic_DeskLock", 3, typeof(DeskLockPuzzlePopup))]
    [TestCase("Attic_TreasureChest", 4, typeof(TreasureChestPuzzlePopup))]
    public void Popup_UsesAnswerFromPuzzleDefinition(
        string assetName, int digitCount, System.Type popupType)
    {
        KeypadPuzzleDefinition source = AssetDatabase.LoadAssetAtPath<KeypadPuzzleDefinition>(
            PuzzleDirectory + assetName + ".asset");
        Assert.That(source, Is.Not.Null, assetName + " must use KeypadPuzzleDefinition.");
        string originalAnswer = source.AnswerCode;
        Assert.That(originalAnswer, Has.Length.EqualTo(digitCount));
        for (int i = 0; i < originalAnswer.Length; i++)
        {
            Assert.That(originalAnswer[i] >= '0' && originalAnswer[i] <= '9', Is.True);
        }

        string changedAnswer = ((originalAnswer[0] - '0' + 1) % 10) + originalAnswer.Substring(1);
        Assert.That(source.PopupPrefab, Is.TypeOf(popupType));

        KeypadPuzzleDefinition definition = Object.Instantiate(source);
        GameObject controllerObject = new GameObject("KeypadPuzzleDefinitionTests.Controller");
        GameObject popupObject = null;
        try
        {
            SerializedObject definitionSettings = new SerializedObject(definition);
            definitionSettings.FindProperty("answerCode").stringValue = changedAnswer;
            definitionSettings.FindProperty("rewards").ClearArray();
            definitionSettings.ApplyModifiedPropertiesWithoutUndo();

            PuzzleController controller = controllerObject.AddComponent<PuzzleController>();
            SerializedObject controllerSettings = new SerializedObject(controller);
            controllerSettings.FindProperty("definition").objectReferenceValue = definition;
            controllerSettings.FindProperty("state").enumValueIndex = (int)PuzzleState.InProgress;
            controllerSettings.ApplyModifiedPropertiesWithoutUndo();

            popupObject = Object.Instantiate(source.PopupPrefab.gameObject);
            PuzzlePopupBase popup = popupObject.GetComponent<PuzzlePopupBase>();
            SerializedObject popupSettings = new SerializedObject(popup);
            Assert.That(popupSettings.FindProperty("answerCode"), Is.Null,
                "The popup prefab must not own a separate answer.");
            SerializedProperty keypadReferences = popupSettings.FindProperty("keypads");
            Assert.That(keypadReferences.arraySize, Is.EqualTo(changedAnswer.Length));
            popup.InitializePuzzle(controller);

            SetKeypads(keypadReferences, originalAnswer);
            CheckAnswer(popup);
            Assert.That(controller.State, Is.EqualTo(PuzzleState.InProgress),
                "The old prefab answer must not complete a puzzle after its SO answer changes.");

            controllerSettings.Update();
            controllerSettings.FindProperty("state").enumValueIndex = (int)PuzzleState.Available;
            controllerSettings.ApplyModifiedPropertiesWithoutUndo();
            SetKeypads(keypadReferences, changedAnswer);
            CheckAnswer(popup);
            Assert.That(controller.State, Is.EqualTo(PuzzleState.Available),
                "The matching code must not complete a puzzle during initialization.");

            controllerSettings.Update();
            controllerSettings.FindProperty("state").enumValueIndex = (int)PuzzleState.InProgress;
            controllerSettings.ApplyModifiedPropertiesWithoutUndo();
            CheckAnswer(popup);
            Assert.That(controller.State, Is.EqualTo(PuzzleState.Completed));
            Assert.That(source.AnswerCode, Is.EqualTo(originalAnswer),
                "Changing a puzzle instance must not change its source SO.");
        }
        finally
        {
            if (popupObject != null)
            {
                Object.DestroyImmediate(popupObject);
            }

            Object.DestroyImmediate(controllerObject);
            Object.DestroyImmediate(definition);
        }
    }

    private static void SetKeypads(SerializedProperty references, string code)
    {
        for (int i = 0; i < code.Length; i++)
        {
            PuzzleKeypad keypad = references.GetArrayElementAtIndex(i).objectReferenceValue as PuzzleKeypad;
            Assert.That(keypad, Is.Not.Null);
            keypad.SetValue(code[i] - '0');
        }
    }

    private static void CheckAnswer(PuzzlePopupBase popup)
    {
        MethodInfo method = popup.GetType().GetMethod("CheckAnswer", BindingFlags.NonPublic | BindingFlags.Instance);
        Assert.That(method, Is.Not.Null);
        method.Invoke(popup, new object[] { 0 });
    }
}
