using StarterAssets;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;

[DefaultExecutionOrder(100)]
public sealed class QuarterViewCameraController : MonoBehaviour
{
    [Header("Quarter View")]
    [SerializeField] private Transform cameraTransform;
    [SerializeField] private CinemachineThirdPersonFollow thirdPersonFollow;
    [SerializeField] private Transform target;
    [SerializeField] private Transform targetRoot;
    [SerializeField] private float pitch = 45f;
    [SerializeField] private float yaw = 45f;
    [SerializeField] private float fixedCameraDistance = 3f;

    [Header("Obstruction Fade")]
    [SerializeField] private float obstructionRadius = 0.25f;
    [SerializeField, Range(0.05f, 1f)] private float fadeAlpha = 0.35f;
    [SerializeField] private float fadeSpeed = 12f;
    [SerializeField] private LayerMask obstructionLayers = ~0;

    [SerializeField, Min(0f)] private float fadeReleaseDelay = 0.12f;

    private readonly CameraOcclusionFader occlusionFader = new CameraOcclusionFader();
    private ThirdPersonController thirdPersonController;
    private float zoomDistance;

    private void Awake()
    {
        zoomDistance = Mathf.Max(0.01f, fixedCameraDistance);
        thirdPersonController = GetComponent<ThirdPersonController>();

        if (thirdPersonController != null)
        {
            thirdPersonController.LockCameraPosition = true;

            if (target == null && thirdPersonController.CinemachineCameraTarget != null)
            {
                target = thirdPersonController.CinemachineCameraTarget.transform;
            }
        }

        if (cameraTransform == null && Camera.main != null)
        {
            cameraTransform = Camera.main.transform;
        }

        if (thirdPersonFollow == null)
        {
            thirdPersonFollow = FindAnyObjectByType<CinemachineThirdPersonFollow>();
        }

        if (targetRoot == null)
        {
            targetRoot = transform;
        }
    }

    private void LateUpdate()
    {
        UpdateZoomInput();
        ApplyQuarterViewRotation();
        ApplyFixedCameraDistance();
        UpdateObstructionFade();
    }

    private void OnDisable()
    {
        occlusionFader.Dispose();
    }

    private void ApplyQuarterViewRotation()
    {
        if (thirdPersonController != null)
        {
            thirdPersonController.LockCameraPosition = true;
        }

        if (target != null)
        {
            target.rotation = Quaternion.Euler(pitch, yaw, 0f);
        }
    }

    private void ApplyFixedCameraDistance()
    {
        if (thirdPersonFollow == null)
        {
            return;
        }

        thirdPersonFollow.CameraDistance = zoomDistance;
        thirdPersonFollow.AvoidObstacles.Enabled = false;
    }

    private void UpdateZoomInput()
    {
        UIManager ui = GameServices.UI;
        if (Mouse.current == null || Time.timeScale <= 0f || (ui != null && ui.HasOpenPopup) ||
            (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()))
        {
            return;
        }

        float scroll = Mouse.current.scroll.ReadValue().y;
        if (Mathf.Abs(scroll) > 0.01f)
        {
            AdjustZoom(Mathf.Sign(scroll));
        }
    }

    public void AdjustZoom(float steps)
    {
        SettingsManager settings = GameServices.Settings;
        float speed = settings != null ? settings.Current.Control.CameraZoomSpeed : 1f;
        float baseDistance = Mathf.Max(0.01f, fixedCameraDistance);
        zoomDistance = Mathf.Clamp(zoomDistance - steps * Mathf.Lerp(0.1f, 0.5f, speed),
            baseDistance * 0.5f, baseDistance * 2f);
    }

    private void UpdateObstructionFade()
    {
        occlusionFader.Update(cameraTransform, target, targetRoot, obstructionRadius,
            obstructionLayers, fadeAlpha, fadeSpeed, fadeReleaseDelay, Time.deltaTime);
    }
}
