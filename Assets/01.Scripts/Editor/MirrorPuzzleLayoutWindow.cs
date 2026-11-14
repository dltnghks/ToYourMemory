using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

public sealed class MirrorPuzzleLayoutWindow : EditorWindow
{
    private const string StyleSheetPath = "Assets/01.Scripts/Editor/MirrorPuzzleLayoutWindow.uss";
    [SerializeField] private MirrorPuzzleLayoutSettings settings;
    [SerializeField] private float previewYaw;
    [SerializeField] private string savedSnapshot;
    [SerializeField] private bool show2D;
    [SerializeField] private bool externalChangeConflict;

    private readonly List<Action> refreshControls = new List<Action>();
    private MirrorPuzzlePreview preview;
    private Image previewImage;
    private Label dirtyLabel;
    private HelpBox status;
    private VisualElement controls;
    private Slider yawSlider;
    private Button saveButton;
    private bool refreshing;
    private bool renderPending;
    private bool renderFailed;
    private bool dragging;
    private int dragUndoGroup = -1;
    private double nextRenderTime;

    [MenuItem("ToYourMemory/Puzzle/Mirror Layout Editor", false, 310)]
    public static MirrorPuzzleLayoutWindow Open()
    {
        MirrorPuzzleLayoutWindow window = GetWindow<MirrorPuzzleLayoutWindow>();
        window.titleContent = new GUIContent("거울 배치 에디터");
        window.minSize = new Vector2(900f, 640f);
        window.Show();
        return window;
    }

    private void OnEnable()
    {
        Undo.undoRedoPerformed += OnUndoRedo;
        EditorApplication.update += UpdatePreview;
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
        AssemblyReloadEvents.beforeAssemblyReload += DisposePreview;
    }

    private void OnDisable()
    {
        Undo.undoRedoPerformed -= OnUndoRedo;
        EditorApplication.update -= UpdatePreview;
        EditorApplication.playModeStateChanged -= OnPlayModeChanged;
        AssemblyReloadEvents.beforeAssemblyReload -= DisposePreview;
        EndDrag();
        DisposePreview();
    }

    public void CreateGUI()
    {
        rootVisualElement.Clear();
        rootVisualElement.AddToClassList("mirror-layout-root");
        refreshControls.Clear();
        StyleSheet styleSheet = AssetDatabase.LoadAssetAtPath<StyleSheet>(StyleSheetPath);
        if (styleSheet != null)
        {
            rootVisualElement.styleSheets.Add(styleSheet);
        }

        VisualElement toolbar = new VisualElement();
        toolbar.AddToClassList("mirror-layout-toolbar");
        Label title = new Label("거울 배치 에디터");
        title.AddToClassList("mirror-layout-title");
        toolbar.Add(title);
        dirtyLabel = new Label();
        dirtyLabel.AddToClassList("mirror-layout-dirty");
        toolbar.Add(dirtyLabel);
        toolbar.Add(new Button(() => LoadPreview(true)) { text = "저장된 값 다시 불러오기" });
        toolbar.Add(new Button(Undo.PerformUndo) { text = "Undo" });
        toolbar.Add(new Button(Undo.PerformRedo) { text = "Redo" });
        saveButton = new Button(Save) { name = "saveLayout", text = "배치 저장" };
        saveButton.AddToClassList("mirror-layout-save");
        toolbar.Add(saveButton);
        rootVisualElement.Add(toolbar);

        TwoPaneSplitView split = new TwoPaneSplitView(0, 345f, TwoPaneSplitViewOrientation.Horizontal);
        split.AddToClassList("mirror-layout-split");
        ScrollView scroll = new ScrollView();
        scroll.AddToClassList("mirror-layout-controls");
        controls = scroll;
        split.Add(scroll);
        VisualElement display = new VisualElement();
        display.AddToClassList("mirror-layout-display");
        Label instruction = new Label("미리보기를 좌우로 드래그하면 게임과 같은 범위에서 거울이 회전합니다.");
        instruction.AddToClassList("mirror-layout-description");
        display.Add(instruction);
        ToolbarToggle view2D = new ToolbarToggle { text = "2D 배경 미리보기", value = show2D };
        view2D.RegisterValueChangedCallback(evt =>
        {
            EndDrag();
            show2D = evt.newValue;
            if (preview != null)
            {
                previewImage.image = show2D ? preview.Texture2D : preview.Texture;
                RequestRender();
            }
        });
        display.Add(view2D);
        previewImage = new Image { name = "mirrorPreview", scaleMode = ScaleMode.ScaleToFit };
        previewImage.AddToClassList("mirror-layout-preview");
        previewImage.RegisterCallback<PointerDownEvent>(OnPointerDown);
        previewImage.RegisterCallback<PointerMoveEvent>(OnPointerMove);
        previewImage.RegisterCallback<PointerUpEvent>(OnPointerUp);
        previewImage.RegisterCallback<PointerCaptureOutEvent>(evt => EndDrag());
        display.Add(previewImage);
        status = new HelpBox("", HelpBoxMessageType.Info);
        display.Add(status);
        split.Add(display);
        rootVisualElement.Add(split);

        LoadPreview(false);
        if (settings == null)
        {
            settings = new MirrorPuzzleLayoutSettings();
        }

        BuildControls(scroll);
        RefreshControls();
    }

    private void BuildControls(VisualElement parent)
    {
        AddHeading(parent, "반사 환경 · 먼저 Y와 Z를 조절");
        AddVector(parent, "방 전체 위치", () => settings.EnvironmentPosition, value => settings.EnvironmentPosition = value);
        AddNote(parent, "Y: 반사되는 방의 높이 / Z: 거울과 방 사이 거리 / X: 좌우 배치");

        AddHeading(parent, "카메라 구도");
        AddSlider(parent, "반사 FOV", 1f, 60f, () => settings.ReflectionFieldOfView, value => settings.ReflectionFieldOfView = value);
        AddNote(parent, "반사 FOV는 거울 속 풍경의 확대·축소를 조절합니다. 카메라는 거울 프레임에 자동 정렬됩니다.");

        AddHeading(parent, "숫자 187 · 반사 환경 안의 배치");
        AddVector(parent, "숫자 위치", () => settings.NumberPosition, value => settings.NumberPosition = value);
        AddVector(parent, "숫자 크기", () => settings.NumberScale, value => settings.NumberScale = value);

        AddHeading(parent, "유리 위 얼룩 표시");
        AddVector(parent, "얼룩 위치", () => settings.MarkingPosition, value => settings.MarkingPosition = value);
        AddVector(parent, "얼룩 크기", () => settings.MarkingScale, value => settings.MarkingScale = value);

        AddHeading(parent, "3D 선 표시");
        AddVector(parent, "선 위치", () => settings.LinePosition, value => settings.LinePosition = value);
        AddVector(parent, "선 회전", () => settings.LineRotation, value => settings.LineRotation = value);
        AddVector(parent, "선 크기", () => settings.LineScale, value => settings.LineScale = value);
        AddHeading(parent, "3D 점 표시");
        AddVector(parent, "점 위치", () => settings.DotPosition, value => settings.DotPosition = value);
        AddVector(parent, "점 회전", () => settings.DotRotation, value => settings.DotRotation = value);
        AddVector(parent, "점 크기", () => settings.DotScale, value => settings.DotScale = value);
        AddNote(parent, "2D 표시는 3D 선과 점에서 자동 계산되며, 회전하지 않은 초기 모습을 보여줍니다.");

        AddHeading(parent, "거울 회전");
        float minimum = preview != null ? preview.MinimumYaw : -45f;
        float maximum = preview != null ? preview.MaximumYaw : 45f;
        yawSlider = AddSlider(parent, "미리보기 각도", minimum, maximum, () => previewYaw, value => previewYaw = value);
        AddNote(parent, "미리보기 각도는 저장되지 않습니다. 정답 각도 판정도 추가하지 않습니다.");
        AddNote(parent, "저장 대상: MirrorPuzzlePopup + CH1MirrorEnvironment + 2D 배치\n저장 전 자동 백업 / 원본 CH01_Map은 수정하지 않습니다.");
    }

    private void AddVector(VisualElement parent, string label, Func<Vector3> read, Action<Vector3> write)
    {
        Vector3Field field = new Vector3Field(label);
        field.AddToClassList("mirror-layout-field");
        field.RegisterValueChangedCallback(evt =>
        {
            if (refreshing)
            {
                return;
            }

            Undo.RecordObject(this, "거울 배치 조절");
            write(evt.newValue);
            UpdateDirtyLabel();
            RequestRender();
        });
        refreshControls.Add(() => field.SetValueWithoutNotify(read()));
        parent.Add(field);
    }

    private Slider AddSlider(VisualElement parent, string label, float minimum, float maximum, Func<float> read, Action<float> write)
    {
        Slider field = new Slider(label, minimum, maximum) { showInputField = true };
        field.AddToClassList("mirror-layout-field");
        field.RegisterValueChangedCallback(evt =>
        {
            if (refreshing)
            {
                return;
            }

            Undo.RecordObject(this, "거울 배치 조절");
            write(Mathf.Clamp(evt.newValue, field.lowValue, field.highValue));
            field.SetValueWithoutNotify(read());
            UpdateDirtyLabel();
            RequestRender();
        });
        refreshControls.Add(() => field.SetValueWithoutNotify(read()));
        parent.Add(field);
        return field;
    }

    private static void AddHeading(VisualElement parent, string text)
    {
        Label label = new Label(text);
        label.AddToClassList("mirror-layout-heading");
        parent.Add(label);
    }

    private static void AddNote(VisualElement parent, string text)
    {
        Label label = new Label(text);
        label.AddToClassList("mirror-layout-description");
        parent.Add(label);
    }

    private void LoadPreview(bool discardChanges)
    {
        DisposePreview();
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            controls.SetEnabled(false);
            saveButton.SetEnabled(false);
            SetStatus("플레이를 정지하면 배치 미리보기를 사용할 수 있습니다.", HelpBoxMessageType.Info);
            return;
        }

        try
        {
            preview = new MirrorPuzzlePreview();
            MirrorPuzzleLayoutSettings current = preview.ReadSettings();
            if (discardChanges || settings == null || string.IsNullOrEmpty(savedSnapshot))
            {
                settings = current;
                previewYaw = 0f;
                savedSnapshot = JsonUtility.ToJson(settings);
                externalChangeConflict = false;
            }
            else
            {
                if (settings.MarkingSchemaVersion == 0)
                {
                    settings.CopyMarkingSettingsFrom(current);
                }

                settings.MarkingSchemaVersion = 2;
                MirrorPuzzleLayoutSettings saved = JsonUtility.FromJson<MirrorPuzzleLayoutSettings>(savedSnapshot);
                if (saved != null && saved.MarkingSchemaVersion == 0)
                {
                    saved.CopyMarkingSettingsFrom(current);
                }
                if (saved != null)
                {
                    saved.MarkingSchemaVersion = 2;
                    savedSnapshot = JsonUtility.ToJson(saved);
                }

                if (JsonUtility.ToJson(current) != savedSnapshot)
                {
                    if (externalChangeConflict || JsonUtility.ToJson(settings) != savedSnapshot)
                    {
                        externalChangeConflict = true;
                    }
                    else
                    {
                        settings = current;
                        previewYaw = 0f;
                        savedSnapshot = JsonUtility.ToJson(settings);
                    }
                }
            }

            controls.SetEnabled(true);
            saveButton.SetEnabled(!externalChangeConflict);
            previewImage.image = show2D ? preview.Texture2D : preview.Texture;
            if (yawSlider != null)
            {
                yawSlider.lowValue = preview.MinimumYaw;
                yawSlider.highValue = preview.MaximumYaw;
            }

            previewYaw = Mathf.Clamp(previewYaw, preview.MinimumYaw, preview.MaximumYaw);
            RefreshControls();
            if (externalChangeConflict)
            {
                SetStatus("외부에서 저장된 배치가 변경되어 현재 수정값과 충돌합니다. 값을 확인한 뒤 저장된 값 다시 불러오기를 눌러주세요.", HelpBoxMessageType.Warning);
            }
            else
            {
                SetStatus("값을 바꾸면 미리보기가 갱신됩니다. 저장 버튼으로 배치를 반영하세요.", HelpBoxMessageType.Info);
            }
            RequestRender();
        }
        catch (Exception error)
        {
            DisposePreview();
            controls.SetEnabled(false);
            saveButton.SetEnabled(false);
            SetStatus(error.Message, HelpBoxMessageType.Error);
            Debug.LogException(error);
        }
    }

    private void Save()
    {
        if (preview == null || externalChangeConflict)
        {
            return;
        }

        try
        {
            string backup = preview.Save(settings);
            savedSnapshot = JsonUtility.ToJson(settings);
            UpdateDirtyLabel();
            SetStatus("배치를 저장했습니다. 백업: " + backup, HelpBoxMessageType.Info);
            RequestRender();
        }
        catch (Exception error)
        {
            SetStatus(error.Message, HelpBoxMessageType.Error);
            Debug.LogException(error);
        }
    }

    private void RequestRender()
    {
        renderPending = true;
    }

    private void UpdatePreview()
    {
        if (!renderPending || preview == null || EditorApplication.timeSinceStartup < nextRenderTime)
        {
            return;
        }

        renderPending = false;
        nextRenderTime = EditorApplication.timeSinceStartup + 1.0 / 30.0;
        try
        {
            preview.Render(settings, previewYaw);
            previewImage.MarkDirtyRepaint();
            if (renderFailed)
            {
                if (externalChangeConflict)
                {
                    SetStatus("외부에서 저장된 배치가 변경되어 현재 수정값과 충돌합니다. 값을 확인한 뒤 저장된 값 다시 불러오기를 눌러주세요.", HelpBoxMessageType.Warning);
                }
                else
                {
                    SetStatus("미리보기가 갱신되었습니다.", HelpBoxMessageType.Info);
                }
                renderFailed = false;
            }
        }
        catch (Exception error)
        {
            renderFailed = true;
            SetStatus(error.Message, HelpBoxMessageType.Error);
        }
    }

    private void OnUndoRedo()
    {
        RefreshControls();
        RequestRender();
    }

    private void RefreshControls()
    {
        if (settings == null)
        {
            return;
        }

        refreshing = true;
        try
        {
            foreach (Action refresh in refreshControls)
            {
                refresh();
            }
        }
        finally
        {
            refreshing = false;
        }

        UpdateDirtyLabel();
    }

    private void UpdateDirtyLabel()
    {
        if (dirtyLabel != null)
        {
            dirtyLabel.text = settings != null && !string.IsNullOrEmpty(savedSnapshot) &&
                JsonUtility.ToJson(settings) != savedSnapshot ? "저장 전 변경사항" : "";
        }
    }

    private void OnPointerDown(PointerDownEvent evt)
    {
        if (evt.button != 0 || preview == null || show2D)
        {
            return;
        }

        Undo.IncrementCurrentGroup();
        dragUndoGroup = Undo.GetCurrentGroup();
        dragging = true;
        previewImage.CapturePointer(evt.pointerId);
        evt.StopPropagation();
    }

    private void OnPointerMove(PointerMoveEvent evt)
    {
        if (!dragging || preview == null)
        {
            return;
        }

        Undo.RecordObject(this, "거울 회전 미리보기");
        previewYaw = Mathf.Clamp(previewYaw + evt.deltaPosition.x * preview.DegreesPerDragPixel, preview.MinimumYaw, preview.MaximumYaw);
        yawSlider.SetValueWithoutNotify(previewYaw);
        RequestRender();
        evt.StopPropagation();
    }

    private void OnPointerUp(PointerUpEvent evt)
    {
        if (evt.button == 0 && dragging)
        {
            previewImage.ReleasePointer(evt.pointerId);
            EndDrag();
        }
    }

    private void EndDrag()
    {
        dragging = false;
        if (dragUndoGroup >= 0)
        {
            Undo.CollapseUndoOperations(dragUndoGroup);
            dragUndoGroup = -1;
        }
    }

    private void OnPlayModeChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.ExitingEditMode)
        {
            EndDrag();
            DisposePreview();
            controls?.SetEnabled(false);
            saveButton?.SetEnabled(false);
        }
        else if (state == PlayModeStateChange.EnteredEditMode && previewImage != null)
        {
            LoadPreview(false);
        }
    }

    private void DisposePreview()
    {
        if (previewImage != null)
        {
            previewImage.image = null;
        }

        preview?.Dispose();
        preview = null;
    }

    private void SetStatus(string text, HelpBoxMessageType type)
    {
        if (status != null)
        {
            status.text = text;
            status.messageType = type;
        }
    }
}
