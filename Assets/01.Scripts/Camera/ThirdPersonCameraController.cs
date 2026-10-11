using StarterAssets;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

// Read mouse orbit before locomotion; apply its target before CinemachineBrain evaluates at order 100.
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
    [Tooltip("Move the mouse to look around and steer movement. Hold Alt to release the cursor for HUD buttons.")]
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
    [SerializeField, Min(0f)] private float collisionReturnDamping = 0.35f;

    [Header("Collision Minimum Distance")]
    [Tooltip("Preferred minimum distance from the orbit target during collisions. A closer user zoom takes priority; tight spaces may still require a shorter distance.")]
    [SerializeField, Min(0.1f)] private float minimumCollisionDistance = 0.8f;
    [SerializeField, Range(0f, 120f)] private float collisionSearchYaw = 90f;
    [SerializeField, Range(0f, 60f)] private float collisionSearchElevation = 40f;
    [SerializeField, Range(5f, 30f)] private float collisionSearchStep = 15f;
    [Tooltip("Interpolation rate for obstacle repositioning and recovery. Lower values produce slower, smoother transitions.")]
    [SerializeField, Min(0.01f)] private float collisionRepositionSpeed = 6f;
    [SerializeField, Min(0f)] private float collisionRecoveryDelay = 0.2f;

    [Header("Obstruction Fade")]
    [SerializeField, Min(0.01f)] private float obstructionRadius = 0.15f;
    [SerializeField] private LayerMask obstructionLayers = ~0;
    [SerializeField, Range(0.05f, 1f)] private float fadeAlpha = 0.35f;
    [SerializeField, Min(0.01f)] private float fadeSpeed = 12f;
    [SerializeField, Min(0f)] private float fadeReleaseDelay = 0.12f;

    private readonly CameraOcclusionFader occlusionFader = new CameraOcclusionFader();
    private PlayerStateController playerState;
    private CursorManager cursorManager;
    private bool initialized;
    private bool wasReadingMouseLook;
    private bool ownsFallbackCursor;
    private float orbitPitch;
    private float orbitYaw;
    private float zoomDistance;

    internal bool IsInitialized => initialized;
    // Collision avoidance can change the rendered view without steering movement.
    internal float MovementReferenceYaw => orbitYaw;
    internal Transform OrbitTarget => orbitTarget;
    internal Transform PlayerRoot => playerRoot;
    internal LayerMask CollisionLayers => collisionLayers;
    internal float CollisionRadius => collisionRadius;
    internal float MinimumCollisionDistance => minimumCollisionDistance;
    internal float CollisionSearchYaw => collisionSearchYaw;
    internal float CollisionSearchElevation => collisionSearchElevation;
    internal float CollisionSearchStep => collisionSearchStep;
    internal float CollisionRepositionSpeed => collisionRepositionSpeed;
    internal float CollisionRecoveryDelay => collisionRecoveryDelay;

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
        wasReadingMouseLook = false;
        ApplyOrbitPose();
        thirdPersonCamera.enabled = true;
        thirdPersonCamera.PreviousStateIsValid = false;
        CinemachineCore.CameraUpdatedEvent.AddListener(HandleCameraUpdated);
    }

    private void Update()
    {
        Mouse mouse = Mouse.current;
        bool canReadMouseLook = mouse != null && CanReadInput() && !IsCursorReleaseHeld();
        UpdateCursorCapture(canReadMouseLook);
        if (cursorManager != null)
        {
            canReadMouseLook &= cursorManager.IsMouseLookActive;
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
            ? Mathf.Lerp(0.1f, 1f, settings.Current.Control.MouseSensitivity)
            : 1f;
        orbitYaw = Mathf.Repeat(orbitYaw + delta.x * orbitSensitivity.x * sensitivity, 360f);
        float verticalDirection = invertVerticalLook ? 1f : -1f;
        orbitPitch = Mathf.Clamp(orbitPitch + delta.y * orbitSensitivity.y * sensitivity * verticalDirection,
            minimumPitch, maximumPitch);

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

        bool canReadMouseLook = Mouse.current != null && CanReadInput() && !IsCursorReleaseHeld();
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
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            ownsFallbackCursor = true;
        }
        else if (ownsFallbackCursor)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            ownsFallbackCursor = false;
        }
    }

    private bool IsCursorReleaseHeld()
    {
        Keyboard keyboard = Keyboard.current;
        return keyboard != null && (keyboard.leftAltKey.isPressed || keyboard.rightAltKey.isPressed);
    }

    private void OnApplicationFocus(bool hasFocus)
    {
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

        occlusionFader.Update(cameraTransform, orbitTarget, playerRoot, obstructionRadius,
            obstructionLayers, fadeAlpha, fadeSpeed, fadeReleaseDelay, Time.deltaTime);
    }

    private void OnDisable()
    {
        UpdateCursorCapture(false);
        wasReadingMouseLook = false;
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
        collisionReturnDamping = Mathf.Max(0f, collisionReturnDamping);
        minimumCollisionDistance = Mathf.Max(0.1f, minimumCollisionDistance);
        collisionSearchYaw = Mathf.Clamp(collisionSearchYaw, 0f, 120f);
        collisionSearchElevation = Mathf.Clamp(collisionSearchElevation, 0f, 60f);
        collisionSearchStep = Mathf.Clamp(collisionSearchStep, 5f, 30f);
        collisionRepositionSpeed = Mathf.Max(0.01f, collisionRepositionSpeed);
        collisionRecoveryDelay = Mathf.Max(0f, collisionRecoveryDelay);
    }
}
