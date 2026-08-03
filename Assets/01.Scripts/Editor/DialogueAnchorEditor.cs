using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(DialogueAnchor))]
public sealed class DialogueAnchorEditor : Editor
{
    private SerializedProperty definitionProperty;
    private SerializedProperty targetProperty;

    private void OnEnable()
    {
        definitionProperty = serializedObject.FindProperty("definition");
        targetProperty = serializedObject.FindProperty("target");
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        EditorGUILayout.PropertyField(definitionProperty, new GUIContent("Anchor"));
        EditorGUILayout.PropertyField(targetProperty);

        serializedObject.ApplyModifiedProperties();
    }

}
