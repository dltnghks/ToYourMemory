using NUnit.Framework;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

public sealed class PuzzleDefinitionEditorTests
{
    [Test]
    public void NegativeDelay_IsClampedToImmediateAutomaticClose()
    {
        PuzzleDefinition definition = ScriptableObject.CreateInstance<PuzzleDefinition>();
        try
        {
            SerializedObject settings = new SerializedObject(definition);
            settings.FindProperty("autoClosePopupDelay").floatValue = -1f;
            settings.ApplyModifiedPropertiesWithoutUndo();
            Assert.AreEqual(0f, definition.AutoClosePopupDelay);
        }
        finally
        {
            Object.DestroyImmediate(definition);
        }
    }

    [TestCase(typeof(PuzzleDefinition), false)]
    [TestCase(typeof(PuzzleDefinition), true)]
    [TestCase(typeof(KeypadPuzzleDefinition), false)]
    [TestCase(typeof(KeypadPuzzleDefinition), true)]
    [TestCase(typeof(RepairPuzzleDefinition), false)]
    [TestCase(typeof(RepairPuzzleDefinition), true)]
    public void DelayField_CanOnlyBeEditedWhenAutomaticCloseIsEnabled(System.Type type, bool enabled)
    {
        PuzzleDefinition definition = (PuzzleDefinition)ScriptableObject.CreateInstance(type);
        Editor editor = null;
        try
        {
            SerializedObject settings = new SerializedObject(definition);
            settings.FindProperty("autoClosePopupOnComplete").boolValue = enabled;
            settings.ApplyModifiedPropertiesWithoutUndo();
            editor = Editor.CreateEditor(definition);
            Assert.IsInstanceOf<PuzzleDefinitionEditor>(editor);
            VisualElement root = editor.CreateInspectorGUI();
            PropertyField delayField = root.Query<PropertyField>().ToList()
                .Find(field => field.bindingPath == "autoClosePopupDelay");
            Assert.IsNotNull(delayField);
            Assert.AreEqual(enabled, delayField.enabledSelf);
            Assert.AreEqual(0f, definition.AutoClosePopupDelay);
        }
        finally
        {
            Object.DestroyImmediate(editor);
            Object.DestroyImmediate(definition);
        }
    }

    [Test]
    public void MixedAutomaticCloseSelection_DisablesTheSharedDelayField()
    {
        PuzzleDefinition first = ScriptableObject.CreateInstance<PuzzleDefinition>();
        PuzzleDefinition second = ScriptableObject.CreateInstance<PuzzleDefinition>();
        Editor editor = null;
        try
        {
            SerializedObject settings = new SerializedObject(second);
            settings.FindProperty("autoClosePopupOnComplete").boolValue = true;
            settings.ApplyModifiedPropertiesWithoutUndo();
            editor = Editor.CreateEditor(new Object[] { first, second });
            VisualElement root = editor.CreateInspectorGUI();
            PropertyField delayField = root.Query<PropertyField>().ToList()
                .Find(field => field.bindingPath == "autoClosePopupDelay");
            Assert.IsNotNull(delayField);
            Assert.IsFalse(delayField.enabledSelf);
        }
        finally
        {
            Object.DestroyImmediate(editor);
            Object.DestroyImmediate(first);
            Object.DestroyImmediate(second);
        }
    }
}
