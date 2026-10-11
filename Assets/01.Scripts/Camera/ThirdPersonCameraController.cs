using StarterAssets;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

// Update the orbit target before CinemachineBrain evaluates its cameras at order 100.
[DefaultExecutionOrder(50)]
[DisallowMultipleComponent]
public sealed class ThirdPersonCameraController : MonoBehaviour
{
    [Header("Camera References")]
    [SerializeField] private CinemachineCamera thirdPersonCamera;
    [SerializeField] private CinemachineThirdPersonFollow thirdPersonFollow;
    [SerializeField] private Transform orbitTarget;
    [SerializeField] private Transform playerRoot;
    [SerializeField] private Transform cameraTransform;

    [Header("Orbit Controls")]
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

    [Header("Obstacle Avoidance")]
    [Tooltip("Solid collision layers that the camera cannot pass through. Player and interaction triggers are ignored.")]
    [SerializeField] private LayerMask collisionLayers = 1;
    [SerializeField, Min(0.01f)] private float collisionRadius = 0.2f;
    [SerializeField, Min(0f)] private float collisionReturnDamping = 0.2f;

    [Header("Obstruction Fade")]
    [SerializeField, Min(0.01f)] private float obstructionRadius = 0.15f;
    [SerializeField] private LayerMask obstructionLayers = ~0;
    [SerializeField, Range(0.05f, 1f)] private float fadeAlpha = 0.35f;
    [SerializeField, Min(0.01f)] private float fadeSpeed = 12f;
    [SerializeField, Min(0f)] private float fadeReleaseDelay = 0.12f;

    private readonly CameraOcclusionFader occlusionFader = new CameraOcclusionFader();
    private PlayerStateController playerState;
    private bool initialized;
    private float orbitPitch;
    private float orbitYaw;
    private float zoomDistance;

    private void Awake()
    {
        if (playerRoot == null)
        {
            playerRoot = transform;
        }

        if (thirdPersonCamera == null || thirdPersonFollow == null ||
            orbitTarget == null || cameraTransform == null)
        {
            Debug.LogError("Third person camera references are missing.", this);
            enabled = false;
            return;
        }

        playerState = GetComponent<PlayerStateController>();
        ThirdPersonController movement = GetComponent<ThirdPersonController>();
        if (movement != null)
        {
            movement.LockCameraPosition = true;
        }

        initialized = true;
    }

    private void OnEnable()
    {
        if (!initialized)
        {
            return;
        }

        orbitPitch = Mathf.Clamp(initialPitch, minimumPitch, maximumPitch);
        orbitYaw = playerRoot.eulerAngles.y;
        zoomDistance = Mathf.Clamp(initialDistance, minimumDistance, maximumDistance);
        ApplyOrbitPose();
        thirdPersonCamera.enabled = true;
        thirdPersonCamera.PreviousStateIsValid = false;
        CinemachineCore.CameraUpdatedEvent.AddListener(HandleCameraUpdated);
    }

    private void Update()
    {
        if (!CanReadInput())
        {
            return;
        }

        Mouse mouse = Mouse.current;
        if (mouse == null ||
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
        if (!initialized)
        {
            return;
        }

        ApplyOrbitPose();
    }

    private void HandleCameraUpdated(CinemachineBrain brain)
    {
        if (!initialized || brain == null || brain.transform != cameraTransform)
        {
            return;
        }

        occlusionFader.Update(cameraTransform, orbitTarget, playerRoot, obstructionRadius,
            obstructionLayers, fadeAlpha, fadeSpeed, fadeReleaseDelay, Time.deltaTime);
    }

    private void OnDisable()
    {
        CinemachineCore.CameraUpdatedEvent.RemoveListener(HandleCameraUpdated);
        occlusionFader.Dispose();
        if (!initialized)
        {
            return;
        }

        if (thirdPersonCamera != null)
        {
            thirdPersonCamera.enabled = false;
        }
    }

    public void AdjustZoom(float steps)
    {
        if (!initialized)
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
        thirdPersonFollow.AvoidObstacles.Enabled = true;
        thirdPersonFollow.AvoidObstacles.CollisionFilter = collisionLayers;
        thirdPersonFollow.AvoidObstacles.IgnoreTag = "Player";
        thirdPersonFollow.AvoidObstacles.CameraRadius = collisionRadius;
        thirdPersonFollow.AvoidObstacles.DampingIntoCollision = 0f;
        thirdPersonFollow.AvoidObstacles.DampingFromCollision = collisionReturnDamping;
    }

    private bool CanReadInput()
    {
        UIManager ui = GameServices.UI;
        GameManager manager = GameServices.Manager;
        return initialized && Time.timeScale > 0f &&
            (manager == null || manager.CurrentState == GameState.Playing) &&
            (ui == null || !ui.HasOpenPopup) &&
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
        collisionRadius = Mathf.Max(0.01f, collisionRadius);
        collisionReturnDamping = Mathf.Max(0f, collisionReturnDamping);
    }
}
