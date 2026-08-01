using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(DialogueAnchor))]
public sealed class DialogueAnchorEditor : Editor
{
    private SerializedProperty ownerIdProperty;
    private SerializedProperty ownerTypeProperty;
    private SerializedProperty targetProperty;

    private void OnEnable()
    {
        ownerIdProperty = serializedObject.FindProperty("ownerId");
        ownerTypeProperty = serializedObject.FindProperty("ownerType");
        targetProperty = serializedObject.FindProperty("target");
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        EditorGUILayout.PropertyField(ownerTypeProperty);
        DrawOwnerIdField();
        EditorGUILayout.PropertyField(targetProperty);

        serializedObject.ApplyModifiedProperties();
    }

    private void DrawOwnerIdField()
    {
        List<string> ownerIds = DialogueAnchorEditorUtility.GetOwnerIds(
            (DialogueAnchorOwnerType)ownerTypeProperty.enumValueIndex);
        string currentOwnerId = ownerIdProperty.stringValue;
        int selectedIndex = ownerIds.IndexOf(currentOwnerId);
        string[] options = new string[ownerIds.Count + 1];
        options[0] = "<Direct Input>";

        for (int i = 0; i < ownerIds.Count; i++)
        {
            options[i + 1] = ownerIds[i];
        }

        int popupIndex = selectedIndex >= 0 ? selectedIndex + 1 : 0;
        int nextPopupIndex = EditorGUILayout.Popup("Owner Id", popupIndex, options);
        if (nextPopupIndex > 0)
        {
            ownerIdProperty.stringValue = ownerIds[nextPopupIndex - 1];
        }

        if (nextPopupIndex == 0)
        {
            EditorGUILayout.PropertyField(ownerIdProperty, new GUIContent("Owner Id (Direct)"));
        }
        else
        {
            EditorGUILayout.LabelField("Registered Owner Id", ownerIdProperty.stringValue);
        }

        if (string.IsNullOrWhiteSpace(ownerIdProperty.stringValue))
        {
            EditorGUILayout.HelpBox("Owner Id가 비어 있습니다. DialogueDatabase에 등록된 값을 선택하거나 직접 입력하세요.", MessageType.Warning);
        }
    }
}

internal static class DialogueAnchorEditorUtility
{
    public static List<string> GetOwnerIds(DialogueAnchorOwnerType ownerType)
    {
        List<string> ownerIds = new List<string>();
        string[] databaseGuids = AssetDatabase.FindAssets("t:DialogueDatabase");

        for (int i = 0; i < databaseGuids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(databaseGuids[i]);
            DialogueDatabase database = AssetDatabase.LoadAssetAtPath<DialogueDatabase>(path);
            if (database == null || database.Anchors == null)
            {
                continue;
            }

            for (int anchorIndex = 0; anchorIndex < database.Anchors.Count; anchorIndex++)
            {
                DialogueAnchorDefinition definition = database.Anchors[anchorIndex];
                if (definition == null || definition.OwnerType != ownerType || string.IsNullOrWhiteSpace(definition.OwnerId))
                {
                    continue;
                }

                if (!ownerIds.Contains(definition.OwnerId))
                {
                    ownerIds.Add(definition.OwnerId);
                }
            }

            break;
        }

        ownerIds.Sort();
        return ownerIds;
    }
}
