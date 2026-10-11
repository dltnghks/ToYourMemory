using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

[CustomEditor(typeof(PuzzleDefinition), true)]
[CanEditMultipleObjects]
public sealed class PuzzleDefinitionEditor : Editor
{
    public override VisualElement CreateInspectorGUI()
    {
        VisualElement root = new VisualElement();
        SerializedProperty autoClose = serializedObject.FindProperty("autoClosePopupOnComplete");
        SerializedProperty iterator = serializedObject.GetIterator();
        PropertyField delayField = null;
        bool enterChildren = true;
        while (iterator.NextVisible(enterChildren))
        {
            enterChildren = false;
            PropertyField field = new PropertyField(iterator.Copy());
            if (iterator.propertyPath == "m_Script")
            {
                field.SetEnabled(false);
            }
            if (iterator.propertyPath == "autoClosePopupDelay")
            {
                delayField = field;
                field.SetEnabled(!autoClose.hasMultipleDifferentValues && autoClose.boolValue);
            }
            root.Add(field);
        }

        root.TrackPropertyValue(autoClose, property =>
        {
            delayField.SetEnabled(!property.hasMultipleDifferentValues && property.boolValue);
        });
        return root;
    }
}
