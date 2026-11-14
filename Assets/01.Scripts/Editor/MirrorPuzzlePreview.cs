using System;
using System.IO;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;

public sealed class MirrorPuzzlePreview : IDisposable
{
    public const string PopupPath = "Assets/04.Prefabs/UI/Popup/Puzzle/MirrorPuzzlePopup.prefab";
    public const string Layout2DPath = "Assets/06.UI/Puzzle/Chapter1/EP3.001/MirrorMarkingLayout2D.asset";
    private const string BackgroundPath = "Assets/06.UI/Puzzle/Chapter1/EP3.001/CH01_BG_Mirror_01.png";
    private const string NumberPath = "CH1MapVisuals/Props/Room_01_0528/number_187";
    private static readonly Vector3 PreviewPosition = new Vector3(10000f, -10000f, 10000f);

    private GameObject popupContents;
    private GameObject environmentInstance;
    private Transform environmentAnchor;
    private Transform mirrorPivot;
    private Transform markings;
    private Transform number;
    private Transform line;
    private Transform dot;
    private Renderer frame;
    private MirrorMarkingLayout2D layout2D;
    private MirrorMarkingLayout2D previewLayout2D;
    private Texture2D background;
    private Material markingMaterial;
    private RenderTexture outputTexture2D;
    private string layout2DHash;
    private Camera viewer;
    private Camera reflection;
    private RenderTexture outputTexture;
    private RenderTexture reflectionTexture;
    private string popupHash;
    private string environmentHash;

    public RenderTexture Texture => outputTexture;
    public RenderTexture Texture2D => outputTexture2D;
    public string EnvironmentPath { get; private set; }
    public float MinimumYaw { get; private set; }
    public float MaximumYaw { get; private set; }
    public float DegreesPerDragPixel { get; private set; }

    public MirrorPuzzlePreview()
    {
        try
        {
            Build();
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    private void Build()
    {
        RequireEditMode();
        popupHash = GetHash(PopupPath);
        popupContents = PrefabUtility.LoadPrefabContents(PopupPath);
        MirrorPuzzlePopup popup = popupContents.GetComponent<MirrorPuzzlePopup>();
        SerializedObject data = new SerializedObject(popup);
        GameObject stage = Reference<GameObject>(data, "stageRoot");
        GameObject environmentPrefab = Reference<GameObject>(data, "fixedStagePrefab");
        environmentAnchor = Reference<Transform>(data, "fixedStageAnchor");
        mirrorPivot = Reference<Transform>(data, "mirrorPivot");
        viewer = Reference<Camera>(data, "stageCamera");
        frame = Reference<Renderer>(data, "frameRenderer");
        reflection = Reference<Camera>(data, "reflectionCamera");
        markings = RequireChild(mirrorPivot, "StainOverlay");
        line = RequireChild(markings, "Line");
        dot = RequireChild(markings, "Dot");
        layout2D = AssetDatabase.LoadAssetAtPath<MirrorMarkingLayout2D>(Layout2DPath);
        background = AssetDatabase.LoadAssetAtPath<Texture2D>(BackgroundPath);
        Shader shader = Shader.Find("UI/MirrorMarkingBackground");
        if (layout2D == null || background == null || shader == null)
        {
            throw new InvalidOperationException("2D 거울 표시의 배치 에셋, 배경 또는 셰이더를 찾을 수 없습니다.");
        }
        layout2DHash = GetHash(Layout2DPath);
        previewLayout2D = UnityEngine.Object.Instantiate(layout2D);
        previewLayout2D.hideFlags = HideFlags.HideAndDontSave;
        markingMaterial = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        outputTexture2D = new RenderTexture(1050, 730, 0) { name = "Mirror 2D Layout Preview", hideFlags = HideFlags.HideAndDontSave };
        outputTexture2D.Create();
        MinimumYaw = data.FindProperty("minimumYaw").floatValue;
        MaximumYaw = data.FindProperty("maximumYaw").floatValue;
        DegreesPerDragPixel = data.FindProperty("degreesPerDragPixel").floatValue;
        EnvironmentPath = AssetDatabase.GetAssetPath(environmentPrefab);
        environmentHash = GetHash(EnvironmentPath);
        environmentInstance = (GameObject)PrefabUtility.InstantiatePrefab(environmentPrefab, environmentAnchor);
        number = RequireChild(environmentInstance.transform, NumberPath);

        // The isolated preview scene and its textures are owned only by this window.
        stage.transform.SetParent(null, false);
        stage.transform.SetPositionAndRotation(PreviewPosition, Quaternion.identity);
        stage.transform.localScale = Vector3.one;
        stage.SetActive(true);
        foreach (Transform child in environmentInstance.GetComponentsInChildren<Transform>(true))
        {
            child.gameObject.layer = 0;
        }

        outputTexture = MakeTexture(Reference<RenderTexture>(data, "stageRenderTexture"), "Mirror Layout Preview");
        reflectionTexture = MakeTexture(Reference<RenderTexture>(data, "reflectionRenderTexture"), "Mirror Layout Reflection");
        ConfigureCamera(viewer, outputTexture, 1 << 2);
        ConfigureCamera(reflection, reflectionTexture, 1);
        Renderer glass = Reference<Renderer>(data, "mirrorRenderer");
        MaterialPropertyBlock properties = new MaterialPropertyBlock();
        glass.GetPropertyBlock(properties);
        properties.SetTexture("_BaseMap", reflectionTexture);
        properties.SetFloat("_StainOpacity", 0f);
        glass.SetPropertyBlock(properties);
    }

    public MirrorPuzzleLayoutSettings ReadSettings()
    {
        SerializedObject data = new SerializedObject(popupContents.GetComponent<MirrorPuzzlePopup>());
        return new MirrorPuzzleLayoutSettings
        {
            EnvironmentPosition = environmentAnchor.localPosition,
            NumberPosition = number.localPosition,
            NumberScale = number.localScale,
            MarkingPosition = markings.localPosition,
            MarkingScale = markings.localScale,
            MarkingSchemaVersion = 2,
            LinePosition = line.localPosition,
            LineRotation = line.localEulerAngles,
            LineScale = line.localScale,
            DotPosition = dot.localPosition,
            DotRotation = dot.localEulerAngles,
            DotScale = dot.localScale,
            ReflectionFieldOfView = data.FindProperty("reflectionFieldOfView").floatValue
        };
    }

    public void Render(MirrorPuzzleLayoutSettings settings, float yaw)
    {
        settings.Validate();
        environmentAnchor.localPosition = settings.EnvironmentPosition;
        reflection.fieldOfView = settings.ReflectionFieldOfView;
        number.localPosition = settings.NumberPosition;
        number.localScale = settings.NumberScale;
        markings.localPosition = settings.MarkingPosition;
        markings.localScale = settings.MarkingScale;
        ApplyTransform(line, settings.LinePosition, settings.LineRotation, settings.LineScale);
        ApplyTransform(dot, settings.DotPosition, settings.DotRotation, settings.DotScale);
        mirrorPivot.localRotation = Quaternion.identity;
        AlignAndProject(viewer, frame, line, dot, previewLayout2D);
        previewLayout2D.ApplyTo(markingMaterial);
        Graphics.Blit(background, outputTexture2D, markingMaterial);
        mirrorPivot.localRotation = Quaternion.Euler(0f, Mathf.Clamp(yaw, MinimumYaw, MaximumYaw), 0f);
        MirrorReflectionCamera.MatchAtmosphere(reflection, Camera.main);
        MirrorReflectionCamera.UpdatePose(viewer, reflection, mirrorPivot);
        reflection.Render();
        viewer.Render();
    }

    public string Save(MirrorPuzzleLayoutSettings settings)
    {
        RequireEditMode();
        settings.Validate();
        if (GetHash(PopupPath) != popupHash || GetHash(EnvironmentPath) != environmentHash || GetHash(Layout2DPath) != layout2DHash)
        {
            throw new InvalidOperationException("프리팹이 창 밖에서 변경되었습니다. 저장된 값 다시 불러오기를 눌러주세요.");
        }

        if (EditorUtility.IsDirty(layout2D))
        {
            throw new InvalidOperationException("2D 배치 에셋에 저장되지 않은 외부 변경이 있습니다. 해당 변경을 저장한 후 다시 불러오세요.");
        }

        string backup = BackupAssets();
        GameObject popup = null;
        GameObject environment = null;
        bool savingStarted = false;
        try
        {
            popup = PrefabUtility.LoadPrefabContents(PopupPath);
            environment = PrefabUtility.LoadPrefabContents(EnvironmentPath);
            SerializedObject data = new SerializedObject(popup.GetComponent<MirrorPuzzlePopup>());
            Transform anchor = Reference<Transform>(data, "fixedStageAnchor");
            Transform pivot = Reference<Transform>(data, "mirrorPivot");
            Camera camera = Reference<Camera>(data, "stageCamera");
            Transform markingTarget = RequireChild(pivot, "StainOverlay");
            Transform numberTarget = RequireChild(environment.transform, NumberPath);

            anchor.localPosition = settings.EnvironmentPosition;
            markingTarget.localPosition = settings.MarkingPosition;
            markingTarget.localScale = settings.MarkingScale;
            Transform lineTarget = RequireChild(markingTarget, "Line");
            Transform dotTarget = RequireChild(markingTarget, "Dot");
            ApplyTransform(lineTarget, settings.LinePosition, settings.LineRotation, settings.LineScale);
            ApplyTransform(dotTarget, settings.DotPosition, settings.DotRotation, settings.DotScale);
            pivot.localRotation = Quaternion.identity;
            AlignAndProject(camera, Reference<Renderer>(data, "frameRenderer"), lineTarget, dotTarget, previewLayout2D);
            data.FindProperty("reflectionFieldOfView").floatValue = settings.ReflectionFieldOfView;
            data.FindProperty("initialYaw").floatValue = 0f;
            data.ApplyModifiedPropertiesWithoutUndo();
            numberTarget.localPosition = settings.NumberPosition;
            numberTarget.localScale = settings.NumberScale;
            PrefabUtility.RecordPrefabInstancePropertyModifications(numberTarget);
            Transform marker = environment.transform.Find("RearWallTarget");
            if (marker != null)
            {
                marker.localPosition = environment.transform.InverseTransformPoint(numberTarget.GetComponent<Renderer>().bounds.center);
            }

            savingStarted = true;
            SavePrefab(environment, EnvironmentPath);
            SavePrefab(popup, PopupPath);
            layout2D.SetLineProjection(previewLayout2D.LineMappingX, previewLayout2D.LineMappingY, previewLayout2D.LineVisible);
            layout2D.SetDotProjection(previewLayout2D.DotMappingX, previewLayout2D.DotMappingY, previewLayout2D.DotVisible);
            EditorUtility.SetDirty(layout2D);
            AssetDatabase.SaveAssetIfDirty(layout2D);
            popupHash = GetHash(PopupPath);
            environmentHash = GetHash(EnvironmentPath);
            layout2DHash = GetHash(Layout2DPath);
            return backup;
        }
        catch
        {
            if (savingStarted)
            {
                EditorUtility.ClearDirty(layout2D);
                foreach (string path in new[] { PopupPath, EnvironmentPath, Layout2DPath })
                {
                    File.Copy(Path.Combine(backup, Path.GetFileName(path)), AbsolutePath(path), true);
                    AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                }
            }

            throw;
        }
        finally
        {
            if (popup != null)
            {
                PrefabUtility.UnloadPrefabContents(popup);
            }

            if (environment != null)
            {
                PrefabUtility.UnloadPrefabContents(environment);
            }
        }
    }

    public void Dispose()
    {
        if (popupContents != null)
        {
            PrefabUtility.UnloadPrefabContents(popupContents);
            popupContents = null;
        }

        DestroyTexture(outputTexture);
        DestroyTexture(reflectionTexture);
        DestroyTexture(outputTexture2D);
        if (markingMaterial != null)
        {
            UnityEngine.Object.DestroyImmediate(markingMaterial);
        }
        if (previewLayout2D != null)
        {
            UnityEngine.Object.DestroyImmediate(previewLayout2D);
        }
        outputTexture = null;
        reflectionTexture = null;
    }

    private static void ApplyTransform(Transform target, Vector3 position, Vector3 rotation, Vector3 scale)
    {
        target.SetLocalPositionAndRotation(position, Quaternion.Euler(rotation));
        target.localScale = scale;
    }

    private static void AlignAndProject(Camera camera, Renderer frameRenderer, Transform lineTransform, Transform dotTransform, MirrorMarkingLayout2D target)
    {
        if (!MirrorArtworkProjection.AlignCamera(camera, frameRenderer) ||
            !MirrorArtworkProjection.Project(frameRenderer, lineTransform, dotTransform, target))
        {
            throw new InvalidOperationException("거울 프레임에 카메라 또는 표시를 정렬할 수 없습니다.");
        }
    }

    private void ConfigureCamera(Camera camera, RenderTexture texture, int mask)
    {
        camera.gameObject.SetActive(true);
        camera.enabled = false;
        camera.scene = popupContents.scene;
        camera.targetTexture = texture;
        camera.cullingMask = mask;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.04f, 0.06f, 0.1f, 1f);
        camera.nearClipPlane = 0.1f;
        camera.farClipPlane = 30f;
    }

    private string BackupAssets()
    {
        string directory = Path.Combine(Path.GetTempPath(), "ToYourMemory", "MirrorLayoutBackups", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        foreach (string path in new[] { PopupPath, EnvironmentPath, Layout2DPath })
        {
            File.Copy(AbsolutePath(path), Path.Combine(directory, Path.GetFileName(path)));
            File.Copy(AbsolutePath(path + ".meta"), Path.Combine(directory, Path.GetFileName(path) + ".meta"));
        }

        return directory;
    }

    private static T Reference<T>(SerializedObject data, string name) where T : UnityEngine.Object
    {
        SerializedProperty property = data.FindProperty(name);
        T target = property != null ? property.objectReferenceValue as T : null;
        if (target == null)
        {
            throw new InvalidOperationException("거울 팝업의 필수 참조가 없습니다: " + name);
        }

        return target;
    }

    private static Transform RequireChild(Transform parent, string path)
    {
        Transform target = parent.Find(path);
        if (target == null)
        {
            throw new InvalidOperationException("거울 배치 대상을 찾을 수 없습니다: " + path);
        }

        return target;
    }

    private static RenderTexture MakeTexture(RenderTexture source, string name)
    {
        RenderTexture texture = new RenderTexture(source.descriptor)
        {
            name = name,
            hideFlags = HideFlags.HideAndDontSave
        };
        texture.Create();
        return texture;
    }

    private static void DestroyTexture(RenderTexture texture)
    {
        if (texture != null)
        {
            texture.Release();
            UnityEngine.Object.DestroyImmediate(texture);
        }
    }

    private static void SavePrefab(GameObject root, string path)
    {
        PrefabUtility.SaveAsPrefabAsset(root, path, out bool saved);
        if (!saved)
        {
            throw new IOException("거울 프리팹을 저장하지 못했습니다: " + path);
        }
    }

    private static string AbsolutePath(string path)
    {
        return Path.GetFullPath(Path.Combine(Application.dataPath, "..", path));
    }

    private static string GetHash(string path)
    {
        using (SHA256 hash = SHA256.Create())
        using (FileStream file = File.OpenRead(AbsolutePath(path)))
        {
            return BitConverter.ToString(hash.ComputeHash(file));
        }
    }

    private static void RequireEditMode()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            throw new InvalidOperationException("거울 배치 에디터는 플레이를 정지한 상태에서 사용해주세요.");
        }
    }
}
