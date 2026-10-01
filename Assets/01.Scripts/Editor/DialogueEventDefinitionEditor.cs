using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(DialogueEventDefinition))]
public sealed class DialogueEventDefinitionEditor : Editor
{
    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        SerializedProperty id = serializedObject.FindProperty("eventId");
        SerializedProperty type = serializedObject.FindProperty("eventType");
        SerializedProperty item = serializedObject.FindProperty("itemDefinition");
        SerializedProperty tutorial = serializedObject.FindProperty("tutorialDefinition");
        SerializedProperty parameter = serializedObject.FindProperty("parameter");

        EditorGUILayout.PropertyField(id);
        EditorGUILayout.PropertyField(type);

        DialogueEventType selectedType = (DialogueEventType)type.enumValueIndex;
        if (selectedType == DialogueEventType.AcquireItem ||
            selectedType == DialogueEventType.RemoveItem)
        {
            EditorGUILayout.PropertyField(item);
            if (item.objectReferenceValue == null)
            {
                EditorGUILayout.HelpBox("An Item Definition is required for this event.", MessageType.Warning);
            }
        }
        else if (selectedType == DialogueEventType.ShowTutorial)
        {
            EditorGUILayout.PropertyField(tutorial);
            if (tutorial.objectReferenceValue == null)
            {
                EditorGUILayout.HelpBox("A Tutorial Definition is required for this event.", MessageType.Warning);
            }
        }
        else
        {
            EditorGUILayout.PropertyField(parameter);
        }

        EditorGUILayout.PropertyField(serializedObject.FindProperty("description"));
        EditorGUILayout.PropertyField(serializedObject.FindProperty("note"));

        if (string.IsNullOrWhiteSpace(id.stringValue))
        {
            EditorGUILayout.HelpBox("Event Id is required for sheet imports.", MessageType.Warning);
        }

        serializedObject.ApplyModifiedProperties();
    }
}
