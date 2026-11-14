using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class MirrorPuzzlePopup : PuzzlePopupBase, IBeginDragHandler, IDragHandler
{
    private const int MirrorLayer = 2;
    private const int StageLayer = 0;
    private static readonly int StainOpacityId = Shader.PropertyToID("_StainOpacity");
    private static readonly Vector3 RuntimeStagePosition = new Vector3(10000f, -10000f, 10000f);
    public const string ReflectionMilestoneId = "mirror.reflection_viewed";

    [Header("Phase Presentation")]
    [SerializeField] private GameObject rotationRoot;
    [SerializeField] private UnityEngine.UI.Image cleaningTransitionOverlay;
    [SerializeField, Min(0f)] private float revealDuration = 0.65f;

    [Header("Mirror Rotation")]
    [SerializeField] private float minimumYaw = -45f;
    [SerializeField] private float maximumYaw = 45f;
    [SerializeField, HideInInspector] private float initialYaw = 0f;
    [SerializeField] private float degreesPerDragPixel = 0.35f;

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
    private bool isStageBuilt;
    private GameObject fixedStageInstance;
    private MaterialPropertyBlock mirrorProperties;
    private Coroutine revealRoutine;

    public bool IsRotating => CanRotate();

    protected override void Awake()
    {
        base.Awake();
        initialYaw = 0f;
        SetYaw(initialYaw);
    }

    protected override void OnShow()
    {
        base.OnShow();
        RefreshPhasePresentation();
        BeginReveal();
    }

    protected override void OnHide()
    {
        StopReveal();
        SetStageActive(false);
        base.OnHide();
    }

    private void OnDisable()
    {
        StopReveal();
        SetStageActive(false);
    }

    protected override void OnPuzzleInitialized(PuzzleController controller)
    {
        base.OnPuzzleInitialized(controller);

        initialYaw = 0f;
        SetYaw(initialYaw);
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

        SetYaw(0f);
        MirrorArtworkProjection.AlignCamera(stageCamera, frameRenderer);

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

    public bool ProjectMarkingsTo(MirrorMarkingLayout2D target)
    {
        if (mirrorPivot == null)
        {
            return false;
        }
        return MirrorArtworkProjection.Project(frameRenderer, mirrorPivot.Find("StainOverlay/Line"),
            mirrorPivot.Find("StainOverlay/Dot"), target);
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
    }

    private static void SetStageLayer(Transform root)
    {
        foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
        {
            child.gameObject.layer = StageLayer;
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
        return IsOpen && revealRoutine == null && Controller != null && Controller.IsPuzzleOpen;
    }

    private void BeginReveal()
    {
        StopReveal();
        if (cleaningTransitionOverlay == null || !Application.isPlaying || revealDuration <= 0f)
        {
            return;
        }
        cleaningTransitionOverlay.color = Color.white;
        cleaningTransitionOverlay.gameObject.SetActive(true);
        revealRoutine = StartCoroutine(RevealStage());
    }

    private IEnumerator RevealStage()
    {
        float elapsed = 0f;
        while (elapsed < revealDuration)
        {
            float progress = Mathf.SmoothStep(0f, 1f, elapsed / revealDuration);
            cleaningTransitionOverlay.color = new Color(1f, 1f, 1f, 1f - progress);
            RenderStage();
            yield return null;
            elapsed += Time.unscaledDeltaTime;
        }
        RenderStage();
        cleaningTransitionOverlay.gameObject.SetActive(false);
        revealRoutine = null;
    }

    private void StopReveal()
    {
        if (revealRoutine != null)
        {
            StopCoroutine(revealRoutine);
            revealRoutine = null;
        }
        if (cleaningTransitionOverlay != null)
        {
            cleaningTransitionOverlay.gameObject.SetActive(false);
        }
    }

    private void RenderStage()
    {
        if (!isStageBuilt || stageRoot == null || !stageRoot.activeInHierarchy || stageCamera == null || reflectionCamera == null)
        {
            return;
        }

        MirrorReflectionCamera.MatchAtmosphere(reflectionCamera, Camera.main);
        MirrorReflectionCamera.UpdatePose(stageCamera, reflectionCamera, mirrorPivot);
        reflectionCamera.Render();
        stageCamera.Render();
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
        camera.nearClipPlane = 0.1f;
        camera.farClipPlane = 30f;
    }
}
