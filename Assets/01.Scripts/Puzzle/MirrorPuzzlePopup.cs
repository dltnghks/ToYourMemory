using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class MirrorPuzzlePopup : PuzzlePopupBase, IBeginDragHandler, IDragHandler
{
    private const int MirrorLayer = 2;
    private const int StageLayer = 0;
    private static readonly Vector3 RuntimeStagePosition = new Vector3(10000f, -10000f, 10000f);

    [Header("Legacy UI")]
    [SerializeField] private MirrorStainTarget[] stains;

    [Header("Mirror Rotation")]
    [SerializeField] private float minimumYaw = -45f;
    [SerializeField] private float maximumYaw = 45f;
    [SerializeField] private float initialYaw = -35f;
    [SerializeField] private float targetYaw = 0f;
    [SerializeField] private float degreesPerDragPixel = 0.35f;

    [Header("3D Presentation")]
    [SerializeField] private GameObject stageRoot;
    [SerializeField] private RawImage stageView;
    [SerializeField] private Transform mirrorPivot;
    [SerializeField] private Camera stageCamera;
    [SerializeField] private Camera reflectionCamera;
    [SerializeField] private Renderer frameRenderer;
    [SerializeField] private Renderer mirrorRenderer;
    [SerializeField] private Material frameMaterial;
    [SerializeField] private Material mirrorMaterial;
    [SerializeField] private RenderTexture stageRenderTexture;
    [SerializeField] private RenderTexture reflectionRenderTexture;

    private float currentYaw;
    private bool isSolved;

    protected override void Awake()
    {
        base.Awake();
        HideLegacyStains();
        BuildStage();
        ResetRotation();
    }

    protected override void OnShow()
    {
        base.OnShow();
        SetStageActive(true);
        RenderStage();
    }

    protected override void OnHide()
    {
        SetStageActive(false);
        base.OnHide();
    }

    protected override void OnPuzzleInitialized(PuzzleController controller)
    {
        base.OnPuzzleInitialized(controller);

        bool isCompleted = controller != null &&
            (controller.State == PuzzleState.Completed || controller.State == PuzzleState.Rewarded);
        isSolved = isCompleted;
        SetYaw(isCompleted ? GetClampedTargetYaw() : initialYaw);
        RenderStage();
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

        SetYaw(currentYaw + eventData.delta.x * degreesPerDragPixel);
        RenderStage();
    }

    private void HideLegacyStains()
    {
        Transform stainGroup = FindChild("StainGroup");
        if (stainGroup != null)
        {
            stainGroup.gameObject.SetActive(false);
        }
    }

    private void BuildStage()
    {
        if (!HasStageReferences())
        {
            return;
        }

        stageRoot.transform.position = RuntimeStagePosition;

        ConfigureCamera(stageCamera, (1 << StageLayer) | (1 << MirrorLayer));
        ConfigureCamera(reflectionCamera, 1 << StageLayer);
    }

    private bool HasStageReferences()
    {
        if (stageRoot != null && stageView != null && mirrorPivot != null && stageCamera != null &&
            reflectionCamera != null && frameRenderer != null && mirrorRenderer != null &&
            frameMaterial != null && mirrorMaterial != null && stageRenderTexture != null &&
            reflectionRenderTexture != null)
        {
            return true;
        }

        Debug.LogError($"{nameof(MirrorPuzzlePopup)} requires its 3D stage references on the prefab.", this);
        return false;
    }

    private void ResetRotation()
    {
        isSolved = false;
        SetYaw(initialYaw);
        RenderStage();
    }

    private void SetYaw(float yaw)
    {
        currentYaw = Mathf.Clamp(yaw, minimumYaw, maximumYaw);
        if (mirrorPivot != null)
        {
            mirrorPivot.localRotation = Quaternion.Euler(0f, currentYaw, 0f);
        }
    }

    private float GetClampedTargetYaw()
    {
        return Mathf.Clamp(targetYaw, minimumYaw, maximumYaw);
    }

    private bool CanRotate()
    {
        return !isSolved && Controller != null && Controller.State == PuzzleState.InProgress;
    }

    private void RenderStage()
    {
        if (stageRoot == null || !stageRoot.activeInHierarchy || stageCamera == null || reflectionCamera == null)
        {
            return;
        }

        UpdateReflectionCameraPose();
        reflectionCamera.Render();
        stageCamera.Render();
    }

    private void UpdateReflectionCameraPose()
    {
        GetReflectionCameraPose(currentYaw, out Vector3 position, out Quaternion rotation);
        reflectionCamera.transform.SetPositionAndRotation(position, rotation);
    }

    private void GetReflectionCameraPose(float yaw, out Vector3 position, out Quaternion rotation)
    {
        if (stageCamera == null || mirrorPivot == null)
        {
            position = Vector3.zero;
            rotation = Quaternion.identity;
            return;
        }

        Vector3 mirrorNormal = Quaternion.Euler(0f, yaw, 0f) * Vector3.back;
        Vector3 cameraOffset = stageCamera.transform.position - mirrorPivot.position;
        position = mirrorPivot.position + Vector3.Reflect(cameraOffset, mirrorNormal);

        Vector3 forward = Vector3.Reflect(stageCamera.transform.forward, mirrorNormal);
        Vector3 up = Vector3.Reflect(stageCamera.transform.up, mirrorNormal);
        rotation = Quaternion.LookRotation(forward, up);
    }

    private void SetStageActive(bool active)
    {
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

    private Transform FindChild(string childName)
    {
        Transform[] children = GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < children.Length; i++)
        {
            if (children[i].name == childName)
            {
                return children[i];
            }
        }

        return null;
    }
}
