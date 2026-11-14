#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public sealed class FlowDefinitionEditorWindow : EditorWindow
{
    private const float ToolbarHeight = 24f;
    private const float SidebarWidth = 240f;
    private const float DetailWidth = 350f;
    private const float CardWidth = 310f;
    private const float CardHeight = 148f;
    private const float CardGapX = 36f;
    private const float CardGapY = 32f;
    private const float MinZoom = 0.1f;
    private const float MaxZoom = 1.6f;

    private FlowDefinition definition;
    private SerializedObject serializedDefinition;
    private SerializedProperty rulesProperty;
    private Vector2 pan;
    private Vector2 lastMousePosition;
    private Vector2 listScroll;
    private Vector2 detailScroll;
    private Vector2 dragOffset;
    private bool isPanning;
    private bool frameAllPending = true;
    private int draggingRuleIndex = -1;
    private int selectedRuleIndex;
    private int focusRuleIndex = -1;
    private float zoom = 1f;
    private string filter = string.Empty;

    [MenuItem("ToYourMemory/Content/Flow Editor", false, 130)]
    private static void OpenWindow()
    {
        FlowDefinitionEditorWindow window = GetWindow<FlowDefinitionEditorWindow>("Flow Editor");
        window.SetDefinition(Selection.activeObject as FlowDefinition);
    }

    private void OnEnable()
    {
        minSize = new Vector2(1100f, 550f);
        if (Selection.activeObject is FlowDefinition selectedDefinition)
        {
            SetDefinition(selectedDefinition);
        }
        else if (definition != null)
        {
            SetDefinition(definition);
        }
    }

    private void OnGUI()
    {
        if (definition == null && Selection.activeObject is FlowDefinition selectedDefinition)
        {
            SetDefinition(selectedDefinition);
        }

        if (definition != null && (serializedDefinition == null || serializedDefinition.targetObject != definition))
        {
            SetDefinition(definition);
        }

        serializedDefinition?.Update();
        DrawToolbar();

        if (definition == null)
        {
            EditorGUILayout.HelpBox("Select a FlowDefinition asset to inspect its rules.", MessageType.Info);
            return;
        }

        serializedDefinition.Update();
        if (rulesProperty.arraySize > 0)
        {
            selectedRuleIndex = Mathf.Max(0, Mathf.Min(selectedRuleIndex, rulesProperty.arraySize - 1));
        }

        EditorGUILayout.BeginHorizontal();
        DrawRuleList();
        DrawGraph();
        DrawRuleDetails();
        EditorGUILayout.EndHorizontal();
        serializedDefinition.ApplyModifiedProperties();
    }

    private void DrawToolbar()
    {
        EditorGUILayout.BeginHorizontal(EditorStyles.toolbar, GUILayout.Height(ToolbarHeight));
        EditorGUI.BeginChangeCheck();
        FlowDefinition selected = (FlowDefinition)EditorGUILayout.ObjectField(
            definition, typeof(FlowDefinition), false, GUILayout.Width(225f));
        if (EditorGUI.EndChangeCheck())
        {
            SetDefinition(selected);
        }

        using (new EditorGUI.DisabledGroupScope(definition == null))
        {
            if (GUILayout.Button("Add Rule", EditorStyles.toolbarButton, GUILayout.Width(72f)))
            {
                AddRule();
            }

            if (GUILayout.Button("Auto Layout", EditorStyles.toolbarButton, GUILayout.Width(82f)))
            {
                AutoLayout();
            }

            if (GUILayout.Button("Frame All", EditorStyles.toolbarButton, GUILayout.Width(74f)))
            {
                frameAllPending = true;
            }
        }

        GUILayout.FlexibleSpace();
        GUILayout.Label("Zoom " + zoom.ToString("0.00") + "x", EditorStyles.miniLabel, GUILayout.Width(76f));
        EditorGUILayout.EndHorizontal();
    }

    private void DrawRuleList()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox, GUILayout.Width(SidebarWidth), GUILayout.ExpandHeight(true));
        EditorGUILayout.LabelField("Rules in evaluation order (" + rulesProperty.arraySize + ")", EditorStyles.boldLabel);
        filter = EditorGUILayout.TextField("Search", filter);
        listScroll = EditorGUILayout.BeginScrollView(listScroll, GUILayout.ExpandHeight(true));

        for (int i = 0; i < rulesProperty.arraySize; i++)
        {
            SerializedProperty rule = rulesProperty.GetArrayElementAtIndex(i);
            string id = rule.FindPropertyRelative("ruleId").stringValue;
            string trigger = GetTriggerSummary(rule);
            string actions = GetActionSummary(rule.FindPropertyRelative("successActions"));
            string displayName = rule.FindPropertyRelative("displayName").stringValue;
            string searchable = id + " " + displayName + " " + trigger + " " + actions;
            if (!string.IsNullOrWhiteSpace(filter) &&
                searchable.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0)
            {
                continue;
            }

            Color previous = GUI.backgroundColor;
            if (i == selectedRuleIndex)
            {
                GUI.backgroundColor = new Color(0.55f, 0.77f, 1f);
            }

            string title = (i + 1).ToString("00") + "  " +
                (string.IsNullOrWhiteSpace(displayName) ? trigger : displayName);
            if (GetRuleWarnings(i).Count > 0)
            {
                title += "  (!)";
            }

            if (GUILayout.Button(new GUIContent(title + "\n" + id), GUILayout.Height(46f)))
            {
                selectedRuleIndex = i;
                focusRuleIndex = i;
                detailScroll = Vector2.zero;
            }

            GUI.backgroundColor = previous;
        }

        EditorGUILayout.EndScrollView();
        EditorGUILayout.LabelField("Click a rule to focus it in the graph.", EditorStyles.wordWrappedMiniLabel);
        EditorGUILayout.EndVertical();
    }

    private void DrawGraph()
    {
        EditorGUILayout.BeginVertical(GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
        Rect canvas = GUILayoutUtility.GetRect(
            100f, 10000f, 200f, 10000f,
            GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
        GUI.Box(canvas, GUIContent.none, EditorStyles.helpBox);

        if (Event.current.type == EventType.Repaint && canvas.width > 100f && canvas.height > 100f)
        {
            if (frameAllPending)
            {
                FrameAll(canvas.size);
                frameAllPending = false;
                Repaint();
            }

            if (focusRuleIndex >= 0 && focusRuleIndex < rulesProperty.arraySize)
            {
                FocusRule(focusRuleIndex, canvas.size);
                focusRuleIndex = -1;
                Repaint();
            }
        }

        HandleCanvasPan(canvas, Event.current);
        HandleCanvasZoom(canvas, Event.current);

        Vector2 localMouse = Event.current.mousePosition - canvas.position;
        GUI.BeginGroup(canvas);
        Rect localCanvas = new Rect(Vector2.zero, canvas.size);
        Handles.BeginGUI();
        DrawCompletionLinks();
        Handles.EndGUI();

        for (int i = 0; i < rulesProperty.arraySize; i++)
        {
            Rect card = GetCardRect(i);
            if (!card.Overlaps(localCanvas))
            {
                if (draggingRuleIndex == i)
                {
                    HandleCardInput(i, card, localMouse);
                }

                continue;
            }

            HandleCardInput(i, card, localMouse);
            DrawRuleCard(i, card);
        }

        GUI.EndGroup();
        EditorGUILayout.LabelField(
            "Middle/Alt drag: pan  |  Wheel: zoom  |  Drag card title: move  |  Blue/Orange: completion links",
            EditorStyles.wordWrappedMiniLabel);
        EditorGUILayout.EndVertical();
    }

    private void DrawCompletionLinks()
    {
        for (int sourceIndex = 0; sourceIndex < rulesProperty.arraySize; sourceIndex++)
        {
            SerializedProperty source = rulesProperty.GetArrayElementAtIndex(sourceIndex);
            DrawCompletionLinksForBranch(sourceIndex, source.FindPropertyRelative("successActions"), false);
            DrawCompletionLinksForBranch(sourceIndex, source.FindPropertyRelative("failureActions"), true);
        }
    }

    private void DrawCompletionLinksForBranch(int sourceIndex, SerializedProperty actions, bool isFailure)
    {
        for (int actionIndex = 0; actionIndex < actions.arraySize; actionIndex++)
        {
            SerializedProperty action = actions.GetArrayElementAtIndex(actionIndex);
            FlowActionType type = (FlowActionType)action.FindPropertyRelative("type").enumValueIndex;
            DialogueGroupAsset dialogue = null;
            if (type == FlowActionType.StartDialogue)
            {
                dialogue = action.FindPropertyRelative("dialogueGroup").objectReferenceValue as DialogueGroupAsset;
            }
            else if (type == FlowActionType.ShowTutorialThenDialogue)
            {
                dialogue = action.FindPropertyRelative("followupDialogueGroup").objectReferenceValue as DialogueGroupAsset;
            }

            TutorialDefinition tutorial = type == FlowActionType.ShowTutorialThenDialogue
                ? action.FindPropertyRelative("tutorialDefinition").objectReferenceValue as TutorialDefinition
                : null;
            ChapterId chapter = type == FlowActionType.CompleteChapter
                ? (ChapterId)action.FindPropertyRelative("chapterId").enumValueIndex
                : ChapterId.None;
            if (dialogue == null && tutorial == null && chapter == ChapterId.None)
            {
                continue;
            }

            for (int targetIndex = 0; targetIndex < rulesProperty.arraySize; targetIndex++)
            {
                SerializedProperty target = rulesProperty.GetArrayElementAtIndex(targetIndex);
                SerializedProperty trigger = target.FindPropertyRelative("trigger");
                FlowTriggerType triggerType = (FlowTriggerType)trigger.FindPropertyRelative("type").enumValueIndex;
                bool matches = (dialogue != null && triggerType == FlowTriggerType.DialogueFinished &&
                    trigger.FindPropertyRelative("dialogueGroup").objectReferenceValue == dialogue) ||
                    (tutorial != null && triggerType == FlowTriggerType.TutorialCompleted &&
                     trigger.FindPropertyRelative("tutorialDefinition").objectReferenceValue == tutorial) ||
                    (chapter != ChapterId.None && triggerType == FlowTriggerType.ChapterCompleted &&
                     trigger.FindPropertyRelative("chapterId").enumValueIndex == (int)chapter);
                if (!matches)
                {
                    continue;
                }

                Rect sourceRect = GetCardRect(sourceIndex);
                Rect targetRect = GetCardRect(targetIndex);
                Vector3 start = new Vector3(sourceRect.xMax, sourceRect.center.y, 0f);
                Vector3 end = new Vector3(targetRect.xMin, targetRect.center.y, 0f);
                float bend = Mathf.Max(55f, Mathf.Abs(end.x - start.x) * 0.4f);
                Color previous = Handles.color;
                Handles.color = isFailure
                    ? new Color(1f, 0.63f, 0.28f, 0.85f)
                    : new Color(0.25f, 0.68f, 1f, 0.9f);
                Handles.DrawBezier(start, end,
                    start + Vector3.right * bend, end + Vector3.left * bend,
                    Handles.color, null, 2f);
                Handles.DrawAAConvexPolygon(end,
                    end + Vector3.left * 9f + Vector3.up * 5f,
                    end + Vector3.left * 9f + Vector3.down * 5f);
                Handles.color = previous;
            }
        }
    }

    private void DrawRuleCard(int index, Rect scaledRect)
    {
        SerializedProperty rule = rulesProperty.GetArrayElementAtIndex(index);
        Matrix4x4 previousMatrix = GUI.matrix;
        Color previousColor = GUI.color;
        GUI.matrix = previousMatrix * Matrix4x4.TRS(
            scaledRect.position, Quaternion.identity, new Vector3(zoom, zoom, 1f));

        Rect body = new Rect(0f, 0f, CardWidth, CardHeight);
        GUI.Box(body, GUIContent.none, EditorStyles.helpBox);
        EditorGUI.DrawRect(new Rect(0f, 0f, 5f, CardHeight),
            index == selectedRuleIndex
                ? new Color(0.25f, 0.68f, 1f)
                : new Color(0.38f, 0.43f, 0.49f));

        string id = rule.FindPropertyRelative("ruleId").stringValue;
        string displayName = rule.FindPropertyRelative("displayName").stringValue;
        string title = (index + 1).ToString("00") + "  " +
            (string.IsNullOrWhiteSpace(displayName) ? id : displayName);
        GUI.Label(new Rect(12f, 7f, CardWidth - 24f, 20f), title, EditorStyles.boldLabel);
        GUI.Label(new Rect(12f, 28f, CardWidth - 24f, 17f),
            GetTriggerSummary(rule), EditorStyles.miniLabel);
        GUI.Label(new Rect(12f, 51f, CardWidth - 24f, 18f),
            "IF  " + GetConditionSummary(rule.FindPropertyRelative("conditions")), EditorStyles.miniLabel);

        GUI.color = new Color(0.55f, 0.85f, 0.65f);
        GUI.Label(new Rect(12f, 74f, CardWidth - 24f, 18f),
            "THEN  " + GetActionSummary(rule.FindPropertyRelative("successActions")), EditorStyles.miniLabel);
        GUI.color = new Color(1f, 0.74f, 0.45f);
        GUI.Label(new Rect(12f, 96f, CardWidth - 24f, 18f),
            "ELSE  " + GetActionSummary(rule.FindPropertyRelative("failureActions")), EditorStyles.miniLabel);
        GUI.color = previousColor;

        FlowExecutionPolicy policy = (FlowExecutionPolicy)rule.FindPropertyRelative("executionPolicy").enumValueIndex;
        int warningCount = GetRuleWarnings(index).Count;
        string footer = policy.ToString();
        if (warningCount > 0)
        {
            footer += "    " + warningCount + " issue(s)";
        }

        GUI.Label(new Rect(12f, 124f, CardWidth - 24f, 18f), footer, EditorStyles.miniLabel);
        GUI.matrix = previousMatrix;
    }

    private void HandleCardInput(int index, Rect card, Vector2 mousePosition)
    {
        Event currentEvent = Event.current;
        if (currentEvent.type == EventType.MouseDown && currentEvent.button == 0 &&
            !currentEvent.alt && card.Contains(mousePosition))
        {
            selectedRuleIndex = index;
            detailScroll = Vector2.zero;
            if (mousePosition.y <= card.y + 26f * zoom)
            {
                draggingRuleIndex = index;
                Vector2 position = rulesProperty.GetArrayElementAtIndex(index)
                    .FindPropertyRelative("editorPosition").vector2Value;
                dragOffset = (mousePosition - pan) / zoom - position;
            }

            currentEvent.Use();
            Repaint();
        }
        else if (currentEvent.type == EventType.MouseDrag && currentEvent.button == 0 &&
                 draggingRuleIndex == index)
        {
            Vector2 position = (mousePosition - pan) / zoom - dragOffset;
            rulesProperty.GetArrayElementAtIndex(index)
                .FindPropertyRelative("editorPosition").vector2Value = position;
            currentEvent.Use();
            Repaint();
        }
        else if (currentEvent.type == EventType.MouseUp && currentEvent.button == 0 &&
                 draggingRuleIndex == index)
        {
            draggingRuleIndex = -1;
            currentEvent.Use();
        }
    }

    private Rect GetCardRect(int index)
    {
        SerializedProperty position = rulesProperty.GetArrayElementAtIndex(index)
            .FindPropertyRelative("editorPosition");
        return new Rect(pan + position.vector2Value * zoom,
            new Vector2(CardWidth * zoom, CardHeight * zoom));
    }

    private void FrameAll(Vector2 canvasSize)
    {
        if (rulesProperty.arraySize == 0)
        {
            pan = Vector2.zero;
            zoom = 1f;
            return;
        }

        Vector2 minimum = new Vector2(float.MaxValue, float.MaxValue);
        Vector2 maximum = new Vector2(float.MinValue, float.MinValue);
        for (int i = 0; i < rulesProperty.arraySize; i++)
        {
            Vector2 position = rulesProperty.GetArrayElementAtIndex(i)
                .FindPropertyRelative("editorPosition").vector2Value;
            minimum = Vector2.Min(minimum, position);
            maximum = Vector2.Max(maximum, position + new Vector2(CardWidth, CardHeight));
        }

        Vector2 extent = maximum - minimum + new Vector2(72f, 72f);
        zoom = Mathf.Clamp(
            Mathf.Min(canvasSize.x / extent.x, canvasSize.y / extent.y),
            MinZoom, MaxZoom);
        pan = canvasSize * 0.5f - (minimum + maximum) * 0.5f * zoom;
    }

    private void FocusRule(int index, Vector2 canvasSize)
    {
        Vector2 position = rulesProperty.GetArrayElementAtIndex(index)
            .FindPropertyRelative("editorPosition").vector2Value;
        zoom = Mathf.Max(zoom, 0.8f);
        pan = canvasSize * 0.5f -
            (position + new Vector2(CardWidth, CardHeight) * 0.5f) * zoom;
    }

    private void DrawRuleDetails()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox,
            GUILayout.Width(DetailWidth), GUILayout.ExpandHeight(true));
        if (rulesProperty.arraySize == 0)
        {
            EditorGUILayout.HelpBox("Add a rule to begin.", MessageType.Info);
            EditorGUILayout.EndVertical();
            return;
        }

        SerializedProperty rule = rulesProperty.GetArrayElementAtIndex(selectedRuleIndex);
        EditorGUILayout.LabelField("Rule " + (selectedRuleIndex + 1).ToString("00"),
            EditorStyles.boldLabel);
        EditorGUILayout.BeginHorizontal();
        using (new EditorGUI.DisabledGroupScope(selectedRuleIndex == 0))
        {
            if (GUILayout.Button("Move Up"))
            {
                MoveRule(-1);
            }
        }

        using (new EditorGUI.DisabledGroupScope(selectedRuleIndex == rulesProperty.arraySize - 1))
        {
            if (GUILayout.Button("Move Down"))
            {
                MoveRule(1);
            }
        }

        EditorGUILayout.EndHorizontal();

        detailScroll = EditorGUILayout.BeginScrollView(detailScroll, GUILayout.ExpandHeight(true));
        List<string> warnings = GetRuleWarnings(selectedRuleIndex);
        for (int i = 0; i < warnings.Count; i++)
        {
            EditorGUILayout.HelpBox(warnings[i], MessageType.Warning);
        }

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Trigger", EditorStyles.boldLabel);
        DrawTriggerNode(rule);
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Conditions (all required)", EditorStyles.boldLabel);
        DrawConditionsNode(rule);
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Success actions", EditorStyles.boldLabel);
        DrawActionsNode(rule, "successActions");
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Failure actions", EditorStyles.boldLabel);
        DrawActionsNode(rule, "failureActions");
        EditorGUILayout.EndScrollView();

        if (GUILayout.Button("Delete Rule"))
        {
            rulesProperty.DeleteArrayElementAtIndex(selectedRuleIndex);
            selectedRuleIndex = Mathf.Max(0, Mathf.Min(selectedRuleIndex, rulesProperty.arraySize - 1));
            serializedDefinition.ApplyModifiedProperties();
            GUIUtility.ExitGUI();
        }

        EditorGUILayout.EndVertical();
    }

    private static string GetTriggerSummary(SerializedProperty rule)
    {
        SerializedProperty trigger = rule.FindPropertyRelative("trigger");
        FlowTriggerType type = (FlowTriggerType)trigger.FindPropertyRelative("type").enumValueIndex;
        switch (type)
        {
            case FlowTriggerType.SceneStarted:
                return "Scene started";
            case FlowTriggerType.ObjectInteracted:
                string interaction = ((FlowInteractionType)trigger.FindPropertyRelative("interactionType").enumValueIndex).ToString();
                if (trigger.FindPropertyRelative("matchAnyObject").boolValue)
                {
                    SerializedProperty excluded = trigger.FindPropertyRelative("excludedObjectDefinition");
                    return interaction + ": Any object" +
                        (excluded.objectReferenceValue != null ? " except " + GetReferenceName(excluded) : "");
                }

                return interaction + ": " + GetReferenceName(trigger.FindPropertyRelative("objectDefinition"));
            case FlowTriggerType.PuzzleStarted:
                return "Puzzle started: " + GetReferenceName(trigger.FindPropertyRelative("puzzleDefinition"));
            case FlowTriggerType.PuzzleCompleted:
                return "Puzzle completed: " + GetReferenceName(trigger.FindPropertyRelative("puzzleDefinition"));
            case FlowTriggerType.PuzzleStateChanged:
                return "Puzzle state: " + GetReferenceName(trigger.FindPropertyRelative("puzzleDefinition")) +
                    " (" + ((PuzzleState)trigger.FindPropertyRelative("previousPuzzleState").enumValueIndex) +
                    " -> " + ((PuzzleState)trigger.FindPropertyRelative("currentPuzzleState").enumValueIndex) + ")";
            case FlowTriggerType.DialogueFinished:
                return "Dialogue finished: " + GetReferenceName(trigger.FindPropertyRelative("dialogueGroup"));
            case FlowTriggerType.TutorialCompleted:
                return "Tutorial completed: " + GetReferenceName(trigger.FindPropertyRelative("tutorialDefinition"));
            case FlowTriggerType.ChapterCompleted:
                return "Chapter completed: " + (ChapterId)trigger.FindPropertyRelative("chapterId").enumValueIndex;
            default:
                return type.ToString();
        }
    }

    private static string GetConditionSummary(SerializedProperty conditions)
    {
        if (conditions.arraySize == 0)
        {
            return "Always";
        }

        SerializedProperty first = conditions.GetArrayElementAtIndex(0);
        FlowConditionType type = (FlowConditionType)first.FindPropertyRelative("type").enumValueIndex;
        string summary = type.ToString();
        if (type == FlowConditionType.ItemOwned)
        {
            summary = "Own " + GetReferenceName(first.FindPropertyRelative("itemDefinition")) +
                " x" + first.FindPropertyRelative("itemQuantity").intValue;
        }
        else if (type == FlowConditionType.PuzzleState || type == FlowConditionType.PuzzleCompleted ||
                 type == FlowConditionType.PuzzleSolved || type == FlowConditionType.PuzzlePlacement)
        {
            summary = GetReferenceName(first.FindPropertyRelative("puzzleDefinition")) + " " + type;
        }
        else if (type == FlowConditionType.Custom)
        {
            summary = GetReferenceName(first.FindPropertyRelative("conditionKey"));
        }
        else if (type == FlowConditionType.FlagValue)
        {
            summary = GetReferenceName(first.FindPropertyRelative("flagKey"));
        }
        else if (type == FlowConditionType.DialogueCompleted)
        {
            summary = "Completed " + GetReferenceName(first.FindPropertyRelative("dialogueGroup"));
        }

        if (first.FindPropertyRelative("invert").boolValue)
        {
            summary = "NOT " + summary;
        }

        return conditions.arraySize == 1 ? summary : summary + "  (+" + (conditions.arraySize - 1) + ")";
    }

    private static string GetActionSummary(SerializedProperty actions)
    {
        if (actions.arraySize == 0)
        {
            return "None";
        }

        SerializedProperty first = actions.GetArrayElementAtIndex(0);
        FlowActionType type = (FlowActionType)first.FindPropertyRelative("type").enumValueIndex;
        string summary = type.ToString();
        if (type == FlowActionType.StartDialogue)
        {
            summary = "Dialogue: " + GetReferenceName(first.FindPropertyRelative("dialogueGroup"));
        }
        else if (type == FlowActionType.PlaySequence)
        {
            summary = "Sequence: " + GetReferenceName(first.FindPropertyRelative("sequence"));
        }
        else if (type == FlowActionType.Invoke)
        {
            summary = "Invoke: " + GetReferenceName(first.FindPropertyRelative("actionKey"));
        }
        else if (type == FlowActionType.ShowTutorialThenDialogue)
        {
            summary = "Tutorial: " + GetReferenceName(first.FindPropertyRelative("tutorialDefinition"));
        }
        else if (type == FlowActionType.SetFlag)
        {
            summary = "Set flag: " + GetReferenceName(first.FindPropertyRelative("flagKey"));
        }
        else if (type == FlowActionType.ShowFeedback)
        {
            summary = "Feedback: " + first.FindPropertyRelative("message").stringValue
                .Replace('\r', ' ').Replace('\n', ' ');
        }
        else if (type == FlowActionType.AcquireAlbumEntry)
        {
            summary = "Acquire card: " + GetReferenceName(first.FindPropertyRelative("albumEntry"));
        }
        else if (type == FlowActionType.AcquireAlbumMemory)
        {
            summary = "Acquire photo: " + GetReferenceName(first.FindPropertyRelative("albumMemory"));
        }
        else if (type == FlowActionType.CompleteChapter)
        {
            summary = "Complete chapter: " + (ChapterId)first.FindPropertyRelative("chapterId").enumValueIndex;
        }
        else if (type == FlowActionType.AdvanceChapter)
        {
            summary = "Clear video / next chapter: " + (ChapterId)first.FindPropertyRelative("chapterId").enumValueIndex;
        }

        return actions.arraySize == 1 ? summary : summary + "  (+" + (actions.arraySize - 1) + ")";
    }

    private static string GetReferenceName(SerializedProperty property)
    {
        UnityEngine.Object reference = property.objectReferenceValue;
        return reference != null ? reference.name : "(missing)";
    }

    private List<string> GetRuleWarnings(int index)
    {
        List<string> warnings = new List<string>();
        SerializedProperty rule = rulesProperty.GetArrayElementAtIndex(index);
        string id = rule.FindPropertyRelative("ruleId").stringValue;
        if (string.IsNullOrWhiteSpace(id))
        {
            warnings.Add("Rule ID is empty.");
        }
        else
        {
            for (int i = 0; i < rulesProperty.arraySize; i++)
            {
                if (i != index &&
                    rulesProperty.GetArrayElementAtIndex(i).FindPropertyRelative("ruleId").stringValue == id)
                {
                    warnings.Add("Rule ID is duplicated: " + id);
                    break;
                }
            }
        }

        SerializedProperty trigger = rule.FindPropertyRelative("trigger");
        FlowTriggerType triggerType = (FlowTriggerType)trigger.FindPropertyRelative("type").enumValueIndex;
        if (triggerType == FlowTriggerType.ObjectInteracted &&
            !trigger.FindPropertyRelative("matchAnyObject").boolValue &&
            trigger.FindPropertyRelative("objectDefinition").objectReferenceValue == null)
        {
            warnings.Add("Trigger object is missing.");
        }
        else if ((triggerType == FlowTriggerType.PuzzleStarted ||
                  triggerType == FlowTriggerType.PuzzleCompleted ||
                  triggerType == FlowTriggerType.PuzzleStateChanged) &&
                 trigger.FindPropertyRelative("puzzleDefinition").objectReferenceValue == null)
        {
            warnings.Add("Trigger puzzle is missing.");
        }
        else if (triggerType == FlowTriggerType.DialogueFinished &&
                 trigger.FindPropertyRelative("dialogueGroup").objectReferenceValue == null)
        {
            warnings.Add("Trigger dialogue is missing.");
        }
        else if (triggerType == FlowTriggerType.TutorialCompleted &&
                 trigger.FindPropertyRelative("tutorialDefinition").objectReferenceValue == null)
        {
            warnings.Add("Trigger tutorial is missing.");
        }
        else if (triggerType == FlowTriggerType.ChapterCompleted &&
                 trigger.FindPropertyRelative("chapterId").enumValueIndex == (int)ChapterId.None)
        {
            warnings.Add("Trigger chapter is not selected.");
        }

        SerializedProperty conditions = rule.FindPropertyRelative("conditions");
        for (int i = 0; i < conditions.arraySize; i++)
        {
            SerializedProperty condition = conditions.GetArrayElementAtIndex(i);
            FlowConditionType type = (FlowConditionType)condition.FindPropertyRelative("type").enumValueIndex;
            if (((type == FlowConditionType.PuzzleState || type == FlowConditionType.PuzzleCompleted ||
                  type == FlowConditionType.PuzzleSolved || type == FlowConditionType.PuzzlePlacement) &&
                 condition.FindPropertyRelative("puzzleDefinition").objectReferenceValue == null) ||
                (type == FlowConditionType.ItemOwned &&
                 condition.FindPropertyRelative("itemDefinition").objectReferenceValue == null) ||
                (type == FlowConditionType.Custom &&
                 condition.FindPropertyRelative("conditionKey").objectReferenceValue == null) ||
                (type == FlowConditionType.FlagValue &&
                 condition.FindPropertyRelative("flagKey").objectReferenceValue == null) ||
                (type == FlowConditionType.DialogueCompleted &&
                 condition.FindPropertyRelative("dialogueGroup").objectReferenceValue == null))
            {
                warnings.Add("Condition " + (i + 1) + " has a missing reference.");
            }
            if (type == FlowConditionType.PuzzlePlacement &&
                (string.IsNullOrWhiteSpace(condition.FindPropertyRelative("placementPieceId").stringValue) ||
                 string.IsNullOrWhiteSpace(condition.FindPropertyRelative("placementSlotId").stringValue)))
            {
                warnings.Add("Condition " + (i + 1) + " needs placement piece and slot IDs.");
            }
        }

        if (rule.FindPropertyRelative("successActions").arraySize == 0)
        {
            warnings.Add("This rule has no success actions.");
        }

        AddActionWarnings(rule.FindPropertyRelative("successActions"), "Success", warnings);
        AddActionWarnings(rule.FindPropertyRelative("failureActions"), "Failure", warnings);
        return warnings;
    }

    private static void AddActionWarnings(SerializedProperty actions, string branch, List<string> warnings)
    {
        for (int i = 0; i < actions.arraySize; i++)
        {
            SerializedProperty action = actions.GetArrayElementAtIndex(i);
            FlowActionType type = (FlowActionType)action.FindPropertyRelative("type").enumValueIndex;
            bool invalid = (type == FlowActionType.StartDialogue &&
                            action.FindPropertyRelative("dialogueGroup").objectReferenceValue == null) ||
                           (type == FlowActionType.PlaySequence &&
                            action.FindPropertyRelative("sequence").objectReferenceValue == null) ||
                           (type == FlowActionType.SetFlag &&
                            action.FindPropertyRelative("flagKey").objectReferenceValue == null) ||
                           (type == FlowActionType.Invoke &&
                            action.FindPropertyRelative("actionKey").objectReferenceValue == null) ||
                           (type == FlowActionType.ShowFeedback &&
                            string.IsNullOrWhiteSpace(action.FindPropertyRelative("message").stringValue)) ||
                           (type == FlowActionType.ShowTutorialThenDialogue &&
                            (action.FindPropertyRelative("tutorialDefinition").objectReferenceValue == null ||
                             action.FindPropertyRelative("followupDialogueGroup").objectReferenceValue == null)) ||
                           (type == FlowActionType.AcquireAlbumEntry &&
                            action.FindPropertyRelative("albumEntry").objectReferenceValue == null) ||
                           (type == FlowActionType.AcquireAlbumMemory &&
                            action.FindPropertyRelative("albumMemory").objectReferenceValue == null) ||
                           ((type == FlowActionType.CompleteChapter || type == FlowActionType.AdvanceChapter) &&
                            action.FindPropertyRelative("chapterId").enumValueIndex == (int)ChapterId.None);
            if (invalid)
            {
                warnings.Add(branch + " action " + (i + 1) + " has a missing reference.");
            }
        }
    }

    private void DrawTriggerNode(SerializedProperty rule)
    {
        SerializedProperty ruleId = rule.FindPropertyRelative("ruleId");
        SerializedProperty trigger = rule.FindPropertyRelative("trigger");

        EditorGUILayout.PropertyField(rule.FindPropertyRelative("displayName"), new GUIContent("Name"));
        using (new EditorGUI.DisabledGroupScope(true))
        {
            EditorGUILayout.TextField("Rule ID", ruleId.stringValue);
        }

        EditorGUILayout.PropertyField(trigger.FindPropertyRelative("type"), new GUIContent("Type"));

        FlowTriggerType triggerType = (FlowTriggerType)trigger.FindPropertyRelative("type").enumValueIndex;
        switch (triggerType)
        {
            case FlowTriggerType.ObjectInteracted:
                SerializedProperty matchAnyObject = trigger.FindPropertyRelative("matchAnyObject");
                EditorGUILayout.PropertyField(matchAnyObject, new GUIContent("Any Object"));
                if (matchAnyObject.boolValue)
                {
                    EditorGUILayout.PropertyField(trigger.FindPropertyRelative("excludedObjectDefinition"), new GUIContent("Except"));
                }
                else
                {
                    EditorGUILayout.PropertyField(trigger.FindPropertyRelative("objectDefinition"), new GUIContent("Object"));
                }

                EditorGUILayout.PropertyField(trigger.FindPropertyRelative("interactionType"), new GUIContent("Interaction"));
                EditorGUILayout.PropertyField(trigger.FindPropertyRelative("interactionTiming"), new GUIContent("Timing"));
                break;
            case FlowTriggerType.PuzzleStarted:
            case FlowTriggerType.PuzzleCompleted:
                EditorGUILayout.PropertyField(trigger.FindPropertyRelative("puzzleDefinition"), new GUIContent("Puzzle"));
                break;
            case FlowTriggerType.PuzzleStateChanged:
                EditorGUILayout.PropertyField(trigger.FindPropertyRelative("puzzleDefinition"), new GUIContent("Puzzle"));
                EditorGUILayout.PropertyField(trigger.FindPropertyRelative("previousPuzzleState"), new GUIContent("From"));
                EditorGUILayout.PropertyField(trigger.FindPropertyRelative("currentPuzzleState"), new GUIContent("To"));
                break;
            case FlowTriggerType.DialogueFinished:
                EditorGUILayout.PropertyField(trigger.FindPropertyRelative("dialogueGroup"), new GUIContent("Dialogue"));
                break;
            case FlowTriggerType.TutorialCompleted:
                EditorGUILayout.PropertyField(trigger.FindPropertyRelative("tutorialDefinition"), new GUIContent("Tutorial"));
                break;
            case FlowTriggerType.ChapterCompleted:
                EditorGUILayout.PropertyField(trigger.FindPropertyRelative("chapterId"), new GUIContent("Chapter"));
                break;
        }

        EditorGUILayout.PropertyField(rule.FindPropertyRelative("executionPolicy"), new GUIContent("Execute"));
    }

    private void DrawConditionsNode(SerializedProperty rule)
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
                EditorGUILayout.PropertyField(condition.FindPropertyRelative("puzzleDefinition"), new GUIContent("Puzzle"));
                EditorGUILayout.PropertyField(condition.FindPropertyRelative("puzzleState"), new GUIContent("State"));
            }
            else if (type == FlowConditionType.PuzzleCompleted || type == FlowConditionType.PuzzleSolved)
            {
                EditorGUILayout.PropertyField(condition.FindPropertyRelative("puzzleDefinition"), new GUIContent("Puzzle"));
            }
            else if (type == FlowConditionType.ItemOwned)
            {
                EditorGUILayout.PropertyField(condition.FindPropertyRelative("itemDefinition"), new GUIContent("Item"));
                EditorGUILayout.PropertyField(condition.FindPropertyRelative("itemQuantity"), new GUIContent("Quantity"));
            }
            else if (type == FlowConditionType.PuzzlePlacement)
            {
                EditorGUILayout.PropertyField(condition.FindPropertyRelative("puzzleDefinition"), new GUIContent("Puzzle"));
                EditorGUILayout.PropertyField(condition.FindPropertyRelative("placementPieceId"), new GUIContent("Piece ID"));
                EditorGUILayout.PropertyField(condition.FindPropertyRelative("placementSlotId"), new GUIContent("Slot ID"));
            }
            else if (type == FlowConditionType.Custom)
            {
                EditorGUILayout.PropertyField(condition.FindPropertyRelative("conditionKey"), new GUIContent("Condition Key"));
            }
            else if (type == FlowConditionType.FlagValue)
            {
                EditorGUILayout.PropertyField(condition.FindPropertyRelative("flagKey"), new GUIContent("Flag"));
                EditorGUILayout.PropertyField(condition.FindPropertyRelative("flagValue"), new GUIContent("Value"));
            }
            else if (type == FlowConditionType.DialogueCompleted)
            {
                EditorGUILayout.PropertyField(condition.FindPropertyRelative("dialogueGroup"), new GUIContent("Dialogue"));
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
            int indexToAdd = conditions.arraySize;
            conditions.InsertArrayElementAtIndex(indexToAdd);
            ResetCondition(conditions.GetArrayElementAtIndex(indexToAdd));
        }
    }

    private void DrawActionsNode(SerializedProperty rule, string propertyName)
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
                EditorGUILayout.PropertyField(action.FindPropertyRelative("dialogueGroup"), new GUIContent("Dialogue"));
            }
            else if (type == FlowActionType.PlaySequence)
            {
                EditorGUILayout.PropertyField(action.FindPropertyRelative("sequence"), new GUIContent("Sequence"));
            }
            else if (type == FlowActionType.SetFlag)
            {
                EditorGUILayout.PropertyField(action.FindPropertyRelative("flagKey"), new GUIContent("Flag"));
                EditorGUILayout.PropertyField(action.FindPropertyRelative("flagValue"), new GUIContent("Value"));
            }
            else if (type == FlowActionType.ShowFeedback)
            {
                EditorGUILayout.PropertyField(action.FindPropertyRelative("message"), new GUIContent("Message"));
                EditorGUILayout.PropertyField(action.FindPropertyRelative("blockInteraction"), new GUIContent("Block Interaction"));
            }
            else if (type == FlowActionType.Invoke)
            {
                EditorGUILayout.PropertyField(action.FindPropertyRelative("actionKey"), new GUIContent("Action Key"));
                EditorGUILayout.PropertyField(action.FindPropertyRelative("blockInteraction"), new GUIContent("Block Interaction"));
            }
            else if (type == FlowActionType.ShowTutorialThenDialogue)
            {
                EditorGUILayout.PropertyField(action.FindPropertyRelative("tutorialDefinition"), new GUIContent("Tutorial"));
                EditorGUILayout.PropertyField(action.FindPropertyRelative("followupDialogueGroup"), new GUIContent("Followup Dialogue"));
                EditorGUILayout.PropertyField(action.FindPropertyRelative("blockInteraction"), new GUIContent("Block Interaction"));
            }
            else if (type == FlowActionType.AcquireAlbumEntry)
            {
                EditorGUILayout.PropertyField(action.FindPropertyRelative("albumEntry"), new GUIContent("Card"));
            }
            else if (type == FlowActionType.AcquireAlbumMemory)
            {
                EditorGUILayout.PropertyField(action.FindPropertyRelative("albumMemory"), new GUIContent("Photo"));
            }
            else if (type == FlowActionType.CompleteChapter)
            {
                EditorGUILayout.PropertyField(action.FindPropertyRelative("chapterId"), new GUIContent("Chapter"));
            }
            else if (type == FlowActionType.AdvanceChapter)
            {
                EditorGUILayout.PropertyField(action.FindPropertyRelative("chapterId"), new GUIContent("Completed Chapter"));
                EditorGUILayout.HelpBox("Plays the chapter's Clear Video Clip, then loads its Next Chapter Id. Configure both on the Chapter Definition.", MessageType.Info);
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
            int indexToAdd = actions.arraySize;
            actions.InsertArrayElementAtIndex(indexToAdd);
            ResetAction(actions.GetArrayElementAtIndex(indexToAdd));
        }
    }

    private void AddRule()
    {
        if (rulesProperty == null)
        {
            return;
        }

        Vector2 position = new Vector2(40f, 40f);
        for (int i = 0; i < rulesProperty.arraySize; i++)
        {
            Vector2 existing = rulesProperty.GetArrayElementAtIndex(i)
                .FindPropertyRelative("editorPosition").vector2Value;
            position.y = Mathf.Max(position.y, existing.y + CardHeight + CardGapY);
        }

        int index = rulesProperty.arraySize;
        rulesProperty.InsertArrayElementAtIndex(index);
        SerializedProperty rule = rulesProperty.GetArrayElementAtIndex(index);
        ResetRule(rule);
        rule.FindPropertyRelative("ruleId").stringValue = "flow.rule." + Guid.NewGuid().ToString("N");
        rule.FindPropertyRelative("displayName").stringValue = "New Rule";
        rule.FindPropertyRelative("editorPosition").vector2Value = position;
        serializedDefinition.ApplyModifiedProperties();
        selectedRuleIndex = index;
        focusRuleIndex = index;
        Repaint();
    }

    private static void ResetRule(SerializedProperty rule)
    {
        SerializedProperty trigger = rule.FindPropertyRelative("trigger");
        trigger.FindPropertyRelative("type").enumValueIndex = (int)FlowTriggerType.ObjectInteracted;
        trigger.FindPropertyRelative("interactionTiming").enumValueIndex = (int)FlowInteractionTiming.AfterInteraction;
        trigger.FindPropertyRelative("objectDefinition").objectReferenceValue = null;
        trigger.FindPropertyRelative("matchAnyObject").boolValue = false;
        trigger.FindPropertyRelative("excludedObjectDefinition").objectReferenceValue = null;
        trigger.FindPropertyRelative("interactionType").enumValueIndex = (int)FlowInteractionType.Interact;
        trigger.FindPropertyRelative("puzzleDefinition").objectReferenceValue = null;
        trigger.FindPropertyRelative("dialogueGroup").objectReferenceValue = null;
        trigger.FindPropertyRelative("tutorialDefinition").objectReferenceValue = null;
        trigger.FindPropertyRelative("chapterId").enumValueIndex = (int)ChapterId.None;
        trigger.FindPropertyRelative("previousPuzzleState").enumValueIndex = (int)PuzzleState.InProgress;
        trigger.FindPropertyRelative("currentPuzzleState").enumValueIndex = (int)PuzzleState.Available;
        rule.FindPropertyRelative("conditions").ClearArray();
        rule.FindPropertyRelative("successActions").ClearArray();
        rule.FindPropertyRelative("failureActions").ClearArray();
        rule.FindPropertyRelative("executionPolicy").enumValueIndex = (int)FlowExecutionPolicy.Once;
    }

    private static void ResetCondition(SerializedProperty condition)
    {
        condition.FindPropertyRelative("type").enumValueIndex = (int)FlowConditionType.PuzzleState;
        condition.FindPropertyRelative("puzzleDefinition").objectReferenceValue = null;
        condition.FindPropertyRelative("puzzleState").enumValueIndex = (int)PuzzleState.Completed;
        condition.FindPropertyRelative("dialogueGroup").objectReferenceValue = null;
        condition.FindPropertyRelative("itemDefinition").objectReferenceValue = null;
        condition.FindPropertyRelative("itemQuantity").intValue = 1;
        condition.FindPropertyRelative("conditionKey").objectReferenceValue = null;
        condition.FindPropertyRelative("invert").boolValue = false;
        condition.FindPropertyRelative("flagKey").objectReferenceValue = null;
        condition.FindPropertyRelative("flagValue").boolValue = true;
        condition.FindPropertyRelative("placementPieceId").stringValue = string.Empty;
        condition.FindPropertyRelative("placementSlotId").stringValue = string.Empty;
    }

    private static void ResetAction(SerializedProperty action)
    {
        action.FindPropertyRelative("type").enumValueIndex = (int)FlowActionType.StartDialogue;
        action.FindPropertyRelative("dialogueGroup").objectReferenceValue = null;
        action.FindPropertyRelative("followupDialogueGroup").objectReferenceValue = null;
        action.FindPropertyRelative("sequence").objectReferenceValue = null;
        action.FindPropertyRelative("tutorialDefinition").objectReferenceValue = null;
        action.FindPropertyRelative("actionKey").objectReferenceValue = null;
        action.FindPropertyRelative("albumEntry").objectReferenceValue = null;
        action.FindPropertyRelative("albumMemory").objectReferenceValue = null;
        action.FindPropertyRelative("chapterId").enumValueIndex = (int)ChapterId.None;
        action.FindPropertyRelative("message").stringValue = string.Empty;
        action.FindPropertyRelative("blockInteraction").boolValue = false;
        action.FindPropertyRelative("flagKey").objectReferenceValue = null;
        action.FindPropertyRelative("flagValue").boolValue = true;
    }

    private void AutoLayout()
    {
        if (rulesProperty == null)
        {
            return;
        }

        for (int i = 0; i < rulesProperty.arraySize; i++)
        {
            int column = i % 2;
            int row = i / 2;
            rulesProperty.GetArrayElementAtIndex(i)
                .FindPropertyRelative("editorPosition").vector2Value =
                new Vector2(40f + column * (CardWidth + CardGapX),
                    40f + row * (CardHeight + CardGapY));
        }

        serializedDefinition.ApplyModifiedProperties();
        frameAllPending = true;
        Repaint();
    }

    private void MoveRule(int offset)
    {
        int nextIndex = selectedRuleIndex + offset;
        rulesProperty.MoveArrayElement(selectedRuleIndex, nextIndex);
        selectedRuleIndex = nextIndex;
        serializedDefinition.ApplyModifiedProperties();
        Repaint();
        GUIUtility.ExitGUI();
    }

    public void SetDefinition(FlowDefinition target)
    {
        if (definition == target && serializedDefinition != null)
        {
            return;
        }

        definition = target;
        serializedDefinition = definition != null ? new SerializedObject(definition) : null;
        rulesProperty = serializedDefinition != null ? serializedDefinition.FindProperty("rules") : null;
        selectedRuleIndex = 0;
        focusRuleIndex = -1;
        pan = Vector2.zero;
        zoom = 1f;
        frameAllPending = true;
        listScroll = Vector2.zero;
        detailScroll = Vector2.zero;
        filter = string.Empty;
        Repaint();
    }

    private void HandleCanvasPan(Rect canvas, Event currentEvent)
    {
        bool panButton = currentEvent.button == 2 ||
            (currentEvent.button == 0 && currentEvent.alt);
        if (currentEvent.type == EventType.MouseDown && panButton &&
            canvas.Contains(currentEvent.mousePosition))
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
        else if (currentEvent.type == EventType.MouseUp && isPanning)
        {
            isPanning = false;
            currentEvent.Use();
        }
    }

    private void HandleCanvasZoom(Rect canvas, Event currentEvent)
    {
        if (currentEvent.type != EventType.ScrollWheel ||
            !canvas.Contains(currentEvent.mousePosition))
        {
            return;
        }

        Vector2 localMouse = currentEvent.mousePosition - canvas.position;
        Vector2 graphPosition = (localMouse - pan) / zoom;
        float nextZoom = Mathf.Clamp(zoom * (1f - currentEvent.delta.y * 0.08f),
            MinZoom, MaxZoom);
        pan = localMouse - graphPosition * nextZoom;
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
        FlowDefinition flowDefinition = (FlowDefinition)target;
        EditorGUILayout.LabelField("Rules", flowDefinition.Rules.Count.ToString());
        EditorGUILayout.HelpBox("Edit rules in the Flow Editor.", MessageType.Info);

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
