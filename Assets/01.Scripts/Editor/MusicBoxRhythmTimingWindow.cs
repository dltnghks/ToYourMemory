#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

public sealed class MusicBoxRhythmTimingWindow : EditorWindow
{
    private const string PopupPrefabPath = "Assets/04.Prefabs/UI/Popup/Puzzle/MusicBoxPuzzlePopup.prefab";
    private const string DefaultChartPath = "Assets/08.ScriptableObjects/Core/ChapterContent/Attic/Puzzle/Attic_MusicBoxRhythmChart.asset";
    private const float TimelineHeight = 64f;
    private const float NudgeSeconds = 0.01f;

    [SerializeField] private MusicBoxRhythmChart chart;
    [SerializeField] private List<float> capturedTapTimes = new List<float>();
    [SerializeField] private float cursorTime;
    [SerializeField] private bool loopSegment;
    [SerializeField] private float loopStartTime;
    [SerializeField] private float loopEndTime = 4f;

    private SerializedObject serializedChart;
    private SerializedProperty musicClipProperty;
    private SerializedProperty noteTimesProperty;
    private Vector2 pageScroll;
    private Vector2 noteScroll;
    private AudioClip previewClip;
    private bool ownsPreview;
    private string previewError;
    private MethodInfo playPreviewClipMethod;
    private MethodInfo stopPreviewClipsMethod;
    private MethodInfo isPreviewPlayingMethod;
    private MethodInfo getPreviewSampleMethod;
    private MethodInfo setPreviewSampleMethod;
    private float approachDuration = 1.5f;
    private float hitWindow = 0.16f;

    [MenuItem("ToYourMemory/Puzzle/Music Box Timing Editor", false, 300)]
    private static void OpenWindow()
    {
        MusicBoxRhythmTimingWindow window = GetWindow<MusicBoxRhythmTimingWindow>("Music Box Timing");
        if (Selection.activeObject is MusicBoxRhythmChart selectedChart)
        {
            window.SetChart(selectedChart);
        }
    }

    private void OnEnable()
    {
        minSize = new Vector2(600f, 550f);
        ResolveAudioPreviewMethods();
        ReadPuzzleSettings();
        if (chart == null && Selection.activeObject is MusicBoxRhythmChart selectedChart)
        {
            chart = selectedChart;
        }
        else if (chart == null)
        {
            chart = AssetDatabase.LoadAssetAtPath<MusicBoxRhythmChart>(DefaultChartPath);
        }

        ResolveChartProperties();
        EditorApplication.update += RepaintWhilePreviewing;
    }

    private void OnDisable()
    {
        EditorApplication.update -= RepaintWhilePreviewing;
        StopPreview();
    }

    private void OnLostFocus()
    {
        StopPreview();
    }

    private void OnGUI()
    {
        HandleSpaceTap();
        EditorGUI.BeginChangeCheck();
        MusicBoxRhythmChart selected = (MusicBoxRhythmChart)EditorGUILayout.ObjectField(
            "Rhythm Chart", chart, typeof(MusicBoxRhythmChart), false);
        if (EditorGUI.EndChangeCheck())
        {
            SetChart(selected);
        }

        if (chart == null)
        {
            EditorGUILayout.HelpBox("Select a MusicBoxRhythmChart asset to edit its timing.", MessageType.Info);
            return;
        }

        if (serializedChart == null || serializedChart.targetObject != chart)
        {
            ResolveChartProperties();
        }

        pageScroll = EditorGUILayout.BeginScrollView(pageScroll);
        serializedChart.Update();
        using (new EditorGUI.DisabledGroupScope(EditorApplication.isPlaying))
        {
            EditorGUILayout.PropertyField(musicClipProperty, new GUIContent("Music Clip"));
        }
        AudioClip clip = musicClipProperty.objectReferenceValue as AudioClip;
        if (ownsPreview && previewClip != clip)
        {
            StopPreview();
        }

        DrawChartWarnings(clip);
        DrawPreview(clip);
        using (new EditorGUI.DisabledGroupScope(EditorApplication.isPlaying))
        {
            DrawCapturedTaps(clip);
            DrawNotes(clip);
        }
        serializedChart.ApplyModifiedProperties();
        DrawLiveJudgement();
        EditorGUILayout.EndScrollView();
    }

    private void SetChart(MusicBoxRhythmChart selected)
    {
        if (chart == selected)
        {
            return;
        }

        StopPreview();
        chart = selected;
        cursorTime = 0f;
        capturedTapTimes.Clear();
        ResolveChartProperties();
        Repaint();
    }

    private void ResolveChartProperties()
    {
        serializedChart = chart != null ? new SerializedObject(chart) : null;
        musicClipProperty = serializedChart?.FindProperty("musicClip");
        noteTimesProperty = serializedChart?.FindProperty("noteTimes");
    }

    private void ReadPuzzleSettings()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PopupPrefabPath);
        MusicBoxPuzzlePopup popup = prefab != null ? prefab.GetComponent<MusicBoxPuzzlePopup>() : null;
        if (popup == null)
        {
            return;
        }

        SerializedObject serializedPopup = new SerializedObject(popup);
        approachDuration = serializedPopup.FindProperty("travelDuration").floatValue;
        hitWindow = serializedPopup.FindProperty("hitWindow").floatValue;
    }

    private void DrawChartWarnings(AudioClip clip)
    {
        if (clip == null)
        {
            EditorGUILayout.HelpBox("Assign the music clip before recording taps.", MessageType.Warning);
            return;
        }

        EditorGUILayout.LabelField(
            $"Clip {clip.length:0.000}s  |  Notes {noteTimesProperty.arraySize}  |  Approach {approachDuration:0.00}s  |  Hit window ±{hitWindow * 1000f:0}ms",
            EditorStyles.miniLabel);

        float previous = float.NegativeInfinity;
        for (int i = 0; i < noteTimesProperty.arraySize; i++)
        {
            float time = noteTimesProperty.GetArrayElementAtIndex(i).floatValue;
            if (time < 0f || time >= clip.length)
            {
                EditorGUILayout.HelpBox($"Note {i + 1} at {time:0.000}s is outside the clip.", MessageType.Error);
            }
            else if (time < previous)
            {
                EditorGUILayout.HelpBox($"Note {i + 1} is earlier than the previous note. Sort the chart before playing.", MessageType.Warning);
            }

            previous = time;
        }

        if (noteTimesProperty.arraySize > 0 &&
            noteTimesProperty.GetArrayElementAtIndex(0).floatValue < approachDuration)
        {
            EditorGUILayout.HelpBox("Early notes use the puzzle's audio lead-in so they can enter from the start point.", MessageType.Info);
        }
    }

    private void DrawPreview(AudioClip clip)
    {
        EditorGUILayout.Space(8f);
        EditorGUILayout.LabelField("Audio Preview", EditorStyles.boldLabel);
        if (clip != null)
        {
            EditorGUILayout.LabelField($"Playback position: {GetPreviewTime():0.000}s", EditorStyles.miniLabel);
        }

        using (new EditorGUI.DisabledGroupScope(clip == null || EditorApplication.isPlaying))
        {
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Play from Start"))
            {
                PlayPreview(clip, 0f);
            }

            if (GUILayout.Button("Play from Cursor"))
            {
                PlayPreview(clip, cursorTime);
            }

            if (GUILayout.Button("Stop"))
            {
                StopPreview();
            }

            EditorGUILayout.EndHorizontal();
            cursorTime = Mathf.Clamp(EditorGUILayout.FloatField("Cursor (seconds)", cursorTime),
                0f, clip != null ? clip.length : 0f);
            loopSegment = EditorGUILayout.ToggleLeft("Loop Segment", loopSegment);
            if (loopSegment)
            {
                EditorGUILayout.BeginHorizontal();
                loopStartTime = Mathf.Clamp(EditorGUILayout.FloatField("From", loopStartTime),
                    0f, clip != null ? Mathf.Max(0f, clip.length - 0.1f) : 0f);
                loopEndTime = Mathf.Clamp(EditorGUILayout.FloatField("To", loopEndTime),
                    clip != null ? Mathf.Min(clip.length, loopStartTime + 0.1f) : 0f,
                    clip != null ? clip.length : 0f);
                EditorGUILayout.EndHorizontal();
            }

            DrawTimeline(clip);
        }

        if (!string.IsNullOrEmpty(previewError))
        {
            EditorGUILayout.HelpBox(previewError, MessageType.Warning);
        }
    }

    private void DrawTimeline(AudioClip clip)
    {
        if (clip == null)
        {
            return;
        }

        Rect rect = GUILayoutUtility.GetRect(20f, TimelineHeight, GUILayout.ExpandWidth(true));
        EditorGUI.DrawRect(rect, new Color(0.16f, 0.18f, 0.21f));
        if (loopSegment && clip.length > 0f)
        {
            float from = rect.x + loopStartTime / clip.length * rect.width;
            float to = rect.x + loopEndTime / clip.length * rect.width;
            EditorGUI.DrawRect(new Rect(from, rect.y, Mathf.Max(0f, to - from), rect.height),
                new Color(0.31f, 0.23f, 0.12f));
        }

        for (int i = 0; i < noteTimesProperty.arraySize; i++)
        {
            DrawMarker(rect, noteTimesProperty.GetArrayElementAtIndex(i).floatValue,
                clip.length, new Color(0.3f, 0.75f, 1f), 2f);
        }

        for (int i = 0; i < capturedTapTimes.Count; i++)
        {
            DrawMarker(rect, capturedTapTimes[i], clip.length, new Color(1f, 0.72f, 0.2f), 2f);
        }

        DrawMarker(rect, GetPreviewTime(), clip.length, Color.white, 2f);
        GUI.Label(new Rect(rect.x + 6f, rect.y + 4f, 100f, 18f), "0.00s", EditorStyles.miniLabel);
        GUI.Label(new Rect(rect.xMax - 85f, rect.y + 4f, 80f, 18f),
            $"{clip.length:0.00}s", EditorStyles.miniLabel);
        GUI.Label(new Rect(rect.x + 6f, rect.yMax - 20f, rect.width - 12f, 18f),
            "Blue: chart  |  Orange: recorded taps  |  White: cursor", EditorStyles.miniLabel);

        Event current = Event.current;
        if (current.type == EventType.MouseDown && current.button == 0 && rect.Contains(current.mousePosition))
        {
            cursorTime = Mathf.Clamp01((current.mousePosition.x - rect.x) / rect.width) * clip.length;
            SeekPreview(clip, cursorTime);
            current.Use();
            Repaint();
        }
    }

    private static void DrawMarker(Rect rect, float time, float duration, Color color, float width)
    {
        if (time < 0f || time > duration || duration <= 0f)
        {
            return;
        }

        float x = rect.x + time / duration * rect.width;
        EditorGUI.DrawRect(new Rect(x, rect.y + 20f, width, rect.height - 25f), color);
    }

    private void DrawCapturedTaps(AudioClip clip)
    {
        EditorGUILayout.Space(8f);
        EditorGUILayout.LabelField($"Recorded Taps ({capturedTapTimes.Count})", EditorStyles.boldLabel);
        EditorGUILayout.BeginHorizontal();
        using (new EditorGUI.DisabledGroupScope(clip == null || !IsPreviewPlaying()))
        {
            if (GUILayout.Button("Tap  (Space)", GUILayout.Height(30f)))
            {
                RecordTap();
            }
        }

        bool hasInvalidTaps = clip != null && capturedTapTimes.Exists(time => time < 0f || time >= clip.length);
        using (new EditorGUI.DisabledGroupScope(capturedTapTimes.Count == 0))
        {
            if (GUILayout.Button("Clear Taps", GUILayout.Height(30f)))
            {
                capturedTapTimes.Clear();
            }
        }

        using (new EditorGUI.DisabledGroupScope(clip == null || capturedTapTimes.Count == 0 || hasInvalidTaps))
        {
            if (GUILayout.Button("Replace Chart with Taps", GUILayout.Height(30f)))
            {
                ReplaceNotesWithTaps();
            }
        }

        EditorGUILayout.EndHorizontal();
        if (hasInvalidTaps)
        {
            EditorGUILayout.HelpBox("Some recorded taps are outside the selected clip. Clear them before replacing the chart.",
                MessageType.Warning);
        }

        if (capturedTapTimes.Count > 0)
        {
            EditorGUILayout.LabelField("Taps stay in this window until you replace the chart. Chart changes support Undo.",
                EditorStyles.wordWrappedMiniLabel);
            for (int i = 0; i < capturedTapTimes.Count; i++)
            {
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField($"{i + 1:00}    {capturedTapTimes[i]:0.000}s", GUILayout.Width(130f));
                EditorGUILayout.LabelField(GetNearestNoteOffset(capturedTapTimes[i]), EditorStyles.miniLabel);
                if (GUILayout.Button("Remove", GUILayout.Width(65f)))
                {
                    capturedTapTimes.RemoveAt(i);
                    EditorGUILayout.EndHorizontal();
                    break;
                }

                EditorGUILayout.EndHorizontal();
            }
        }
    }

    private string GetNearestNoteOffset(float tapTime)
    {
        if (noteTimesProperty.arraySize == 0)
        {
            return "";
        }

        float nearest = float.PositiveInfinity;
        for (int i = 0; i < noteTimesProperty.arraySize; i++)
        {
            float offset = tapTime - noteTimesProperty.GetArrayElementAtIndex(i).floatValue;
            if (Mathf.Abs(offset) < Mathf.Abs(nearest))
            {
                nearest = offset;
            }
        }

        return $"Nearest chart note: {nearest * 1000f:+0;-0;0}ms";
    }

    private void DrawNotes(AudioClip clip)
    {
        float maxNoteTime = clip != null ? Mathf.Max(0f, clip.length - 0.001f) : 0f;
        EditorGUILayout.Space(8f);
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField($"Chart Notes ({noteTimesProperty.arraySize})", EditorStyles.boldLabel);
        using (new EditorGUI.DisabledGroupScope(clip == null || clip.length <= 0.001f))
        {
            if (GUILayout.Button("Add at Cursor", GUILayout.Width(110f)))
            {
                int index = noteTimesProperty.arraySize;
                noteTimesProperty.InsertArrayElementAtIndex(index);
                noteTimesProperty.GetArrayElementAtIndex(index).floatValue = Mathf.Clamp(cursorTime, 0f, maxNoteTime);
                SortNotes();
            }
        }

        if (GUILayout.Button("Sort", GUILayout.Width(55f)))
        {
            SortNotes();
        }

        EditorGUILayout.EndHorizontal();
        noteScroll = EditorGUILayout.BeginScrollView(noteScroll, GUILayout.MinHeight(90f), GUILayout.MaxHeight(240f));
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

                if (GUILayout.Button("-10ms", GUILayout.Width(60f)))
                {
                    note.floatValue = Mathf.Clamp(note.floatValue - NudgeSeconds, 0f, maxNoteTime);
                }

                if (GUILayout.Button("+10ms", GUILayout.Width(60f)))
                {
                    note.floatValue = Mathf.Clamp(note.floatValue + NudgeSeconds, 0f, maxNoteTime);
                }
            }

            if (GUILayout.Button("Delete", GUILayout.Width(60f)))
            {
                deleteIndex = i;
            }

            EditorGUILayout.EndHorizontal();
        }

        EditorGUILayout.EndScrollView();
        if (deleteIndex >= 0)
        {
            noteTimesProperty.DeleteArrayElementAtIndex(deleteIndex);
        }
    }

    private void SortNotes()
    {
        List<float> times = new List<float>(noteTimesProperty.arraySize);
        for (int i = 0; i < noteTimesProperty.arraySize; i++)
        {
            times.Add(noteTimesProperty.GetArrayElementAtIndex(i).floatValue);
        }

        times.Sort();
        for (int i = 0; i < times.Count; i++)
        {
            noteTimesProperty.GetArrayElementAtIndex(i).floatValue = times[i];
        }
    }

    private void ReplaceNotesWithTaps()
    {
        capturedTapTimes.Sort();
        noteTimesProperty.arraySize = capturedTapTimes.Count;
        for (int i = 0; i < capturedTapTimes.Count; i++)
        {
            noteTimesProperty.GetArrayElementAtIndex(i).floatValue = capturedTapTimes[i];
        }
    }

    private void DrawLiveJudgement()
    {
        EditorGUILayout.Space(8f);
        EditorGUILayout.LabelField("Play Mode Judgement", EditorStyles.boldLabel);
        if (!EditorApplication.isPlaying)
        {
            EditorGUILayout.HelpBox("Run Chapter 1 in Play Mode to inspect the real puzzle's click offsets here.", MessageType.Info);
            return;
        }

        MusicBoxPuzzlePopup[] popups = UnityEngine.Object.FindObjectsByType<MusicBoxPuzzlePopup>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);
        MusicBoxPuzzlePopup active = null;
        for (int i = 0; i < popups.Length; i++)
        {
            if (popups[i].RhythmChart == chart)
            {
                active = popups[i];
                break;
            }
        }

        if (active == null)
        {
            EditorGUILayout.HelpBox("Open the music box rhythm puzzle in the Game view.", MessageType.Info);
            return;
        }

        EditorGUILayout.LabelField($"Song time: {active.SongTime:0.000}s  |  Playing: {active.IsRhythmPlaying}  |  Mistakes: {active.MistakeCount}");
        if (active.JudgementCount > 0)
        {
            string offset = float.IsNaN(active.LastJudgementOffsetSeconds)
                ? "No nearby note"
                : $"{active.LastJudgementOffsetSeconds * 1000f:+0;-0;0}ms";
            string target = float.IsNaN(active.LastJudgementTargetTime)
                ? "-"
                : $"{active.LastJudgementTargetTime:0.000}s";
            string outcome = active.LastJudgementWasInput
                ? active.LastJudgementSucceeded ? "Hit" : "Wrong click"
                : "Missed note";
            EditorGUILayout.LabelField($"Last: {outcome}  |  Target: {target}  |  Offset: {offset}");
        }
    }

    private void HandleSpaceTap()
    {
        Event current = Event.current;
        if (current.type != EventType.KeyDown || current.keyCode != KeyCode.Space ||
            EditorGUIUtility.editingTextField || !IsPreviewPlaying())
        {
            return;
        }

        RecordTap();
        current.Use();
    }

    private void RecordTap()
    {
        if (previewClip == null || !IsPreviewPlaying())
        {
            return;
        }

        float tapTime = GetPreviewTime();
        if (tapTime < 0f || tapTime >= previewClip.length)
        {
            return;
        }

        capturedTapTimes.Add(tapTime);
        Repaint();
    }

    private void RepaintWhilePreviewing()
    {
        bool playing = IsPreviewPlaying();
        if (playing && loopSegment && previewClip != null && loopEndTime > loopStartTime &&
            GetPreviewTime() >= loopEndTime)
        {
            SeekPreview(previewClip, loopStartTime);
        }

        if (playing || EditorApplication.isPlaying)
        {
            Repaint();
        }
    }

    private void ResolveAudioPreviewMethods()
    {
        Type audioUtil = typeof(Editor).Assembly.GetType("UnityEditor.AudioUtil");
        if (audioUtil == null)
        {
            previewError = "Unity audio preview API is unavailable in this Editor version.";
            return;
        }

        BindingFlags flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        playPreviewClipMethod = audioUtil.GetMethod("PlayPreviewClip", flags, null,
            new[] { typeof(AudioClip), typeof(int), typeof(bool) }, null);
        stopPreviewClipsMethod = audioUtil.GetMethod("StopAllPreviewClips", flags);
        isPreviewPlayingMethod = audioUtil.GetMethod("IsPreviewClipPlaying", flags);
        getPreviewSampleMethod = audioUtil.GetMethod("GetPreviewClipSamplePosition", flags);
        setPreviewSampleMethod = audioUtil.GetMethod("SetPreviewClipSamplePosition", flags, null,
            new[] { typeof(AudioClip), typeof(int) }, null);
        if (playPreviewClipMethod == null || stopPreviewClipsMethod == null ||
            isPreviewPlayingMethod == null || getPreviewSampleMethod == null)
        {
            previewError = "Unity audio preview methods changed. Use the Play Mode judgement panel instead.";
        }
    }

    private void PlayPreview(AudioClip clip, float time)
    {
        if (clip == null || playPreviewClipMethod == null || stopPreviewClipsMethod == null)
        {
            return;
        }

        StopPreview();
        try
        {
            int sample = Mathf.Clamp(Mathf.RoundToInt(time * clip.frequency), 0, Mathf.Max(0, clip.samples - 1));
            playPreviewClipMethod.Invoke(null, new object[] { clip, sample, false });
            previewClip = clip;
            ownsPreview = true;
            previewError = null;
        }
        catch (Exception exception)
        {
            previewError = exception.InnerException?.Message ?? exception.Message;
        }
    }

    private void StopPreview()
    {
        if (ownsPreview && stopPreviewClipsMethod != null)
        {
            try
            {
                stopPreviewClipsMethod.Invoke(null, null);
            }
            catch (Exception exception)
            {
                previewError = exception.InnerException?.Message ?? exception.Message;
            }
        }

        ownsPreview = false;
        previewClip = null;
    }

    private bool IsPreviewPlaying()
    {
        if (!ownsPreview || isPreviewPlayingMethod == null)
        {
            return false;
        }

        try
        {
            return (bool)isPreviewPlayingMethod.Invoke(null, null);
        }
        catch (Exception exception)
        {
            previewError = exception.InnerException?.Message ?? exception.Message;
            return false;
        }
    }

    private float GetPreviewTime()
    {
        if (previewClip == null || !IsPreviewPlaying() || getPreviewSampleMethod == null)
        {
            return cursorTime;
        }

        try
        {
            int sample = (int)getPreviewSampleMethod.Invoke(null, null);
            return Mathf.Clamp((float)sample / previewClip.frequency, 0f, previewClip.length);
        }
        catch (Exception exception)
        {
            previewError = exception.InnerException?.Message ?? exception.Message;
            return cursorTime;
        }
    }

    private void SeekPreview(AudioClip clip, float time)
    {
        if (clip == null || !IsPreviewPlaying() || setPreviewSampleMethod == null)
        {
            return;
        }

        try
        {
            int sample = Mathf.Clamp(Mathf.RoundToInt(time * clip.frequency), 0, Mathf.Max(0, clip.samples - 1));
            setPreviewSampleMethod.Invoke(null, new object[] { clip, sample });
        }
        catch (Exception exception)
        {
            previewError = exception.InnerException?.Message ?? exception.Message;
        }
    }
}
#endif
