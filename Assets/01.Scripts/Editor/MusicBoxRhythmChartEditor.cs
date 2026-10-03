#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(MusicBoxRhythmChart))]
public sealed class MusicBoxRhythmChartEditor : Editor
{
    private SerializedProperty musicClipProperty;
    private SerializedProperty noteTimesProperty;

    private void OnEnable()
    {
        musicClipProperty = serializedObject.FindProperty("musicClip");
        noteTimesProperty = serializedObject.FindProperty("noteTimes");
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        EditorGUILayout.PropertyField(musicClipProperty);

        AudioClip clip = musicClipProperty.objectReferenceValue as AudioClip;
        float maxNoteTime = clip != null ? Mathf.Max(0f, clip.length - 0.001f) : 0f;
        if (clip == null)
        {
            EditorGUILayout.HelpBox("Assign a music clip before adding notes.", MessageType.Info);
        }
        else
        {
            EditorGUILayout.LabelField($"Clip length: {clip.length:0.000}s", EditorStyles.miniLabel);
        }

        EditorGUILayout.Space();
        EditorGUILayout.LabelField($"Notes ({noteTimesProperty.arraySize})", EditorStyles.boldLabel);
        int deleteIndex = -1;
        for (int i = 0; i < noteTimesProperty.arraySize; i++)
        {
            SerializedProperty note = noteTimesProperty.GetArrayElementAtIndex(i);
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField($"{i + 1:00}", GUILayout.Width(30f));
            using (new EditorGUI.DisabledGroupScope(clip == null))
            {
                EditorGUI.BeginChangeCheck();
                float editedTime = EditorGUILayout.FloatField(note.floatValue);
                if (EditorGUI.EndChangeCheck())
                {
                    note.floatValue = Mathf.Clamp(editedTime, 0f, maxNoteTime);
                }
            }

            if (GUILayout.Button("Delete", GUILayout.Width(60f)))
            {
                deleteIndex = i;
            }

            EditorGUILayout.EndHorizontal();
            if (clip != null && (note.floatValue < 0f || note.floatValue >= clip.length))
            {
                EditorGUILayout.HelpBox($"Note {i + 1} is outside the clip. Edit or delete it.", MessageType.Error);
            }
        }

        if (deleteIndex >= 0)
        {
            noteTimesProperty.DeleteArrayElementAtIndex(deleteIndex);
        }

        using (new EditorGUI.DisabledGroupScope(clip == null || clip.length <= 0.001f))
        {
            if (GUILayout.Button("Add Note"))
            {
                int index = noteTimesProperty.arraySize;
                noteTimesProperty.InsertArrayElementAtIndex(index);
                noteTimesProperty.GetArrayElementAtIndex(index).floatValue = 0f;
            }
        }

        serializedObject.ApplyModifiedProperties();
        if (GUILayout.Button("Open Timing Editor"))
        {
            Selection.activeObject = target;
            EditorApplication.ExecuteMenuItem("ToYourMemory/Puzzle/Music Box Timing Editor");
        }
    }
}
#endif
