using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class MirrorPuzzlePopup : PuzzlePopupBase, IBeginDragHandler, IDragHandler
{
    private const int MirrorLayer = 2;
    private const int StageLayer = 0;
    private const string Ch1MirrorModelName = "CH01_PROP_Mirror_01_v01";
    private static readonly int StainOpacityId = Shader.PropertyToID("_StainOpacity");
    private static readonly Vector3 RuntimeStagePosition = new Vector3(10000f, -10000f, 10000f);
    public const string ReflectionMilestoneId = "mirror.reflection_viewed";

    [Header("Phase Presentation")]
    [SerializeField] private GameObject rotationRoot;

    [Header("Mirror Rotation")]
    [SerializeField] private float minimumYaw = -45f;
    [SerializeField] private float maximumYaw = 45f;
    [SerializeField] private float initialYaw = 0f;
    [SerializeField] private float degreesPerDragPixel = 0.35f;
    [SerializeField] private float reflectionCompletionYaw = 45f;
    [SerializeField, Min(0f)] private float reflectionCompletionTolerance = 2f;

    [Header("3D Presentation")]
    [SerializeField] private GameObject stageRoot;
    [SerializeField] private GameObject fixedStagePrefab;
    [SerializeField] private Transform fixedStageAnchor;
    [SerializeField] private RawImage stageView;
    [SerializeField] private Transform mirrorPivot;
    [SerializeField] private Camera stageCamera;
    [SerializeField] private Camera reflectionCamera;
    [SerializeField, Range(1f, 60f)] private float reflectionFieldOfView = 16f;
    [SerializeField] private Renderer frameRenderer;
    [SerializeField] private Renderer mirrorRenderer;
    [SerializeField] private Material frameMaterial;
    [SerializeField] private Material mirrorMaterial;
    [SerializeField] private RenderTexture stageRenderTexture;
    [SerializeField] private RenderTexture reflectionRenderTexture;

    private float currentYaw;
    private MirrorPhase phase;
    private bool isStageBuilt;
    private GameObject fixedStageInstance;
    private MaterialPropertyBlock mirrorProperties;

    public bool IsRotating => phase == MirrorPhase.Rotating;

    protected override void Awake()
    {
        base.Awake();
        SetYaw(initialYaw);
        phase = MirrorPhase.Rotating;
    }

    protected override void OnShow()
    {
        base.OnShow();
        RefreshPhasePresentation();
    }

    protected override void OnHide()
    {
        SetStageActive(false);
        base.OnHide();
    }

    private void OnDisable()
    {
        SetStageActive(false);
    }

    protected override void OnPuzzleInitialized(PuzzleController controller)
    {
        base.OnPuzzleInitialized(controller);

        bool isCompleted = controller != null &&
            controller.IsSolved;
        phase = isCompleted ? MirrorPhase.Completed : MirrorPhase.Rotating;
        SetYaw(isCompleted ? reflectionCompletionYaw : initialYaw);
        RefreshPhasePresentation();
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (!CanRotate())
        {
            return;
        }

        RenderStage();
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (!CanRotate() || eventData == null)
        {
            return;
        }

        float previousYaw = currentYaw;
        SetYaw(currentYaw + eventData.delta.x * degreesPerDragPixel);
        if (!Mathf.Approximately(currentYaw, previousYaw))
        {
            GameServices.FlowProgress?.MarkPuzzleMilestoneCompleted(Controller.PuzzleId, ReflectionMilestoneId);
        }

        RenderStage();
        if (Mathf.Abs(currentYaw - reflectionCompletionYaw) <= reflectionCompletionTolerance)
        {
            phase = MirrorPhase.Completed;
            CompletePuzzle();
        }
    }

    private void OnDestroy()
    {
        if (stageRoot != null)
        {
            Destroy(stageRoot);
        }
    }

    private void RefreshPhasePresentation()
    {
        bool showRotation = IsOpen;
        if (!showRotation || !BuildStage())
        {
            SetStageActive(false);
            return;
        }

        SetStageActive(true);
        RenderStage();
    }

    private bool BuildStage()
    {
        if (isStageBuilt)
        {
            return true;
        }

        if (!HasStageReferences())
        {
            return false;
        }

        stageRoot.transform.SetParent(null, false);
        stageRoot.transform.SetPositionAndRotation(RuntimeStagePosition, Quaternion.identity);
        stageRoot.transform.localScale = Vector3.one;
        BuildFixedStage();

        ConfigureCamera(stageCamera, 1 << MirrorLayer);
        ConfigureCamera(reflectionCamera, 1 << StageLayer);
        reflectionCamera.fieldOfView = reflectionFieldOfView;
        MakeMirrorClean();
        isStageBuilt = true;
        return true;
    }

    private void MakeMirrorClean()
    {
        // The 3D phase begins after cleaning; keep its shared material asset unchanged.
        mirrorProperties = new MaterialPropertyBlock();
        mirrorRenderer.GetPropertyBlock(mirrorProperties);
        mirrorProperties.SetFloat(StainOpacityId, 0f);
        mirrorRenderer.SetPropertyBlock(mirrorProperties);
    }

    private void BuildFixedStage()
    {
        if (fixedStageInstance != null)
        {
            return;
        }

        fixedStageInstance = Instantiate(fixedStagePrefab, fixedStageAnchor, false);
        fixedStageInstance.name = "CH1 Fixed Mirror Stage";
        SetStageLayer(fixedStageInstance.transform);
        HideSourceMirror(fixedStageInstance.transform);
    }

    private static void SetStageLayer(Transform root)
    {
        foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
        {
            child.gameObject.layer = StageLayer;
        }
    }

    private static void HideSourceMirror(Transform root)
    {
        foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
        {
            if (child.name == Ch1MirrorModelName)
            {
                child.gameObject.SetActive(false);
                return;
            }
        }
    }

    private bool HasStageReferences()
    {
        if (rotationRoot != null && stageRoot != null && fixedStagePrefab != null && fixedStageAnchor != null && stageView != null && mirrorPivot != null && stageCamera != null &&
            reflectionCamera != null && frameRenderer != null && mirrorRenderer != null &&
            frameMaterial != null && mirrorMaterial != null && stageRenderTexture != null &&
            reflectionRenderTexture != null)
        {
            return true;
        }

        Debug.LogError($"{nameof(MirrorPuzzlePopup)} requires its phase and 3D stage references on the prefab.", this);
        return false;
    }

    private void SetYaw(float yaw)
    {
        currentYaw = Mathf.Clamp(yaw, minimumYaw, maximumYaw);
        if (mirrorPivot != null)
        {
            mirrorPivot.localRotation = Quaternion.Euler(0f, currentYaw, 0f);
        }
    }

    private bool CanRotate()
    {
        return phase == MirrorPhase.Rotating && Controller != null && Controller.State == PuzzleState.InProgress;
    }

    private void RenderStage()
    {
        if (!isStageBuilt || stageRoot == null || !stageRoot.activeInHierarchy || stageCamera == null || reflectionCamera == null)
        {
            return;
        }

        UpdateReflectionCameraPose();
        reflectionCamera.Render();
        stageCamera.Render();
    }

    private void UpdateReflectionCameraPose()
    {
        GetReflectionCameraPose(out Vector3 position, out Quaternion rotation);
        reflectionCamera.transform.SetPositionAndRotation(position, rotation);
        // Clip geometry behind the mirror where the virtual camera is located.
        reflectionCamera.ResetProjectionMatrix();
        Vector3 normal = -mirrorPivot.forward;
        Vector3 planePoint = mirrorPivot.position + normal * 0.02f;
        Matrix4x4 view = reflectionCamera.worldToCameraMatrix;
        Vector3 cameraPoint = view.MultiplyPoint(planePoint);
        Vector3 cameraNormal = view.MultiplyVector(normal).normalized;
        Vector4 clipPlane = new Vector4(cameraNormal.x, cameraNormal.y, cameraNormal.z,
            -Vector3.Dot(cameraPoint, cameraNormal));
        reflectionCamera.projectionMatrix = reflectionCamera.CalculateObliqueMatrix(clipPlane);
    }

    private void GetReflectionCameraPose(out Vector3 position, out Quaternion rotation)
    {
        if (stageCamera == null || mirrorPivot == null)
        {
            position = Vector3.zero;
            rotation = Quaternion.identity;
            return;
        }

        Vector3 mirrorNormal = -mirrorPivot.forward;
        Vector3 cameraOffset = stageCamera.transform.position - mirrorPivot.position;
        position = mirrorPivot.position + Vector3.Reflect(cameraOffset, mirrorNormal);

        Vector3 forward = Vector3.Reflect(stageCamera.transform.forward, mirrorNormal);
        Vector3 up = Vector3.Reflect(stageCamera.transform.up, mirrorNormal);
        rotation = Quaternion.LookRotation(forward, up);
    }

    private void SetStageActive(bool active)
    {
        if (rotationRoot != null)
        {
            rotationRoot.SetActive(active);
        }

        if (stageRoot != null)
        {
            stageRoot.SetActive(active);
        }

        if (stageView != null)
        {
            stageView.gameObject.SetActive(active);
        }
    }

    private static void ConfigureCamera(Camera camera, int cullingMask)
    {
        camera.enabled = false;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.04f, 0.06f, 0.1f, 1f);
        camera.cullingMask = cullingMask;
        camera.fieldOfView = 32f;
        camera.nearClipPlane = 0.1f;
        camera.farClipPlane = 30f;
    }

    private enum MirrorPhase
    {
        Rotating,
        Completed
    }
}
