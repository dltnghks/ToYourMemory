using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public sealed class DialogueAnchorCatalogWindow : EditorWindow
{
    private Vector2 scrollPosition;
    private DialogueDatabase database;

    [MenuItem("ToYourMemory/Content/Dialogue/Anchor Catalog", false, 121)]
    public static void Open()
    {
        DialogueAnchorCatalogWindow window = GetWindow<DialogueAnchorCatalogWindow>("Dialogue Anchors");
        window.minSize = new Vector2(720f, 320f);
        window.RefreshDatabase();
    }

    private void OnGUI()
    {
        DrawToolbar();
        if (database == null)
        {
            EditorGUILayout.HelpBox("DialogueDatabase를 찾을 수 없습니다.", MessageType.Error);
            return;
        }

        EditorGUILayout.LabelField(database.name, EditorStyles.boldLabel);
        EditorGUILayout.Space(4f);
        DrawHeader();
        scrollPosition = EditorGUILayout.BeginScrollView(scrollPosition);
        DrawRows();
        EditorGUILayout.EndScrollView();
    }

    private void DrawToolbar()
    {
        EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
        if (GUILayout.Button("Refresh", EditorStyles.toolbarButton, GUILayout.Width(70f)))
        {
            RefreshDatabase();
        }

        GUILayout.FlexibleSpace();
        if (database != null && GUILayout.Button("Select Database", EditorStyles.toolbarButton, GUILayout.Width(105f)))
        {
            Selection.activeObject = database;
            EditorGUIUtility.PingObject(database);
        }

        EditorGUILayout.EndHorizontal();
    }

    private void DrawHeader()
    {
        EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Anchor Id", GUILayout.Width(190f));
        EditorGUILayout.LabelField("Owner Type", GUILayout.Width(100f));
        EditorGUILayout.LabelField("Owner Id", GUILayout.Width(190f));
        EditorGUILayout.LabelField("Usage", GUILayout.Width(60f));
        EditorGUILayout.LabelField("Description");
        EditorGUILayout.EndHorizontal();
    }

    private void DrawRows()
    {
        IReadOnlyList<DialogueAnchorDefinition> anchors = database.Anchors;
        if (anchors == null || anchors.Count == 0)
        {
            EditorGUILayout.HelpBox("등록된 Dialogue Anchor가 없습니다.", MessageType.Info);
            return;
        }

        for (int i = 0; i < anchors.Count; i++)
        {
            DialogueAnchorDefinition definition = anchors[i];
            if (definition == null)
            {
                continue;
            }

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField(definition.AnchorId, GUILayout.Width(190f));
            EditorGUILayout.LabelField(definition.OwnerType.ToString(), GUILayout.Width(100f));
            EditorGUILayout.LabelField(definition.OwnerId, GUILayout.Width(190f));
            EditorGUILayout.LabelField(CountUsage(definition.AnchorId).ToString(), GUILayout.Width(60f));
            EditorGUILayout.LabelField(definition.Description);
            EditorGUILayout.EndHorizontal();
        }
    }

    private int CountUsage(string anchorId)
    {
        int count = 0;
        IReadOnlyList<DialogueGroupAsset> groups = database.Groups;
        if (groups == null)
        {
            return count;
        }

        for (int groupIndex = 0; groupIndex < groups.Count; groupIndex++)
        {
            DialogueGroupAsset group = groups[groupIndex];
            if (group == null || group.Lines == null)
            {
                continue;
            }

            for (int lineIndex = 0; lineIndex < group.Lines.Count; lineIndex++)
            {
                if (group.Lines[lineIndex] != null &&
                    group.Lines[lineIndex].AnchorDefinition != null &&
                    group.Lines[lineIndex].AnchorDefinition.AnchorId == anchorId)
                {
                    count++;
                }
            }
        }

        return count;
    }

    private void RefreshDatabase()
    {
        string[] databaseGuids = AssetDatabase.FindAssets("t:DialogueDatabase");
        database = null;

        if (databaseGuids.Length > 0)
        {
            string path = AssetDatabase.GUIDToAssetPath(databaseGuids[0]);
            database = AssetDatabase.LoadAssetAtPath<DialogueDatabase>(path);
        }

        Repaint();
    }
}
