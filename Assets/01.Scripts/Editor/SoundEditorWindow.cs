using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

public sealed class SoundEditorWindow : EditorWindow
{
    private const string StyleSheetPath = "Assets/01.Scripts/Editor/SoundEditorWindow.uss";
    [SerializeField] private SoundDefinition selectedDefinition;
    [SerializeField] private AudioClip selectedClip;
    [SerializeField] private float previewVolume = 0.8f;
    [SerializeField] private bool loopPreview;

    private readonly List<SoundDefinition> definitions = new List<SoundDefinition>();
    private readonly List<SoundDefinition> filteredDefinitions = new List<SoundDefinition>();
    private readonly List<AudioClip> clips = new List<AudioClip>();
    private SoundWaveformCache waveformCache;
    private SoundEditorPreview preview;
    private SerializedObject definitionObject;
    private ToolbarSearchField searchField;
    private ListView assetList;
    private ObjectField definitionField;
    private DropdownField clipField;
    private Label metadataLabel;
    private Label waveformStatus;
    private Label durationLabel;
    private Label totalLabel;
    private Label playheadLabel;
    private Label previewStatus;
    private Label dirtyLabel;
    private HelpBox rhythmNote;
    private SoundWaveformElement waveform;
    private FloatField startField;
    private FloatField endField;
    private FloatField fadeInField;
    private FloatField fadeOutField;
    private Button playButton;
    private Button stopButton;
    private Button resetButton;
    private Button saveButton;
    private bool refreshing;
    private int dragUndoGroup = -1;

    public SoundDefinition SelectedDefinition => selectedDefinition;
    public AudioClip SelectedClip => selectedClip;

    [MenuItem("ToYourMemory/Audio/Sound Editor", false, 200)]
    public static SoundEditorWindow Open()
    {
        SoundEditorWindow window = GetWindow<SoundEditorWindow>();
        window.titleContent = new GUIContent("Sound Editor");
        window.minSize = new Vector2(730f, 620f);
        window.Show();
        return window;
    }

    public static SoundEditorWindow Open(SoundDefinition definition)
    {
        SoundEditorWindow window = Open();
        window.SelectDefinition(definition);
        return window;
    }

    [OnOpenAsset]
    private static bool OnOpenAsset(int instanceId, int line)
    {
        if (EditorUtility.InstanceIDToObject(instanceId) is SoundDefinition definition)
        {
            Open(definition);
            return true;
        }
        return false;
    }

    private void OnEnable()
    {
        waveformCache = new SoundWaveformCache();
        waveformCache.Changed += OnWaveformChanged;
        preview = new SoundEditorPreview();
        preview.StatusChanged += OnPreviewStatusChanged;
        Selection.selectionChanged += OnSelectionChanged;
        Undo.undoRedoPerformed += OnUndoRedo;
        EditorApplication.projectChanged += OnProjectChanged;
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
        EditorApplication.update += UpdatePreviewDisplay;
        AssemblyReloadEvents.beforeAssemblyReload += StopPreview;
    }

    private void OnDisable()
    {
        Selection.selectionChanged -= OnSelectionChanged;
        Undo.undoRedoPerformed -= OnUndoRedo;
        EditorApplication.projectChanged -= OnProjectChanged;
        EditorApplication.playModeStateChanged -= OnPlayModeChanged;
        EditorApplication.update -= UpdatePreviewDisplay;
        AssemblyReloadEvents.beforeAssemblyReload -= StopPreview;
        waveformCache?.Dispose();
        waveformCache = null;
        preview?.Dispose();
        preview = null;
    }

    public void CreateGUI()
    {
        rootVisualElement.Clear();
        rootVisualElement.AddToClassList("sound-editor-root");
        StyleSheet styleSheet = AssetDatabase.LoadAssetAtPath<StyleSheet>(StyleSheetPath);
        if (styleSheet != null)
        {
            rootVisualElement.styleSheets.Add(styleSheet);
        }

        VisualElement toolbar = new VisualElement();
        toolbar.AddToClassList("sound-editor-toolbar");
        Label heading = new Label("Sound Editor");
        heading.AddToClassList("sound-editor-heading");
        toolbar.Add(heading);
        dirtyLabel = new Label();
        dirtyLabel.AddToClassList("sound-editor-dirty");
        toolbar.Add(dirtyLabel);
        saveButton = MakeButton("Save", SaveSelected, true);
        toolbar.Add(saveButton);
        toolbar.Add(MakeButton("Undo", Undo.PerformUndo));
        toolbar.Add(MakeButton("Redo", Undo.PerformRedo));
        rootVisualElement.Add(toolbar);

        TwoPaneSplitView split = new TwoPaneSplitView(0, 245f, TwoPaneSplitViewOrientation.Horizontal);
        split.AddToClassList("sound-editor-split");
        VisualElement sidebar = new VisualElement();
        sidebar.AddToClassList("sound-editor-sidebar");
        searchField = new ToolbarSearchField { name = "soundSearch", tooltip = "파일 이름, SoundId 이름 또는 번호로 검색" };
        searchField.AddToClassList("sound-editor-search");
        searchField.RegisterValueChangedCallback(evt => FilterDefinitions());
        sidebar.Add(searchField);
        assetList = new ListView(filteredDefinitions, 30f, () => new Label(), BindAssetRow)
        {
            name = "soundDefinitions",
            selectionType = SelectionType.Single
        };
        assetList.AddToClassList("sound-editor-assets");
        assetList.selectionChanged += OnAssetSelectionChanged;
        sidebar.Add(assetList);
        sidebar.Add(MakeButton("목록 새로고침", RefreshDefinitions));
        split.Add(sidebar);

        ScrollView details = new ScrollView();
        details.AddToClassList("sound-editor-details");
        VisualElement content = new VisualElement();
        content.AddToClassList("sound-editor-content");
        definitionField = new ObjectField("Sound Definition")
        {
            name = "soundDefinition", objectType = typeof(SoundDefinition), allowSceneObjects = false
        };
        definitionField.RegisterValueChangedCallback(evt => SelectDefinition(evt.newValue as SoundDefinition));
        content.Add(definitionField);
        metadataLabel = new Label();
        metadataLabel.AddToClassList("sound-editor-description");
        content.Add(metadataLabel);
        clipField = new DropdownField("편집할 음원") { name = "audioClip" };
        clipField.RegisterValueChangedCallback(evt =>
        {
            if (!refreshing && clipField.index >= 0 && clipField.index < clips.Count)
            {
                SelectClip(clips[clipField.index]);
            }
        });
        content.Add(clipField);
        rhythmNote = new HelpBox("오르골은 차트 음원과 같은 클립에 설정을 적용합니다. 노트 시간은 원본 음원 기준이며, 구간 밖 노트는 제외됩니다.", HelpBoxMessageType.Info);
        content.Add(rhythmNote);
        Label rangeHeading = new Label("재생 구간 · 원본 음원 기준 / 초");
        rangeHeading.AddToClassList("sound-editor-subheading");
        content.Add(rangeHeading);
        waveform = new SoundWaveformElement();
        waveform.RangeChanged += OnWaveformRangeChanged;
        waveform.DragStarted += BeginRangeDrag;
        waveform.DragEnded += EndRangeDrag;
        content.Add(waveform);
        VisualElement timeline = MakeRow();
        timeline.AddToClassList("sound-editor-timeline");
        timeline.Add(new Label("0.000 s"));
        playheadLabel = new Label("재생 위치 —");
        timeline.Add(playheadLabel);
        totalLabel = new Label();
        timeline.Add(totalLabel);
        content.Add(timeline);
        waveformStatus = new Label();
        waveformStatus.AddToClassList("sound-editor-description");
        content.Add(waveformStatus);
        VisualElement rangeRow = MakeRow();
        startField = MakeTimeField("시작 (s)", "startSeconds");
        endField = MakeTimeField("종료 (s)", "endSeconds");
        endField.tooltip = "0을 입력하면 음원 끝까지 재생합니다.";
        rangeRow.Add(startField);
        rangeRow.Add(endField);
        content.Add(rangeRow);
        VisualElement fadeRow = MakeRow();
        fadeInField = MakeTimeField("Fade In (s)", "fadeInSeconds");
        fadeOutField = MakeTimeField("Fade Out (s)", "fadeOutSeconds");
        fadeRow.Add(fadeInField);
        fadeRow.Add(fadeOutField);
        content.Add(fadeRow);
        durationLabel = new Label();
        durationLabel.AddToClassList("sound-editor-summary");
        content.Add(durationLabel);
        resetButton = MakeButton("전체 음원으로 초기화", ResetSelectedRange);
        content.Add(resetButton);

        Label previewHeading = new Label("구간 미리듣기");
        previewHeading.AddToClassList("sound-editor-subheading");
        content.Add(previewHeading);
        VisualElement previewRow = MakeRow();
        playButton = MakeButton("▶ Play Range", PlaySelectedRange, true);
        playButton.name = "playRange";
        stopButton = MakeButton("■ Stop", StopPreview);
        stopButton.name = "stopPreview";
        previewRow.Add(playButton);
        previewRow.Add(stopButton);
        Toggle loopToggle = new Toggle("Loop Preview") { name = "loopPreview", value = loopPreview };
        loopToggle.RegisterValueChangedCallback(evt =>
        {
            loopPreview = evt.newValue;
            preview?.SetLoop(loopPreview);
        });
        previewRow.Add(loopToggle);
        content.Add(previewRow);
        Slider volumeSlider = new Slider("미리듣기 볼륨", 0f, 1f) { value = previewVolume, showInputField = true };
        volumeSlider.RegisterValueChangedCallback(evt =>
        {
            previewVolume = evt.newValue;
            preview?.SetGain(previewVolume * (selectedDefinition != null ? selectedDefinition.Volume : 1f));
        });
        content.Add(volumeSlider);
        previewStatus = new Label("게임 재생을 중지한 에디터에서 미리듣기할 수 있습니다. 변경은 선택한 에셋에만 저장됩니다.");
        previewStatus.AddToClassList("sound-editor-status");
        content.Add(previewStatus);
        details.Add(content);
        split.Add(details);
        rootVisualElement.Add(split);

        RefreshDefinitions();
        if (selectedDefinition == null && Selection.activeObject is SoundDefinition activeDefinition)
        {
            selectedDefinition = activeDefinition;
        }
        SelectDefinition(selectedDefinition);
    }

    public void SelectDefinition(SoundDefinition definition)
    {
        StopPreview();
        selectedDefinition = definition;
        definitionObject = definition != null ? new SerializedObject(definition) : null;
        if (definitionField == null)
        {
            return;
        }

        refreshing = true;
        definitionField.SetValueWithoutNotify(definition);
        clips.Clear();
        List<string> choices = new List<string>();
        if (definitionObject != null)
        {
            SerializedProperty clipArray = definitionObject.FindProperty("clips");
            for (int index = 0; index < clipArray.arraySize; index++)
            {
                AudioClip clip = clipArray.GetArrayElementAtIndex(index).objectReferenceValue as AudioClip;
                if (clip != null)
                {
                    clips.Add(clip);
                    choices.Add($"{index + 1}. {clip.name}");
                }
            }
        }
        if (!clips.Contains(selectedClip))
        {
            selectedClip = clips.Count > 0 ? clips[0] : null;
        }
        clipField.choices = choices.Count > 0 ? choices : new List<string> { "음원 없음" };
        clipField.index = Mathf.Max(0, clips.IndexOf(selectedClip));
        clipField.SetEnabled(clips.Count > 0);
        metadataLabel.text = definition != null
            ? $"{definition.SoundId} ({(int)definition.SoundId}) · {definition.Channel} · 음원 {clips.Count}개\n{AssetDatabase.GetAssetPath(definition)}"
            : "왼쪽에서 Sound Definition을 선택하거나 에셋을 이곳에 드래그하세요.";
        rhythmNote.EnableInClassList("sound-editor-hidden", definition == null || definition.SoundId != SoundId.Chapter01MusicBox);
        int definitionIndex = filteredDefinitions.IndexOf(definition);
        assetList.SetSelectionWithoutNotify(definitionIndex >= 0 ? new[] { definitionIndex } : Array.Empty<int>());
        refreshing = false;
        RefreshRange();
        RefreshWaveform();
    }

    public void SelectClip(AudioClip clip)
    {
        if (!clips.Contains(clip))
        {
            return;
        }
        StopPreview();
        selectedClip = clip;
        refreshing = true;
        clipField.index = clips.IndexOf(clip);
        refreshing = false;
        RefreshRange();
        RefreshWaveform();
    }

    public void SetSelectedRange(float startSeconds, float endSeconds, float fadeInSeconds, float fadeOutSeconds)
    {
        if (selectedDefinition == null || selectedClip == null)
        {
            return;
        }
        float minimumDuration = 1f / Mathf.Max(1, selectedClip.frequency);
        float duration = selectedClip.samples / (float)Mathf.Max(1, selectedClip.frequency);
        float start = Mathf.Clamp(FiniteOrZero(startSeconds), 0f, Mathf.Max(0f, duration - minimumDuration));
        float end = FiniteOrZero(endSeconds);
        end = end <= 0f ? duration : Mathf.Clamp(end, start + minimumDuration, duration);
        float fadeIn = Mathf.Clamp(FiniteOrZero(fadeInSeconds), 0f, end - start);
        float fadeOut = Mathf.Clamp(FiniteOrZero(fadeOutSeconds), 0f, end - start);
        StopPreview();
        Undo.RecordObject(selectedDefinition, "Edit sound playback range");
        definitionObject.Update();
        SerializedProperty entries = definitionObject.FindProperty("clipSettings");
        SerializedProperty entry = FindClipSettings(entries, selectedClip);
        if (entry == null)
        {
            int index = entries.arraySize;
            entries.arraySize++;
            entry = entries.GetArrayElementAtIndex(index);
        }
        entry.FindPropertyRelative("clip").objectReferenceValue = selectedClip;
        entry.FindPropertyRelative("startSeconds").floatValue = start;
        entry.FindPropertyRelative("endSeconds").floatValue = Mathf.Approximately(end, duration) ? 0f : end;
        entry.FindPropertyRelative("fadeInSeconds").floatValue = fadeIn;
        entry.FindPropertyRelative("fadeOutSeconds").floatValue = fadeOut;
        definitionObject.ApplyModifiedProperties();
        RefreshRange();
    }

    public void ResetSelectedRange()
    {
        if (selectedDefinition == null || selectedClip == null)
        {
            return;
        }
        StopPreview();
        Undo.RecordObject(selectedDefinition, "Reset sound playback range");
        definitionObject.Update();
        SerializedProperty entries = definitionObject.FindProperty("clipSettings");
        for (int index = entries.arraySize - 1; index >= 0; index--)
        {
            if (entries.GetArrayElementAtIndex(index).FindPropertyRelative("clip").objectReferenceValue == selectedClip)
            {
                entries.DeleteArrayElementAtIndex(index);
            }
        }
        definitionObject.ApplyModifiedProperties();
        RefreshRange();
    }

    public void SaveSelected()
    {
        if (selectedDefinition != null)
        {
            AssetDatabase.SaveAssetIfDirty(selectedDefinition);
            OnPreviewStatusChanged("선택한 Sound Definition을 저장했습니다.");
            RefreshDirtyIndicator();
        }
    }

    public void PlaySelectedRange()
    {
        if (selectedDefinition == null || selectedClip == null)
        {
            return;
        }
        definitionObject.Update();
        Vector2 pitchRange = definitionObject.FindProperty("pitchRange").vector2Value;
        float pitch = Mathf.Clamp((pitchRange.x + pitchRange.y) * 0.5f, 0.01f, 3f);
        preview?.Play(selectedDefinition.GetPlaybackSettings(selectedClip), selectedDefinition.Volume * previewVolume, pitch, loopPreview);
    }

    public void StopPreview()
    {
        bool wasPlaying = preview != null && preview.IsPlaying;
        preview?.Stop();
        waveform?.SetPosition(-1f);
        if (wasPlaying)
        {
            OnPreviewStatusChanged("미리듣기 중지");
        }
    }

    private void RefreshRange()
    {
        if (waveform == null)
        {
            return;
        }
        bool hasClip = selectedDefinition != null && selectedClip != null;
        startField.SetEnabled(hasClip);
        endField.SetEnabled(hasClip);
        fadeInField.SetEnabled(hasClip);
        fadeOutField.SetEnabled(hasClip);
        resetButton.SetEnabled(hasClip);
        playButton.SetEnabled(hasClip && !EditorApplication.isPlayingOrWillChangePlaymode);
        SoundPlaybackSettings settings = hasClip ? selectedDefinition.GetPlaybackSettings(selectedClip) : default;
        startField.SetValueWithoutNotify(settings.StartSeconds);
        endField.SetValueWithoutNotify(settings.EndSeconds);
        fadeInField.SetValueWithoutNotify(settings.FadeInSeconds);
        fadeOutField.SetValueWithoutNotify(settings.FadeOutSeconds);
        waveform.SetRange(settings.StartSeconds, settings.EndSeconds, settings.FadeInSeconds, settings.FadeOutSeconds);
        float duration = hasClip ? selectedClip.samples / (float)Mathf.Max(1, selectedClip.frequency) : 0f;
        totalLabel.text = $"{duration:F3} s";
        durationLabel.text = hasClip
            ? $"선택 구간 {settings.DurationSeconds:F3} s / 전체 {duration:F3} s · {selectedClip.frequency:N0} Hz · {selectedClip.channels} ch"
            : "음원이 없는 정의에는 재생 구간을 설정할 수 없습니다.";
        RefreshDirtyIndicator();
    }

    private void RefreshWaveform()
    {
        if (waveform == null)
        {
            return;
        }
        SoundWaveformCache.Waveform data = waveformCache?.Get(selectedClip);
        float duration = selectedClip != null ? selectedClip.samples / (float)Mathf.Max(1, selectedClip.frequency) : 0f;
        waveform.SetWaveform(data?.Peaks, duration);
        waveformStatus.text = data != null ? data.Status : "음원을 선택하면 파형과 구간 핸들이 표시됩니다.";
    }

    private void RefreshDefinitions()
    {
        definitions.Clear();
        foreach (string guid in AssetDatabase.FindAssets("t:SoundDefinition"))
        {
            SoundDefinition definition = AssetDatabase.LoadAssetAtPath<SoundDefinition>(AssetDatabase.GUIDToAssetPath(guid));
            if (definition != null)
            {
                definitions.Add(definition);
            }
        }
        definitions.Sort((left, right) =>
        {
            int idOrder = ((int)left.SoundId).CompareTo((int)right.SoundId);
            return idOrder != 0 ? idOrder : string.Compare(left.name, right.name, StringComparison.OrdinalIgnoreCase);
        });
        FilterDefinitions();
    }

    private void FilterDefinitions()
    {
        string query = searchField != null ? searchField.value.Trim() : string.Empty;
        filteredDefinitions.Clear();
        foreach (SoundDefinition definition in definitions)
        {
            if (query.Length == 0 || definition.name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ||
                definition.SoundId.ToString().IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ||
                ((int)definition.SoundId).ToString() == query)
            {
                filteredDefinitions.Add(definition);
            }
        }
        assetList?.Rebuild();
        int index = filteredDefinitions.IndexOf(selectedDefinition);
        assetList?.SetSelectionWithoutNotify(index >= 0 ? new[] { index } : Array.Empty<int>());
    }

    private void BindAssetRow(VisualElement element, int index)
    {
        SoundDefinition definition = filteredDefinitions[index];
        Label label = (Label)element;
        label.text = $"{(int)definition.SoundId:00}  {definition.SoundId}";
        label.tooltip = definition.name + "\n" + AssetDatabase.GetAssetPath(definition);
        label.AddToClassList("sound-editor-asset-row");
    }

    private void OnAssetSelectionChanged(IEnumerable<object> selected)
    {
        if (!refreshing && selected.FirstOrDefault() is SoundDefinition definition)
        {
            SelectDefinition(definition);
        }
    }

    private void OnSelectionChanged()
    {
        if (Selection.activeObject is SoundDefinition definition && definition != selectedDefinition)
        {
            SelectDefinition(definition);
        }
    }

    private void OnUndoRedo()
    {
        StopPreview();
        SelectDefinition(selectedDefinition);
    }

    private void OnProjectChanged()
    {
        waveformCache?.Clear();
        RefreshDefinitions();
        SelectDefinition(selectedDefinition);
    }

    private void OnPlayModeChanged(PlayModeStateChange state)
    {
        StopPreview();
        RefreshRange();
        OnPreviewStatusChanged("게임 재생 상태가 변경되어 미리듣기를 중지했습니다.");
    }

    private void OnWaveformChanged(AudioClip clip)
    {
        if (clip == selectedClip)
        {
            RefreshWaveform();
        }
    }

    private void OnPreviewStatusChanged(string message)
    {
        if (previewStatus != null)
        {
            previewStatus.text = message;
        }
    }

    private void UpdatePreviewDisplay()
    {
        if (waveform == null || preview == null)
        {
            return;
        }
        bool playing = preview.IsPlaying;
        stopButton.SetEnabled(playing);
        if (playing)
        {
            float position = preview.PositionSeconds;
            waveform.SetPosition(position);
            playheadLabel.text = $"재생 위치 {position:F3} s";
        }
        else
        {
            waveform.SetPosition(-1f);
            playheadLabel.text = "재생 위치 —";
        }
        RefreshDirtyIndicator();
    }

    private void RefreshDirtyIndicator()
    {
        bool dirty = selectedDefinition != null && EditorUtility.IsDirty(selectedDefinition);
        dirtyLabel.text = dirty ? "● 저장되지 않은 변경" : string.Empty;
        saveButton.SetEnabled(dirty);
    }

    private void OnWaveformRangeChanged(float start, float end)
    {
        if (selectedClip != null)
        {
            end = Mathf.Max(end, 1f / Mathf.Max(1, selectedClip.frequency));
        }
        SetSelectedRange(start, end, fadeInField.value, fadeOutField.value);
    }

    private void BeginRangeDrag()
    {
        Undo.IncrementCurrentGroup();
        dragUndoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Drag sound playback range");
    }

    private void EndRangeDrag()
    {
        if (dragUndoGroup >= 0)
        {
            Undo.CollapseUndoOperations(dragUndoGroup);
            dragUndoGroup = -1;
        }
    }

    private FloatField MakeTimeField(string label, string fieldName)
    {
        FloatField field = new FloatField(label) { name = fieldName, isDelayed = true };
        field.AddToClassList("sound-editor-range-field");
        field.RegisterValueChangedCallback(evt =>
        {
            if (!refreshing)
            {
                SetSelectedRange(startField.value, endField.value, fadeInField.value, fadeOutField.value);
            }
        });
        return field;
    }

    private static SerializedProperty FindClipSettings(SerializedProperty entries, AudioClip clip)
    {
        for (int index = 0; index < entries.arraySize; index++)
        {
            SerializedProperty entry = entries.GetArrayElementAtIndex(index);
            if (entry.FindPropertyRelative("clip").objectReferenceValue == clip)
            {
                return entry;
            }
        }
        return null;
    }

    private static float FiniteOrZero(float value)
    {
        return float.IsNaN(value) || float.IsInfinity(value) ? 0f : value;
    }

    private static VisualElement MakeRow()
    {
        VisualElement row = new VisualElement();
        row.AddToClassList("sound-editor-row");
        return row;
    }

    private static Button MakeButton(string text, Action action, bool primary = false)
    {
        Button button = new Button(action) { text = text };
        button.AddToClassList("sound-editor-button");
        if (primary)
        {
            button.AddToClassList("sound-editor-primary");
        }
        return button;
    }
}
