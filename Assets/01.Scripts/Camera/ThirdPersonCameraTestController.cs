using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

// Update the orbit target before CinemachineBrain evaluates its cameras at order 100.
[DefaultExecutionOrder(50)]
[DisallowMultipleComponent]
[RequireComponent(typeof(QuarterViewCameraController))]
public sealed class ThirdPersonCameraTestController : MonoBehaviour
{
    [Header("Camera References")]
    [SerializeField] private QuarterViewCameraController fixedViewController;
    [SerializeField] private CinemachineCamera thirdPersonCamera;
    [SerializeField] private CinemachineThirdPersonFollow thirdPersonFollow;
    [SerializeField] private Transform orbitTarget;
    [SerializeField] private Transform playerRoot;
    [SerializeField] private Transform cameraTransform;

    [Header("Test Controls")]
    [SerializeField] private bool startInThirdPerson;
    [SerializeField] private Key toggleKey = Key.F4;
    [Tooltip("Hold the right mouse button to orbit without locking the interaction cursor.")]
    [SerializeField] private Vector2 orbitSensitivity = new Vector2(0.12f, 0.12f);
    [SerializeField] private float initialPitch = 20f;
    [SerializeField] private float minimumPitch = -15f;
    [SerializeField] private float maximumPitch = 60f;
    [SerializeField] private bool invertVerticalLook;

    [Header("Third Person Zoom")]
    [SerializeField, Min(0.1f)] private float initialDistance = 1.4f;
    [SerializeField, Min(0.1f)] private float minimumDistance = 0.65f;
    [SerializeField, Min(0.1f)] private float maximumDistance = 2.5f;

    [Header("Obstruction Fade")]
    [SerializeField, Min(0.01f)] private float obstructionRadius = 0.15f;
    [SerializeField] private LayerMask obstructionLayers = ~0;
    [SerializeField, Range(0.05f, 1f)] private float fadeAlpha = 0.35f;
    [SerializeField, Min(0.01f)] private float fadeSpeed = 12f;
    [SerializeField, Min(0f)] private float fadeReleaseDelay = 0.12f;

    private readonly CameraOcclusionFader occlusionFader = new CameraOcclusionFader();
    private PlayerStateController playerState;
    private bool initialized;
    private bool fixedViewWasEnabled;
    private bool isThirdPersonActive;
    private float orbitPitch;
    private float orbitYaw;
    private float zoomDistance;

    public bool IsThirdPersonActive => isThirdPersonActive;

    private void Awake()
    {
        if (fixedViewController == null)
        {
            fixedViewController = GetComponent<QuarterViewCameraController>();
        }

        if (playerRoot == null)
        {
            playerRoot = transform;
        }

        if (fixedViewController == null || thirdPersonCamera == null || thirdPersonFollow == null ||
            orbitTarget == null || cameraTransform == null)
        {
            Debug.LogError("Third person test camera references are missing.", this);
            enabled = false;
            return;
        }

        playerState = GetComponent<PlayerStateController>();
        fixedViewWasEnabled = fixedViewController.enabled;
        initialized = true;
    }

    private void OnEnable()
    {
        if (initialized)
        {
            SetThirdPersonActive(startInThirdPerson);
        }
    }

    private void Update()
    {
        if (!CanReadInput())
        {
            return;
        }

        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && toggleKey != Key.None && keyboard[toggleKey].wasPressedThisFrame)
        {
            ToggleCamera();
        }

        Mouse mouse = Mouse.current;
        if (!isThirdPersonActive || mouse == null ||
            (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()))
        {
            return;
        }

        if (mouse.rightButton.isPressed)
        {
            Vector2 delta = mouse.delta.ReadValue();
            SettingsManager settings = GameServices.Settings;
            float sensitivity = settings != null
                ? Mathf.Lerp(0.1f, 1f, settings.Current.Control.MouseSensitivity)
                : 1f;
            orbitYaw = Mathf.Repeat(orbitYaw + delta.x * orbitSensitivity.x * sensitivity, 360f);
            float verticalDirection = invertVerticalLook ? 1f : -1f;
            orbitPitch = Mathf.Clamp(orbitPitch + delta.y * orbitSensitivity.y * sensitivity * verticalDirection,
                minimumPitch, maximumPitch);
        }

        float scroll = mouse.scroll.ReadValue().y;
        if (Mathf.Abs(scroll) > 0.01f)
        {
            AdjustZoom(Mathf.Sign(scroll));
        }
    }

    private void LateUpdate()
    {
        if (!isThirdPersonActive)
        {
            return;
        }

        ApplyOrbitPose();
        occlusionFader.Update(cameraTransform, orbitTarget, playerRoot, obstructionRadius,
            obstructionLayers, fadeAlpha, fadeSpeed, fadeReleaseDelay, Time.deltaTime);
    }

    private void OnDisable()
    {
        occlusionFader.Dispose();
        if (!initialized)
        {
            return;
        }

        isThirdPersonActive = false;
        if (thirdPersonCamera != null)
        {
            thirdPersonCamera.enabled = false;
        }

        if (fixedViewController != null)
        {
            fixedViewController.enabled = fixedViewWasEnabled;
        }
    }

    [ContextMenu("Toggle Test Camera (Play Mode)")]
    public void ToggleCamera()
    {
        SetThirdPersonActive(!isThirdPersonActive);
    }

    public void SetThirdPersonActive(bool active)
    {
        if (!Application.isPlaying || !initialized || !isActiveAndEnabled)
        {
            return;
        }

        if (active && !isThirdPersonActive)
        {
            orbitPitch = Mathf.Clamp(initialPitch, minimumPitch, maximumPitch);
            orbitYaw = playerRoot.eulerAngles.y;
            zoomDistance = Mathf.Clamp(initialDistance, minimumDistance, maximumDistance);
            ApplyOrbitPose();
            thirdPersonCamera.PreviousStateIsValid = false;
        }

        isThirdPersonActive = active;
        fixedViewController.enabled = active ? false : fixedViewWasEnabled;
        thirdPersonCamera.enabled = active;
        if (!active)
        {
            occlusionFader.Dispose();
        }
    }

    public void AdjustZoom(float steps)
    {
        if (!isThirdPersonActive)
        {
            return;
        }

        SettingsManager settings = GameServices.Settings;
        float speed = settings != null ? settings.Current.Control.CameraZoomSpeed : 1f;
        zoomDistance = Mathf.Clamp(zoomDistance - steps * Mathf.Lerp(0.05f, 0.25f, speed),
            minimumDistance, maximumDistance);
    }

    private void ApplyOrbitPose()
    {
        orbitTarget.rotation = Quaternion.Euler(orbitPitch, orbitYaw, 0f);
        thirdPersonFollow.CameraDistance = zoomDistance;
    }

    private bool CanReadInput()
    {
        UIManager ui = GameServices.UI;
        return Time.timeScale > 0f && (ui == null || !ui.HasOpenPopup) &&
            (playerState == null || !playerState.HasLockState);
    }

    private void OnValidate()
    {
        maximumPitch = Mathf.Max(minimumPitch, maximumPitch);
        initialPitch = Mathf.Clamp(initialPitch, minimumPitch, maximumPitch);
        minimumDistance = Mathf.Max(0.1f, minimumDistance);
        maximumDistance = Mathf.Max(minimumDistance, maximumDistance);
        initialDistance = Mathf.Clamp(initialDistance, minimumDistance, maximumDistance);
        orbitSensitivity.x = Mathf.Max(0f, orbitSensitivity.x);
        orbitSensitivity.y = Mathf.Max(0f, orbitSensitivity.y);
    }
}
