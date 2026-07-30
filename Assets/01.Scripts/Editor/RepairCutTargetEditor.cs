using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(RepairCutTarget))]
public sealed class RepairCutTargetEditor : Editor
{
    private SerializedProperty requiredPath;
    private float correctionStep = 0.01f;

    private void OnEnable()
    {
        requiredPath = serializedObject.FindProperty("requiredPath");
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        DrawDefaultInspector();

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Path Editing", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Scene 뷰에서 주황색 포인트를 드래그해 경로를 수정할 수 있습니다.", MessageType.Info);

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Subdivide All Segments"))
            {
                SubdivideAllSegments();
            }

            if (GUILayout.Button("Remove Last Point"))
            {
                RemoveLastPoint();
            }
        }

        correctionStep = EditorGUILayout.FloatField("Correction Step", correctionStep);
        correctionStep = Mathf.Max(0.001f, correctionStep);
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Clamp Values"))
            {
                CorrectPointValues(false);
            }

            if (GUILayout.Button("Snap to Grid"))
            {
                CorrectPointValues(true);
            }
        }

        serializedObject.ApplyModifiedProperties();
    }

    private void OnSceneGUI()
    {
        serializedObject.Update();
        RectTransform rectTransform = ((RepairCutTarget)target).transform as RectTransform;
        if (rectTransform == null || requiredPath == null || requiredPath.arraySize == 0)
        {
            return;
        }

        Handles.color = new Color(1f, 0.35f, 0.05f, 1f);
        for (int i = 0; i < requiredPath.arraySize; i++)
        {
            SerializedProperty pointProperty = requiredPath.GetArrayElementAtIndex(i);
            Vector3 worldPoint = ToWorldPoint(rectTransform, pointProperty.vector2Value);
            float handleSize = HandleUtility.GetHandleSize(worldPoint) * 0.07f;

            EditorGUI.BeginChangeCheck();
            Vector3 movedPoint = Handles.FreeMoveHandle(worldPoint, handleSize, Vector3.zero, Handles.DotHandleCap);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(target, "Move Repair Cut Point");
                pointProperty.vector2Value = ToNormalizedPoint(rectTransform, movedPoint);
                serializedObject.ApplyModifiedProperties();
                EditorUtility.SetDirty(target);
            }

            if (i > 0)
            {
                Vector3 previousPoint = ToWorldPoint(
                    rectTransform,
                    requiredPath.GetArrayElementAtIndex(i - 1).vector2Value);
                Handles.DrawAAPolyLine(4f, previousPoint, worldPoint);
            }
        }

        if (requiredPath.arraySize > 2 &&
            Vector2.Distance(
                requiredPath.GetArrayElementAtIndex(0).vector2Value,
                requiredPath.GetArrayElementAtIndex(requiredPath.arraySize - 1).vector2Value) > 0.0001f)
        {
            Handles.DrawAAPolyLine(
                4f,
                ToWorldPoint(rectTransform, requiredPath.GetArrayElementAtIndex(requiredPath.arraySize - 1).vector2Value),
                ToWorldPoint(rectTransform, requiredPath.GetArrayElementAtIndex(0).vector2Value));
        }

        serializedObject.ApplyModifiedProperties();
    }

    private void SubdivideAllSegments()
    {
        if (requiredPath == null || requiredPath.arraySize < 2)
        {
            return;
        }

        Vector2[] points = new Vector2[requiredPath.arraySize];
        for (int i = 0; i < points.Length; i++)
        {
            points[i] = requiredPath.GetArrayElementAtIndex(i).vector2Value;
        }

        Undo.RecordObject(target, "Subdivide Repair Cut Path");
        requiredPath.arraySize = points.Length * 2 - 1;
        for (int i = 0; i < points.Length - 1; i++)
        {
            requiredPath.GetArrayElementAtIndex(i * 2).vector2Value = points[i];
            requiredPath.GetArrayElementAtIndex(i * 2 + 1).vector2Value = Vector2.Lerp(points[i], points[i + 1], 0.5f);
        }
        requiredPath.GetArrayElementAtIndex(requiredPath.arraySize - 1).vector2Value = points[points.Length - 1];
        serializedObject.ApplyModifiedProperties();
        EditorUtility.SetDirty(target);
    }

    private void RemoveLastPoint()
    {
        if (requiredPath == null || requiredPath.arraySize <= 2)
        {
            return;
        }

        Undo.RecordObject(target, "Remove Repair Cut Point");
        requiredPath.DeleteArrayElementAtIndex(requiredPath.arraySize - 1);
        serializedObject.ApplyModifiedProperties();
        EditorUtility.SetDirty(target);
    }

    private void CorrectPointValues(bool snapToGrid)
    {
        if (requiredPath == null)
        {
            return;
        }

        Undo.RecordObject(target, snapToGrid ? "Snap Repair Cut Points" : "Clamp Repair Cut Points");
        for (int i = 0; i < requiredPath.arraySize; i++)
        {
            SerializedProperty point = requiredPath.GetArrayElementAtIndex(i);
            Vector2 value = point.vector2Value;
            if (snapToGrid)
            {
                value.x = Mathf.Round(value.x / correctionStep) * correctionStep;
                value.y = Mathf.Round(value.y / correctionStep) * correctionStep;
            }

            point.vector2Value = new Vector2(Mathf.Clamp01(value.x), Mathf.Clamp01(value.y));
        }

        serializedObject.ApplyModifiedProperties();
        EditorUtility.SetDirty(target);
    }

    private static Vector3 ToWorldPoint(RectTransform rectTransform, Vector2 normalizedPoint)
    {
        Rect rect = rectTransform.rect;
        Vector2 localPoint = new Vector2(
            Mathf.Lerp(rect.xMin, rect.xMax, normalizedPoint.x),
            Mathf.Lerp(rect.yMin, rect.yMax, normalizedPoint.y));
        return rectTransform.TransformPoint(localPoint);
    }

    private static Vector2 ToNormalizedPoint(RectTransform rectTransform, Vector3 worldPoint)
    {
        Rect rect = rectTransform.rect;
        Vector2 localPoint = rectTransform.InverseTransformPoint(worldPoint);
        return new Vector2(
            Mathf.Clamp01(Mathf.InverseLerp(rect.xMin, rect.xMax, localPoint.x)),
            Mathf.Clamp01(Mathf.InverseLerp(rect.yMin, rect.yMax, localPoint.y)));
    }
}
