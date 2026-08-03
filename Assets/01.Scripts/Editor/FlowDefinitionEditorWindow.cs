#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

public sealed class FlowDefinitionEditorWindow : EditorWindow
{
    private const float ToolbarHeight = 24f;
    private const float NodeWidth = 320f;
    private const float NodeGap = 35f;
    private const float TriggerHeight = 165f;
    private const float ConditionsHeight = 360f;
    private const float ActionsHeight = 280f;
    private const float ActionBranchGap = 35f;
    private const float NodeHeaderHeight = 26f;
    private const float MinZoom = 0.5f;
    private const float MaxZoom = 2f;

    private FlowDefinition definition;
    private SerializedObject serializedDefinition;
    private SerializedProperty rulesProperty;
    private Vector2 pan;
    private Vector2 lastMousePosition;
    private bool isPanning;
    private int draggingRuleIndex = -1;
    private Vector2 dragOffset;
    private float zoom = 1f;
    private readonly HashSet<string> collapsedNodes = new HashSet<string>();
    private readonly HashSet<int> collapsedRules = new HashSet<int>();
    private string[] puzzleIds = Array.Empty<string>();
    private string[] dialogueGroupIds = Array.Empty<string>();
    private string[] objectIds = Array.Empty<string>();

    [MenuItem("ToYourMemory/Flow/Flow Editor")]
    private static void OpenWindow()
    {
        FlowDefinitionEditorWindow window = GetWindow<FlowDefinitionEditorWindow>("Flow Editor");
        window.SetDefinition(Selection.activeObject as FlowDefinition);
    }

    private void OnEnable()
    {
        RefreshIdCatalog();
        if (Selection.activeObject is FlowDefinition selectedDefinition)
        {
            SetDefinition(selectedDefinition);
        }
    }

    private void OnGUI()
    {
        if (definition == null && Selection.activeObject is FlowDefinition selectedDefinition)
        {
            SetDefinition(selectedDefinition);
        }

        DrawToolbar();

        if (definition == null)
        {
            EditorGUILayout.HelpBox("FlowDefinition을 선택하거나 위의 ObjectField에 지정하세요.", MessageType.Info);
            return;
        }

        if (serializedDefinition == null || serializedDefinition.targetObject != definition)
        {
            SetDefinition(definition);
        }

        serializedDefinition.Update();
        DrawGraph();
        serializedDefinition.ApplyModifiedProperties();
    }

    private void OnFocus()
    {
        if (definition == null && Selection.activeObject is FlowDefinition selectedDefinition)
        {
            SetDefinition(selectedDefinition);
        }
    }

    private void DrawToolbar()
    {
        EditorGUILayout.BeginHorizontal(EditorStyles.toolbar, GUILayout.Height(ToolbarHeight));

        EditorGUI.BeginChangeCheck();
        FlowDefinition selected = (FlowDefinition)EditorGUILayout.ObjectField(
            definition,
            typeof(FlowDefinition),
            false,
            GUILayout.Width(250f));
        if (EditorGUI.EndChangeCheck())
        {
            SetDefinition(selected);
        }

        if (GUILayout.Button("Refresh IDs", EditorStyles.toolbarButton, GUILayout.Width(90f)))
        {
            RefreshIdCatalog();
        }

        if (GUILayout.Button("Add Rule", EditorStyles.toolbarButton, GUILayout.Width(70f)))
        {
            AddRule();
        }

        if (GUILayout.Button("Frame All", EditorStyles.toolbarButton, GUILayout.Width(70f)))
        {
            pan = Vector2.zero;
        }

        if (GUILayout.Button("Expand Nodes", EditorStyles.toolbarButton, GUILayout.Width(90f)))
        {
            collapsedNodes.Clear();
            collapsedRules.Clear();
        }

        GUILayout.Label($"Zoom {zoom:0.00}x", EditorStyles.miniLabel, GUILayout.Width(75f));

        GUILayout.FlexibleSpace();
        EditorGUILayout.EndHorizontal();
    }

    private void DrawGraph()
    {
        Rect canvas = GUILayoutUtility.GetRect(0f, 10000f, 0f, 10000f, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
        GUI.Box(canvas, GUIContent.none, EditorStyles.helpBox);

        Event currentEvent = Event.current;
        HandleCanvasPan(canvas, currentEvent);
        HandleCanvasZoom(canvas, currentEvent);

        DrawRulePanels(canvas);

        Handles.BeginGUI();
        DrawConnections(canvas);
        Handles.EndGUI();

        for (int i = 0; i < rulesProperty.arraySize; i++)
        {
            DrawRuleNodes(canvas, i);
        }
    }

    private void DrawConnections(Rect canvas)
    {
        for (int i = 0; i < rulesProperty.arraySize; i++)
        {
            if (collapsedRules.Contains(i))
            {
                continue;
            }

            SerializedProperty rule = rulesProperty.GetArrayElementAtIndex(i);
            Vector2 position = canvas.position + pan + rule.FindPropertyRelative("editorPosition").vector2Value * zoom;

            Rect triggerRect = new Rect(position, GetNodeSize(i, "trigger", TriggerHeight));
            Rect conditionsRect = new Rect(
                position + new Vector2((NodeWidth + NodeGap) * zoom, 0f),
                GetNodeSize(i, "conditions", ConditionsHeight));
            Rect successActionsRect = new Rect(
                position + new Vector2((NodeWidth + NodeGap) * 2f * zoom, 0f),
                GetNodeSize(i, "successActions", ActionsHeight));
            Rect failureActionsRect = new Rect(
                position + new Vector2((NodeWidth + NodeGap) * 2f * zoom, (ActionsHeight + ActionBranchGap) * zoom),
                GetNodeSize(i, "failureActions", ActionsHeight));

            DrawConnection(triggerRect, conditionsRect);
            DrawConnection(conditionsRect, successActionsRect);
            DrawConnection(conditionsRect, failureActionsRect);
        }
    }

    private static void DrawConnection(Rect from, Rect to)
    {
        Vector3 start = new Vector3(from.xMax, from.center.y, 0f);
        Vector3 end = new Vector3(to.xMin, to.center.y, 0f);
        Vector3 tangent = new Vector3((end.x - start.x) * 0.45f, 0f, 0f);
        Handles.color = new Color(0.25f, 0.65f, 1f, 0.9f);
        Handles.DrawBezier(start, end, start + tangent, end - tangent, Handles.color, null, 2f);
        Handles.color = Color.white;
    }

    private void DrawRuleNodes(Rect canvas, int index)
    {
        if (collapsedRules.Contains(index))
        {
            return;
        }

        SerializedProperty rule = rulesProperty.GetArrayElementAtIndex(index);
        SerializedProperty positionProperty = rule.FindPropertyRelative("editorPosition");
        Vector2 position = canvas.position + pan + positionProperty.vector2Value * zoom;

        Rect triggerRect = new Rect(position, GetNodeSize(index, "trigger", TriggerHeight));
        Rect conditionsRect = new Rect(
            position + new Vector2((NodeWidth + NodeGap) * zoom, 0f),
            GetNodeSize(index, "conditions", ConditionsHeight));
        Rect successActionsRect = new Rect(
            position + new Vector2((NodeWidth + NodeGap) * 2f * zoom, 0f),
            GetNodeSize(index, "successActions", ActionsHeight));
        Rect failureActionsRect = new Rect(
            position + new Vector2((NodeWidth + NodeGap) * 2f * zoom, (ActionsHeight + ActionBranchGap) * zoom),
            GetNodeSize(index, "failureActions", ActionsHeight));

        HandleNodeDrag(canvas, index, triggerRect);

        DrawNodeArea(triggerRect, TriggerHeight, $"Trigger · {index + 1}", $"{index}.trigger", () => DrawTriggerNode(index, rule));
        DrawNodeArea(conditionsRect, ConditionsHeight, "Conditions", $"{index}.conditions", () => DrawConditionsNode(index, rule));
        DrawNodeArea(successActionsRect, ActionsHeight, "Success Actions", $"{index}.successActions", () => DrawActionsNode(index, rule, "successActions"));
        DrawNodeArea(failureActionsRect, ActionsHeight, "Failure Actions", $"{index}.failureActions", () => DrawActionsNode(index, rule, "failureActions"));

    }

    private void DrawRulePanels(Rect canvas)
    {
        for (int i = 0; i < rulesProperty.arraySize; i++)
        {
            SerializedProperty rule = rulesProperty.GetArrayElementAtIndex(i);
            SerializedProperty positionProperty = rule.FindPropertyRelative("editorPosition");
            Vector2 position = canvas.position + pan + positionProperty.vector2Value * zoom;
            string ruleId = rule.FindPropertyRelative("ruleId").stringValue;
            bool isCollapsed = collapsedRules.Contains(i);

            float expandedHeight = Mathf.Max(
                GetNodeBaseHeight(i, "trigger", TriggerHeight),
                Mathf.Max(
                    GetNodeBaseHeight(i, "conditions", ConditionsHeight),
                    GetNodeBaseHeight(i, "successActions", ActionsHeight) +
                    ActionBranchGap +
                    GetNodeBaseHeight(i, "failureActions", ActionsHeight)));
            float panelWidth = NodeWidth * 3f + NodeGap * 2f + 24f;
            float panelHeight = isCollapsed ? NodeHeaderHeight : expandedHeight + 46f;
            Vector2 panelPosition = position - new Vector2(12f * zoom, 36f * zoom);
            Rect panelRect = new Rect(panelPosition, new Vector2(panelWidth * zoom, panelHeight * zoom));

            HandleRulePanelDrag(canvas, i, panelRect);
            DrawRulePanel(panelRect, i, ruleId, isCollapsed, panelWidth, panelHeight);
        }
    }

    private void HandleRulePanelDrag(Rect canvas, int index, Rect panelRect)
    {
        Rect headerRect = new Rect(panelRect.x, panelRect.y, panelRect.width - 28f * zoom, NodeHeaderHeight * zoom);
        Event currentEvent = Event.current;

        if (currentEvent.type == EventType.MouseDown && currentEvent.button == 0 && headerRect.Contains(currentEvent.mousePosition))
        {
            draggingRuleIndex = index;
            Vector2 graphPosition = rulesProperty.GetArrayElementAtIndex(index).FindPropertyRelative("editorPosition").vector2Value;
            Vector2 mouseGraphPosition = (currentEvent.mousePosition - canvas.position - pan) / zoom;
            dragOffset = mouseGraphPosition - graphPosition;
            currentEvent.Use();
        }
        else if (currentEvent.type == EventType.MouseDrag && currentEvent.button == 0 && draggingRuleIndex == index)
        {
            SerializedProperty rule = rulesProperty.GetArrayElementAtIndex(index);
            Vector2 nextPosition = (currentEvent.mousePosition - canvas.position - pan) / zoom - dragOffset;
            rule.FindPropertyRelative("editorPosition").vector2Value = nextPosition;
            Repaint();
            currentEvent.Use();
        }
        else if (currentEvent.type == EventType.MouseUp && currentEvent.button == 0 && draggingRuleIndex == index)
        {
            draggingRuleIndex = -1;
            currentEvent.Use();
        }
    }

    private void DrawRulePanel(Rect scaledRect, int index, string ruleId, bool isCollapsed, float baseWidth, float baseHeight)
    {
        Matrix4x4 previousMatrix = GUI.matrix;
        GUI.matrix = Matrix4x4.TRS(
            scaledRect.position,
            Quaternion.identity,
            new Vector3(zoom, zoom, 1f));

        Rect logicalRect = new Rect(0f, 0f, baseWidth, baseHeight);
        GUI.Box(logicalRect, GUIContent.none, EditorStyles.toolbarButton);
        GUILayout.BeginArea(logicalRect);
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField("Rule ID", EditorStyles.boldLabel, GUILayout.Width(55f));
        EditorGUILayout.LabelField(ruleId, EditorStyles.miniLabel);
        if (GUILayout.Button(isCollapsed ? "+" : "−", EditorStyles.miniButton, GUILayout.Width(22f)))
        {
            if (isCollapsed)
            {
                collapsedRules.Remove(index);
            }
            else
            {
                collapsedRules.Add(index);
            }

            Repaint();
        }

        EditorGUILayout.EndHorizontal();
        GUILayout.EndArea();
        GUI.matrix = previousMatrix;
    }

    private Vector2 GetNodeSize(int ruleIndex, string nodeKey, float expandedHeight)
    {
        float height = GetNodeBaseHeight(ruleIndex, nodeKey, expandedHeight);
        return new Vector2(NodeWidth * zoom, height * zoom);
    }

    private float GetNodeBaseHeight(int ruleIndex, string nodeKey, float expandedHeight)
    {
        return collapsedNodes.Contains($"{ruleIndex}.{nodeKey}") ? NodeHeaderHeight : expandedHeight;
    }

    private void DrawNodeArea(Rect scaledRect, float expandedHeight, string title, string nodeKey, Action drawContent)
    {
        bool isCollapsed = collapsedNodes.Contains(nodeKey);

        Matrix4x4 previousMatrix = GUI.matrix;
        GUI.matrix = Matrix4x4.TRS(
            scaledRect.position,
            Quaternion.identity,
            new Vector3(zoom, zoom, 1f));

        Rect logicalRect = new Rect(0f, 0f, NodeWidth, isCollapsed ? NodeHeaderHeight : expandedHeight);
        GUI.Box(logicalRect, GUIContent.none, EditorStyles.helpBox);
        GUILayout.BeginArea(logicalRect);
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
        if (GUILayout.Button(isCollapsed ? "+" : "−", EditorStyles.miniButton, GUILayout.Width(22f)))
        {
            if (isCollapsed)
            {
                collapsedNodes.Remove(nodeKey);
            }
            else
            {
                collapsedNodes.Add(nodeKey);
            }

            Repaint();
        }

        EditorGUILayout.EndHorizontal();
        if (!isCollapsed)
        {
            drawContent?.Invoke();
        }

        GUILayout.EndArea();
        GUI.matrix = previousMatrix;
    }

    private void HandleNodeDrag(Rect canvas, int index, Rect triggerRect)
    {
        Rect headerRect = new Rect(triggerRect.x, triggerRect.y, triggerRect.width - 28f * zoom, 24f * zoom);
        Event currentEvent = Event.current;

        if (currentEvent.type == EventType.MouseDown && currentEvent.button == 0 && headerRect.Contains(currentEvent.mousePosition))
        {
            draggingRuleIndex = index;
            Vector2 graphPosition = rulesProperty.GetArrayElementAtIndex(index).FindPropertyRelative("editorPosition").vector2Value;
            Vector2 mouseGraphPosition = (currentEvent.mousePosition - canvas.position - pan) / zoom;
            dragOffset = mouseGraphPosition - graphPosition;
            currentEvent.Use();
        }
        else if (currentEvent.type == EventType.MouseDrag && currentEvent.button == 0 && draggingRuleIndex == index)
        {
            SerializedProperty rule = rulesProperty.GetArrayElementAtIndex(index);
            Vector2 nextPosition = (currentEvent.mousePosition - canvas.position - pan) / zoom - dragOffset;
            rule.FindPropertyRelative("editorPosition").vector2Value = nextPosition;
            Repaint();
            currentEvent.Use();
        }
        else if (currentEvent.type == EventType.MouseUp && currentEvent.button == 0 && draggingRuleIndex == index)
        {
            draggingRuleIndex = -1;
            currentEvent.Use();
        }
    }

    private void DrawTriggerNode(int index, SerializedProperty rule)
    {
        SerializedProperty ruleId = rule.FindPropertyRelative("ruleId");
        SerializedProperty trigger = rule.FindPropertyRelative("trigger");

        ruleId.stringValue = EditorGUILayout.TextField("Rule ID", ruleId.stringValue);
        EditorGUILayout.PropertyField(trigger.FindPropertyRelative("type"), new GUIContent("Type"));

        FlowTriggerType triggerType = (FlowTriggerType)trigger.FindPropertyRelative("type").enumValueIndex;
        switch (triggerType)
        {
            case FlowTriggerType.ObjectInteracted:
                DrawPopupProperty(trigger.FindPropertyRelative("objectId"), "Object", objectIds);
                EditorGUILayout.PropertyField(trigger.FindPropertyRelative("interactionType"), new GUIContent("Interaction"));
                break;
            case FlowTriggerType.PuzzleStarted:
            case FlowTriggerType.PuzzleCompleted:
                DrawPopupProperty(trigger.FindPropertyRelative("puzzleId"), "Puzzle", puzzleIds);
                break;
            case FlowTriggerType.DialogueFinished:
                DrawPopupProperty(trigger.FindPropertyRelative("dialogueGroupId"), "Dialogue", dialogueGroupIds);
                break;
        }

        EditorGUILayout.PropertyField(rule.FindPropertyRelative("executionPolicy"), new GUIContent("Execute"));
        if (GUILayout.Button("Delete Rule"))
        {
            rulesProperty.DeleteArrayElementAtIndex(index);
            serializedDefinition.ApplyModifiedProperties();
            Repaint();
            GUIUtility.ExitGUI();
        }

    }

    private void DrawConditionsNode(int index, SerializedProperty rule)
    {
        SerializedProperty conditions = rule.FindPropertyRelative("conditions");
        EditorGUILayout.HelpBox("모든 조건을 AND로 평가합니다.", MessageType.None);

        for (int i = 0; i < conditions.arraySize; i++)
        {
            SerializedProperty condition = conditions.GetArrayElementAtIndex(i);
            EditorGUILayout.BeginVertical("box");
            EditorGUILayout.PropertyField(condition.FindPropertyRelative("type"), new GUIContent("Type"));

            FlowConditionType type = (FlowConditionType)condition.FindPropertyRelative("type").enumValueIndex;
            if (type == FlowConditionType.PuzzleState)
            {
                DrawPopupProperty(condition.FindPropertyRelative("puzzleId"), "Puzzle", puzzleIds);
                EditorGUILayout.PropertyField(condition.FindPropertyRelative("puzzleState"), new GUIContent("State"));
            }
            else if (type == FlowConditionType.FlagValue)
            {
                EditorGUILayout.PropertyField(condition.FindPropertyRelative("flagId"), new GUIContent("Flag"));
                EditorGUILayout.PropertyField(condition.FindPropertyRelative("flagValue"), new GUIContent("Value"));
            }

            EditorGUILayout.PropertyField(condition.FindPropertyRelative("invert"), new GUIContent("Invert"));
            if (GUILayout.Button("Remove Condition"))
            {
                conditions.DeleteArrayElementAtIndex(i);
                serializedDefinition.ApplyModifiedProperties();
                Repaint();
                GUIUtility.ExitGUI();
            }

            EditorGUILayout.EndVertical();
        }

        if (GUILayout.Button("Add Condition"))
        {
            conditions.InsertArrayElementAtIndex(conditions.arraySize);
        }
    }

    private void DrawActionsNode(int index, SerializedProperty rule, string propertyName)
    {
        SerializedProperty actions = rule.FindPropertyRelative(propertyName);

        for (int i = 0; i < actions.arraySize; i++)
        {
            SerializedProperty action = actions.GetArrayElementAtIndex(i);
            EditorGUILayout.BeginVertical("box");
            EditorGUILayout.PropertyField(action.FindPropertyRelative("type"), new GUIContent("Type"));

            FlowActionType type = (FlowActionType)action.FindPropertyRelative("type").enumValueIndex;
            if (type == FlowActionType.StartDialogue)
            {
                DrawPopupProperty(action.FindPropertyRelative("dialogueGroupId"), "Dialogue", dialogueGroupIds);
            }
            else if (type == FlowActionType.SetFlag)
            {
                EditorGUILayout.PropertyField(action.FindPropertyRelative("flagId"), new GUIContent("Flag"));
                EditorGUILayout.PropertyField(action.FindPropertyRelative("flagValue"), new GUIContent("Value"));
            }

            if (GUILayout.Button("Remove Action"))
            {
                actions.DeleteArrayElementAtIndex(i);
                serializedDefinition.ApplyModifiedProperties();
                Repaint();
                GUIUtility.ExitGUI();
            }

            EditorGUILayout.EndVertical();
        }

        if (GUILayout.Button("Add Action"))
        {
            actions.InsertArrayElementAtIndex(actions.arraySize);
        }
    }

    private void DrawPopupProperty(SerializedProperty property, string label, string[] values)
    {
        if (values == null || values.Length == 0)
        {
            EditorGUILayout.PropertyField(property, new GUIContent(label));
            return;
        }

        int index = Array.IndexOf(values, property.stringValue);
        if (index < 0)
        {
            List<string> options = values.ToList();
            options.Insert(0, property.stringValue);
            values = options.ToArray();
            index = 0;
        }

        int selected = EditorGUILayout.Popup(label, index, values);
        if (selected >= 0 && selected < values.Length)
        {
            property.stringValue = values[selected];
        }
    }

    private void AddRule()
    {
        if (rulesProperty == null)
        {
            return;
        }

        int index = rulesProperty.arraySize;
        rulesProperty.InsertArrayElementAtIndex(index);
        SerializedProperty rule = rulesProperty.GetArrayElementAtIndex(index);
        rule.FindPropertyRelative("ruleId").stringValue = $"flow.rule.{index + 1:00}";
        rule.FindPropertyRelative("editorPosition").vector2Value = new Vector2(80f + index * 30f, 80f + index * 30f);
        serializedDefinition.ApplyModifiedProperties();
    }

    public void SetDefinition(FlowDefinition target)
    {
        definition = target;
        serializedDefinition = definition != null ? new SerializedObject(definition) : null;
        rulesProperty = serializedDefinition != null ? serializedDefinition.FindProperty("rules") : null;
        Repaint();
    }

    private void RefreshIdCatalog()
    {
        puzzleIds = FindAssetIds<PuzzleDefinition>(asset => asset.PuzzleId);
        dialogueGroupIds = FindAssetIds<DialogueGroupAsset>(asset => asset.GroupId);

        HashSet<string> objectIdSet = new HashSet<string>(StringComparer.Ordinal);
        MonoBehaviour[] behaviours = Resources.FindObjectsOfTypeAll<MonoBehaviour>();
        for (int i = 0; i < behaviours.Length; i++)
        {
            if (EditorUtility.IsPersistent(behaviours[i]) || !(behaviours[i] is IFlowInteractable flowInteractable))
            {
                continue;
            }

            if (!string.IsNullOrWhiteSpace(flowInteractable.FlowObjectId))
            {
                objectIdSet.Add(flowInteractable.FlowObjectId);
            }
        }

        objectIds = objectIdSet.OrderBy(id => id, StringComparer.Ordinal).ToArray();
    }

    private static string[] FindAssetIds<T>(Func<T, string> getId) where T : UnityEngine.Object
    {
        HashSet<string> ids = new HashSet<string>(StringComparer.Ordinal);
        string[] guids = AssetDatabase.FindAssets($"t:{typeof(T).Name}");
        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            string id = asset != null ? getId(asset) : null;
            if (!string.IsNullOrWhiteSpace(id))
            {
                ids.Add(id);
            }
        }

        return ids.OrderBy(id => id, StringComparer.Ordinal).ToArray();
    }

    private void HandleCanvasPan(Rect canvas, Event currentEvent)
    {
        if (currentEvent.type == EventType.MouseDown && currentEvent.button == 2 && canvas.Contains(currentEvent.mousePosition))
        {
            isPanning = true;
            lastMousePosition = currentEvent.mousePosition;
            currentEvent.Use();
        }
        else if (currentEvent.type == EventType.MouseDrag && isPanning)
        {
            pan += currentEvent.mousePosition - lastMousePosition;
            lastMousePosition = currentEvent.mousePosition;
            Repaint();
            currentEvent.Use();
        }
        else if (currentEvent.type == EventType.MouseUp && currentEvent.button == 2)
        {
            isPanning = false;
            currentEvent.Use();
        }
    }

    private void HandleCanvasZoom(Rect canvas, Event currentEvent)
    {
        if (currentEvent.type != EventType.ScrollWheel || !canvas.Contains(currentEvent.mousePosition))
        {
            return;
        }

        Vector2 mouseGraphPosition = (currentEvent.mousePosition - canvas.position - pan) / zoom;
        float nextZoom = Mathf.Clamp(zoom * (1f - currentEvent.delta.y * 0.08f), MinZoom, MaxZoom);
        pan = currentEvent.mousePosition - canvas.position - mouseGraphPosition * nextZoom;
        zoom = nextZoom;
        Repaint();
        currentEvent.Use();
    }
}

[CustomEditor(typeof(FlowDefinition))]
public sealed class FlowDefinitionInspector : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        if (GUILayout.Button("Open Flow Editor"))
        {
            FlowDefinitionEditorWindow window = EditorWindow.GetWindow<FlowDefinitionEditorWindow>("Flow Editor");
            window.SetDefinition((FlowDefinition)target);
            window.Show();
            Selection.activeObject = target;
        }
    }
}
#endif
