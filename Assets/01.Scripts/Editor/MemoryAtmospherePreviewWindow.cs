using System;
using System.IO;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

public sealed class MemoryAtmospherePreviewWindow : EditorWindow
{
    public const string ShaderPath = "Assets/02.Art/Common/Shaders/MemoryAtmosphere.shader";
    public const string MaterialPath = "Assets/02.Art/Common/Materials/MemoryAtmosphereExample.mat";
    private const string ExampleImagePath = "Artifacts/Diagnostics/curtain-moonlight-2026-10-24/open.png";

    [SerializeField] private float strength = 0.85f;
    [SerializeField] private float warmth = 0.75f;
    [SerializeField] private float glow = 0.45f;
    [SerializeField] private float split = 0.5f;
    [SerializeField] private bool compare = true;

    private Texture source;
    private Texture ownedSource;
    private Material material;
    private RenderTexture preview;
    private Image previewImage;
    private Label status;
    private ObjectField sourceField;

    [MenuItem("ToYourMemory/Look Dev/Memory Atmosphere Example", false, 220)]
    public static MemoryAtmospherePreviewWindow Open()
    {
        MemoryAtmospherePreviewWindow window = GetWindow<MemoryAtmospherePreviewWindow>();
        window.titleContent = new GUIContent("Memory Atmosphere");
        window.minSize = new Vector2(740f, 610f);
        window.Show();
        return window;
    }

    public void CreateGUI()
    {
        VisualElement root = rootVisualElement;
        root.Clear();
        root.style.paddingLeft = root.style.paddingRight = 12f;
        root.style.paddingTop = root.style.paddingBottom = 12f;
        Label title = new Label("따뜻한 추억 · 셰이더 예시");
        title.style.fontSize = 20f;
        title.style.unityFontStyleAndWeight = FontStyle.Bold;
        root.Add(title);
        root.Add(new Label("왼쪽은 원본, 오른쪽은 추억 효과입니다. 비교를 끄면 전체 화면에 표시합니다."));

        VisualElement toolbar = new VisualElement();
        toolbar.style.flexDirection = FlexDirection.Row;
        toolbar.style.marginTop = toolbar.style.marginBottom = 8f;
        toolbar.Add(new Button(LoadExample) { text = "다락방 예시" });
        toolbar.Add(new Button(() => CaptureCamera(Camera.main)) { text = "게임 카메라 캡처" });
        toolbar.Add(new Button(() => CaptureCamera(SceneView.lastActiveSceneView != null ? SceneView.lastActiveSceneView.camera : null))
            { text = "씬 뷰 캡처" });
        toolbar.Add(new Button(SaveImage) { text = "PNG 저장" });
        root.Add(toolbar);

        sourceField = new ObjectField("비교할 이미지") { objectType = typeof(Texture), allowSceneObjects = false };
        sourceField.RegisterValueChangedCallback(change => SetSource(change.newValue as Texture));
        root.Add(sourceField);
        previewImage = new Image { scaleMode = ScaleMode.ScaleToFit };
        previewImage.style.flexGrow = 1f;
        previewImage.style.minHeight = 260f;
        previewImage.style.marginTop = previewImage.style.marginBottom = 8f;
        previewImage.style.backgroundColor = new Color(0.08f, 0.09f, 0.11f);
        root.Add(previewImage);

        AddSlider(root, "효과 강도", strength, value => strength = value);
        AddSlider(root, "따뜻함", warmth, value => warmth = value);
        AddSlider(root, "빛 번짐", glow, value => glow = value);
        Toggle compareToggle = new Toggle("원본과 좌우 비교") { value = compare };
        compareToggle.RegisterValueChangedCallback(change => { compare = change.newValue; RefreshPreview(); });
        root.Add(compareToggle);
        AddSlider(root, "비교 위치", split, value => split = value);
        status = new Label("캡처하거나 이미지를 선택해 주세요.");
        status.style.whiteSpace = WhiteSpace.Normal;
        root.Add(status);
        root.Add(new Label("씬과 재질에 저장되지 않는 미리보기입니다."));
        if (source != null)
        {
            SetSource(source);
        }
        else
        {
            LoadExample();
        }
    }

    public void SetSource(Texture texture)
    {
        if (ownedSource != null && ownedSource != texture)
        {
            DestroyImmediate(ownedSource);
            ownedSource = null;
        }
        source = texture;
        sourceField?.SetValueWithoutNotify(texture);
        RefreshPreview();
    }

    public void ExportPreview(string path)
    {
        if (preview == null)
        {
            throw new InvalidOperationException("먼저 비교할 이미지를 선택해 주세요.");
        }
        RenderTexture previous = RenderTexture.active;
        Texture2D image = new Texture2D(preview.width, preview.height, TextureFormat.RGBA32, false);
        try
        {
            RenderTexture.active = preview;
            image.ReadPixels(new Rect(0f, 0f, preview.width, preview.height), 0, 0);
            image.Apply();
            File.WriteAllBytes(path, image.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = previous;
            DestroyImmediate(image);
        }
    }

    private void AddSlider(VisualElement root, string label, float initialValue, Action<float> setter)
    {
        Slider slider = new Slider(label, 0f, 1f) { value = initialValue, showInputField = true };
        slider.RegisterValueChangedCallback(change => { setter(change.newValue); RefreshPreview(); });
        root.Add(slider);
    }

    private void LoadExample()
    {
        if (!File.Exists(ExampleImagePath))
        {
            SetStatus("다락방 예시 이미지가 없습니다. 게임 카메라나 씬 뷰를 캡처해 주세요.");
            return;
        }
        Texture2D image = new Texture2D(2, 2, TextureFormat.RGBA32, false)
            { name = "Attic Atmosphere Reference", hideFlags = HideFlags.HideAndDontSave };
        if (!image.LoadImage(File.ReadAllBytes(ExampleImagePath)))
        {
            DestroyImmediate(image);
            SetStatus("예시 이미지를 읽을 수 없습니다.");
            return;
        }
        SetSource(image);
        ownedSource = image;
    }

    public void CaptureCamera(Camera camera)
    {
        if (camera == null)
        {
            SetStatus("캡처할 카메라가 없습니다. 씬 뷰를 열거나 이미지를 선택해 주세요.");
            return;
        }
        RenderTexture captured = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
            { name = "Atmosphere Camera Capture", hideFlags = HideFlags.HideAndDontSave };
        UniversalRenderPipeline.SingleCameraRequest request = new UniversalRenderPipeline.SingleCameraRequest { destination = captured };
        RenderTexture previous = RenderTexture.active;
        bool previousSrgb = GL.sRGBWrite;
        try
        {
            if (!RenderPipeline.SupportsRenderRequest(camera, request))
            {
                SetStatus("현재 렌더 파이프라인에서 카메라 캡처를 지원하지 않습니다.");
                return;
            }
            captured.Create();
            RenderPipeline.SubmitRenderRequest(camera, request);
            SetSource(captured);
            ownedSource = captured;
            captured = null;
        }
        catch (Exception exception)
        {
            SetStatus("캡처하지 못했습니다: " + exception.Message);
        }
        finally
        {
            GL.sRGBWrite = previousSrgb;
            RenderTexture.active = previous;
            if (captured != null)
            {
                captured.Release();
                DestroyImmediate(captured);
            }
        }
    }

    private void RefreshPreview()
    {
        if (source == null)
        {
            if (previewImage != null) { previewImage.image = null; }
            ReleasePreview();
            SetStatus("비교할 이미지를 선택해 주세요.");
            return;
        }
        if (material == null)
        {
            Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
            if (shader == null || !shader.isSupported)
            {
                SetStatus("예시 셰이더를 사용할 수 없습니다. URP와 Console을 확인해 주세요.");
                return;
            }
            Material example = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            material = example != null ? new Material(example) : new Material(shader);
            material.hideFlags = HideFlags.HideAndDontSave;
        }
        if (preview == null || preview.width != source.width || preview.height != source.height)
        {
            ReleasePreview();
            preview = new RenderTexture(source.width, source.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
                { name = "Memory Atmosphere Preview", hideFlags = HideFlags.HideAndDontSave };
            preview.Create();
        }
        material.SetFloat("_Strength", strength);
        material.SetFloat("_Warmth", warmth);
        material.SetFloat("_Glow", glow);
        material.SetFloat("_Compare", compare ? 1f : 0f);
        material.SetFloat("_Split", split);
        RenderTexture previous = RenderTexture.active;
        bool previousSrgb = GL.sRGBWrite;
        try
        {
            GL.sRGBWrite = QualitySettings.activeColorSpace == ColorSpace.Linear;
            Graphics.Blit(source, preview, material, 0);
        }
        finally
        {
            GL.sRGBWrite = previousSrgb;
            RenderTexture.active = previous;
        }
        if (previewImage != null) { previewImage.image = preview; }
        SetStatus($"{source.width} × {source.height} · 강도 {strength:P0} · 따뜻함 {warmth:P0}");
    }

    private void SaveImage()
    {
        if (preview == null) { return; }
        string path = EditorUtility.SaveFilePanel("분위기 예시 저장", "", "MemoryAtmosphere", "png");
        if (!string.IsNullOrEmpty(path)) { ExportPreview(path); }
    }

    private void SetStatus(string text)
    {
        if (status != null) { status.text = text; }
    }

    private void ReleasePreview()
    {
        if (preview != null)
        {
            preview.Release();
            DestroyImmediate(preview);
            preview = null;
        }
    }

    private void OnDisable()
    {
        ReleasePreview();
        if (material != null) { DestroyImmediate(material); }
        if (ownedSource != null) { DestroyImmediate(ownedSource); }
        material = null;
        ownedSource = null;
        source = null;
    }
}
