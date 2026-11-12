using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

// Read mouse orbit during Update; apply its target before CinemachineBrain evaluates at order 100.
[DefaultExecutionOrder(-50)]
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
    [Tooltip("Hold the right mouse button and drag to orbit. Release it to click objects with the cursor.")]
    [SerializeField] private Vector2 orbitSensitivity = new Vector2(0.12f, 0.12f);
    [SerializeField] private float initialPitch;
    [Tooltip("Starting horizontal camera angle relative to the player's facing direction.")]
    [SerializeField] private float initialYawOffset;
    [SerializeField] private float minimumPitch = -45f;
    [SerializeField] private float maximumPitch = 30f;
    [SerializeField] private bool invertVerticalLook;

    [Header("Third Person Zoom")]
    [SerializeField, Min(0.1f)] private float initialDistance = 1.1f;
    [SerializeField, Min(0.1f)] private float minimumDistance = 0.65f;
    [SerializeField, Min(0.1f)] private float maximumDistance = 2.5f;

    [Header("Obstacle Avoidance")]
    [Tooltip("Solid collision layers that the camera cannot pass through. CameraOccluder groups set to Ignore, Player and interaction triggers are ignored.")]
    [SerializeField] private LayerMask collisionLayers = 1;
    [SerializeField, Min(0.01f)] private float collisionRadius = 0.08f;
    [Tooltip("Begin pulling in before the camera reaches a wall, leaving room for a smooth transition.")]
    [SerializeField, Min(0f)] private float collisionAnticipationDistance = 0.08f;
    [SerializeField, Min(0f)] private float collisionReturnDamping = 0.35f;
    [Tooltip("Interpolation rate for pulling in toward the toy. Recovery uses Collision Return Damping.")]
    [SerializeField, Min(0.01f)] private float collisionRepositionSpeed = 18f;
    [SerializeField, Min(0f)] private float collisionRecoveryDelay = 0.2f;

    [Header("Player Near Camera Fade")]
    [Tooltip("Toy mesh renderers only. Empty uses the player's mesh renderers and excludes particles.")]
    [SerializeField] private Renderer[] playerFadeRenderers;
    [SerializeField, Min(0.01f)] private float playerFadeStartDistance = 0.45f;
    [SerializeField, Min(0f)] private float playerFadeEndDistance = 0.2f;
    [SerializeField, Range(0f, 1f)] private float playerMinimumAlpha = 0.1f;
    [SerializeField, Min(0.01f)] private float playerFadeSpeed = 12f;

    [Header("Obstruction Fade")]
    [SerializeField, Min(0.01f)] private float obstructionRadius = 0.15f;
    [SerializeField] private LayerMask obstructionLayers = ~0;
    [SerializeField, Range(0.05f, 1f)] private float fadeAlpha = 0.35f;
    [SerializeField, Min(0.01f)] private float fadeSpeed = 12f;
    [SerializeField, Min(0f)] private float fadeReleaseDelay = 0.12f;

    private readonly CameraOcclusionFader occlusionFader = new CameraOcclusionFader();
    private readonly PlayerCameraFader playerFader = new PlayerCameraFader();
    private PlayerStateController playerState;
    private CursorManager cursorManager;
    private bool initialized;
    private bool isOrbitDragging;
    private bool wasReadingMouseLook;
    private bool ownsFallbackCursor;
    private Vector2 fallbackCursorPosition;
    private float orbitPitch;
    private float orbitYaw;
    private float zoomDistance;
    private CameraFocusPresentation focusPresentation;

    internal bool IsInitialized => initialized;
    // Collision avoidance can change the rendered view without steering movement.
    internal float MovementReferenceYaw => orbitYaw;
    internal Transform OrbitTarget => orbitTarget;
    internal Transform PlayerRoot => playerRoot;
    internal LayerMask CollisionLayers => collisionLayers;
    internal float CollisionRadius => collisionRadius;
    internal float CollisionAnticipationDistance => collisionAnticipationDistance;
    internal float CollisionReturnDamping => collisionReturnDamping;
    internal float CollisionRepositionSpeed => collisionRepositionSpeed;
    internal float CollisionRecoveryDelay => collisionRecoveryDelay;

    internal Vector3 CaptureOrbit()
    {
        return new Vector3(orbitPitch, orbitYaw, zoomDistance);
    }

    internal void SetPresentationOrbit(Vector3 pose, bool resetCamera = false)
    {
        if (!initialized)
        {
            return;
        }

        orbitPitch = Mathf.Clamp(pose.x, minimumPitch, maximumPitch);
        orbitYaw = Mathf.Repeat(pose.y, 360f);
        zoomDistance = Mathf.Clamp(pose.z, minimumDistance, maximumDistance);
        ApplyOrbitPose();
        if (resetCamera)
        {
            thirdPersonCamera.PreviousStateIsValid = false;
        }
    }

    internal void GetPreferredCameraPose(out Vector3 position, out Vector3 focus)
    {
        Quaternion rotation = orbitTarget.rotation;
        Quaternion heading = Quaternion.Euler(0f, orbitTarget.eulerAngles.y, 0f);
        Vector3 shoulderOffset = thirdPersonFollow.ShoulderOffset;
        shoulderOffset.x = Mathf.Lerp(-shoulderOffset.x, shoulderOffset.x, thirdPersonFollow.CameraSide);
        focus = orbitTarget.position + heading * shoulderOffset +
            rotation * (Vector3.up * thirdPersonFollow.VerticalArmLength);
        position = focus - orbitTarget.forward * zoomDistance;
    }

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
        focusPresentation = thirdPersonCamera.GetComponent<CameraFocusPresentation>();
        initialized = true;
    }

    private void OnEnable()
    {
        if (!initialized)
        {
            return;
        }

        orbitPitch = Mathf.Clamp(initialPitch, minimumPitch, maximumPitch);
        orbitYaw = Mathf.Repeat(playerRoot.eulerAngles.y + initialYawOffset, 360f);
        zoomDistance = Mathf.Clamp(initialDistance, minimumDistance, maximumDistance);
        isOrbitDragging = false;
        wasReadingMouseLook = false;
        ApplyOrbitPose();
        thirdPersonCamera.enabled = true;
        thirdPersonCamera.PreviousStateIsValid = false;
        playerFader.Initialize(playerRoot, playerFadeRenderers);
        CinemachineCore.CameraUpdatedEvent.AddListener(HandleCameraUpdated);
    }

    private void Update()
    {
        Mouse mouse = Mouse.current;
        bool canReadCameraInput = mouse != null && CanReadInput();
        if (!canReadCameraInput || !mouse.rightButton.isPressed)
        {
            isOrbitDragging = false;
        }
        else if (mouse.rightButton.wasPressedThisFrame && !IsPointerOverUi())
        {
            isOrbitDragging = true;
        }

        bool canReadMouseLook = canReadCameraInput && isOrbitDragging;
        UpdateCursorCapture(canReadMouseLook);
        if (cursorManager != null)
        {
            canReadMouseLook &= cursorManager.IsMouseLookActive;
        }

        if (canReadCameraInput && !IsPointerOverUi())
        {
            float scroll = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) > 0.01f)
            {
                AdjustZoom(Mathf.Sign(scroll));
            }
        }

        if (!canReadMouseLook)
        {
            wasReadingMouseLook = false;
            return;
        }

        if (!wasReadingMouseLook)
        {
            // Ignore the cursor warp when gameplay resumes after UI or a focus change.
            wasReadingMouseLook = true;
            return;
        }

        Vector2 delta = mouse.delta.ReadValue();
        SettingsManager settings = GameServices.Settings;
        float sensitivity = settings != null
            ? Mathf.Lerp(0.1f, 1f, settings.Runtime.Control.MouseSensitivity)
            : 1f;
        orbitYaw = Mathf.Repeat(orbitYaw + delta.x * orbitSensitivity.x * sensitivity, 360f);
        float verticalDirection = invertVerticalLook ? 1f : -1f;
        orbitPitch = Mathf.Clamp(orbitPitch + delta.y * orbitSensitivity.y * sensitivity * verticalDirection,
            minimumPitch, maximumPitch);
    }

    private void LateUpdate()
    {
        if (!initialized)
        {
            return;
        }

        bool canReadMouseLook = isOrbitDragging && Mouse.current != null &&
            Mouse.current.rightButton.isPressed && CanReadInput();
        if (!canReadMouseLook)
        {
            isOrbitDragging = false;
        }

        UpdateCursorCapture(canReadMouseLook);
        if (!canReadMouseLook || (cursorManager != null && !cursorManager.IsMouseLookActive))
        {
            wasReadingMouseLook = false;
        }

        ApplyOrbitPose();
    }

    private void UpdateCursorCapture(bool active)
    {
        CursorManager nextManager = GameServices.Cursor;
        if (cursorManager != nextManager)
        {
            if (cursorManager != null)
            {
                cursorManager.SetMouseLookActive(this, false);
            }

            ReleaseFallbackCursor();
            cursorManager = nextManager;
        }

        if (cursorManager != null)
        {
            cursorManager.SetMouseLookActive(this, active);
            ownsFallbackCursor = false;
            return;
        }

        if (active)
        {
            if (!ownsFallbackCursor && Mouse.current != null)
            {
                fallbackCursorPosition = Mouse.current.position.ReadValue();
            }

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            ownsFallbackCursor = true;
        }
        else if (ownsFallbackCursor)
        {
            ReleaseFallbackCursor();
        }
    }

    private void ReleaseFallbackCursor()
    {
        if (!ownsFallbackCursor)
        {
            return;
        }

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        ownsFallbackCursor = false;
        if (Application.isFocused && Mouse.current != null)
        {
            Mouse.current.WarpCursorPosition(fallbackCursorPosition);
        }
    }

    private bool IsPointerOverUi()
    {
        return Cursor.lockState != CursorLockMode.Locked &&
            EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        isOrbitDragging = false;
        wasReadingMouseLook = false;
        if (!hasFocus)
        {
            UpdateCursorCapture(false);
        }
    }

    private void HandleCameraUpdated(CinemachineBrain brain)
    {
        if (!initialized || brain == null || brain.transform != cameraTransform)
        {
            return;
        }

        Transform fadeTarget = focusPresentation != null && focusPresentation.Weight > 0f &&
            focusPresentation.FocusTarget != null ? focusPresentation.FocusTarget : orbitTarget;
        Transform fadeIgnoredRoot = fadeTarget != orbitTarget && focusPresentation.IgnoreRoot != null
            ? focusPresentation.IgnoreRoot : playerRoot;
        occlusionFader.Update(cameraTransform, fadeTarget, fadeIgnoredRoot, obstructionRadius,
            obstructionLayers, fadeAlpha, fadeSpeed, fadeReleaseDelay, Time.deltaTime);

        if (!CanFadePlayer(brain))
        {
            playerFader.Restore();
            return;
        }

        float distance = Vector3.Distance(cameraTransform.position, orbitTarget.position);
        playerFader.Update(distance, playerFadeStartDistance, playerFadeEndDistance,
            playerMinimumAlpha, playerFadeSpeed, Time.deltaTime);
    }

    private bool CanFadePlayer(CinemachineBrain brain)
    {
        UIManager ui = GameServices.UI;
        GameManager manager = GameServices.Manager;
        DialogueManager dialogue = GameServices.Dialogue;
        return Time.timeScale > 0f && brain.ActiveVirtualCamera == thirdPersonCamera &&
            (focusPresentation == null || focusPresentation.Weight <= 0f) &&
            (manager == null || (!manager.IsPaused && manager.CurrentState == GameState.Playing)) &&
            (ui == null || !ui.HasOpenPopup) &&
            (dialogue == null || !dialogue.IsPlaying);
    }

    private void OnDisable()
    {
        UpdateCursorCapture(false);
        isOrbitDragging = false;
        wasReadingMouseLook = false;
        CinemachineCore.CameraUpdatedEvent.RemoveListener(HandleCameraUpdated);
        occlusionFader.Dispose();
        playerFader.Dispose();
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
        float speed = settings != null ? settings.Runtime.Control.CameraZoomSpeed : 1f;
        zoomDistance = Mathf.Clamp(zoomDistance - steps * Mathf.Lerp(0.05f, 0.25f, speed),
            minimumDistance, maximumDistance);
    }

    private void ApplyOrbitPose()
    {
        orbitTarget.rotation = Quaternion.Euler(orbitPitch, orbitYaw, 0f);
        thirdPersonFollow.CameraDistance = zoomDistance;
        // The built-in solver cannot filter CameraOccluder groups. The resolver owns collision and smoothing.
        thirdPersonFollow.AvoidObstacles.Enabled = false;
    }

    private bool CanReadInput()
    {
        UIManager ui = GameServices.UI;
        GameManager manager = GameServices.Manager;
        DialogueManager dialogue = GameServices.Dialogue;
        return initialized && Application.isFocused && Time.timeScale > 0f &&
            (manager == null || (!manager.IsPaused && manager.CurrentState == GameState.Playing)) &&
            (ui == null || !ui.HasOpenPopup) &&
            (dialogue == null || !dialogue.IsPlaying) &&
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
        collisionAnticipationDistance = Mathf.Max(0f, collisionAnticipationDistance);
        collisionReturnDamping = Mathf.Max(0f, collisionReturnDamping);
        collisionRepositionSpeed = Mathf.Max(0.01f, collisionRepositionSpeed);
        collisionRecoveryDelay = Mathf.Max(0f, collisionRecoveryDelay);
        playerFadeStartDistance = Mathf.Max(0.01f, playerFadeStartDistance);
        playerFadeEndDistance = Mathf.Clamp(playerFadeEndDistance, 0f, playerFadeStartDistance - 0.01f);
        playerMinimumAlpha = Mathf.Clamp01(playerMinimumAlpha);
        playerFadeSpeed = Mathf.Max(0.01f, playerFadeSpeed);
    }
}
