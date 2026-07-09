using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[DisallowMultipleComponent]
public sealed class MouseInteractionController : MonoBehaviour
{
    [SerializeField] private MouseInteractionSettings settings;
    [SerializeField] private Camera targetCamera;
    [SerializeField] private Transform playerTransform;

    [Header("Debug State")]
    [SerializeField] private string currentPrompt;
    [SerializeField] private string currentTargetName;
    [SerializeField] private float currentTargetDistance;
    [SerializeField] private float currentRaycastDistance;
    [SerializeField] private bool currentTargetInPlayerRange;
    [SerializeField] private string lastBlockedMessage;

    private IMouseInteractable currentTarget;
    private IInteractionHighlight currentHighlight;
    private RaycastHit lastHit;
    private bool hasLastHit;
    private IMouseInteractable lastTooFarFeedbackTarget;
    private float lastTooFarFeedbackTime = float.NegativeInfinity;

    public IMouseInteractable CurrentTarget => currentTarget;
    public string CurrentPrompt => currentPrompt;

    private void Awake()
    {
        ResolveCamera();
        ResolvePlayerTransform();
    }

    private void Update()
    {
        ResolveCamera();
        ResolvePlayerTransform();
        RefreshTarget();
        UpdateCursor();

        if (WasMousePressed())
        {
            TryInteract();
        }
    }

    private void OnDisable()
    {
        SetCurrentHighlight(null);
        SetCursorInteractable(false);
    }

    private void OnDrawGizmosSelected()
    {
        if (!DrawDebugGizmos || !hasLastHit)
        {
            return;
        }

        Gizmos.color = currentTarget != null ? Color.cyan : Color.gray;
        Gizmos.DrawWireSphere(lastHit.point, 0.12f);
        Gizmos.DrawLine(lastHit.point, lastHit.point + lastHit.normal * 0.5f);
    }

    private void RefreshTarget()
    {
        hasLastHit = false;

        if (!CanProcessInteraction() || targetCamera == null || IsPointerOverUi())
        {
            SetCurrentTarget(null, 0f);
            return;
        }

        Ray ray = targetCamera.ScreenPointToRay(GetPointerPosition());
        if (!Physics.Raycast(ray, out RaycastHit hit, MaxDistance, InteractableLayers, QueryTriggerInteraction.Collide))
        {
            SetCurrentTarget(null, 0f);
            return;
        }

        lastHit = hit;
        hasLastHit = true;

        if (!TryGetMouseInteractable(hit.collider, out IMouseInteractable candidate) || !candidate.CanMouseInteract(InteractionActor))
        {
            SetCurrentTarget(null, hit.distance);
            return;
        }

        bool inPlayerRange = IsTargetInPlayerRange(candidate, out float playerDistance);
        SetCurrentTarget(ShowOutOfRangeTarget || inPlayerRange ? candidate : null, hit.distance, playerDistance, inPlayerRange);
    }

    private void TryInteract()
    {
        if (!CanProcessInteraction() || IsPointerOverUi() || currentTarget == null)
        {
            return;
        }

        if (!IsCurrentTargetInPlayerRange())
        {
            PublishTooFarFeedback(currentTarget, true);
            return;
        }

        currentTarget.MouseInteract(InteractionActor);
        RefreshTarget();
    }

    private bool CanProcessInteraction()
    {
        if (!RequirePlayingState)
        {
            return true;
        }

        return GameManager.Instance == null || GameManager.Instance.CurrentState == GameState.Playing;
    }

    private void SetCurrentTarget(IMouseInteractable target, float raycastDistance)
    {
        SetCurrentTarget(target, raycastDistance, 0f, target == null || playerTransform == null);
    }

    private void SetCurrentTarget(IMouseInteractable target, float raycastDistance, float playerDistance, bool inPlayerRange)
    {
        string nextPrompt = target != null ? target.InteractionPrompt : string.Empty;
        bool changed = currentTarget != target || currentPrompt != nextPrompt || currentTargetInPlayerRange != inPlayerRange;

        currentTarget = target;
        currentTargetDistance = target != null ? playerDistance : 0f;
        currentRaycastDistance = target != null ? raycastDistance : 0f;
        currentTargetInPlayerRange = target != null && inPlayerRange;
        currentPrompt = nextPrompt;
        currentTargetName = GetTargetName(target);

        if (!changed)
        {
            return;
        }

        SetCurrentHighlight(target);
        EventBus.Publish(new InteractionTargetChangedEvent(target, currentPrompt, currentTargetDistance));

        if (target != null && !inPlayerRange)
        {
            PublishTooFarFeedback(target, false);
        }
    }

    private void SetCurrentHighlight(IMouseInteractable target)
    {
        if (currentHighlight != null)
        {
            currentHighlight.SetHighlighted(false);
            currentHighlight = null;
        }

        if (target == null || target.InteractionTransform == null)
        {
            return;
        }

        currentHighlight = FindHighlight(target.InteractionTransform);
        if (currentHighlight != null)
        {
            currentHighlight.SetHighlighted(true);
        }
    }

    private void UpdateCursor()
    {
        SetCursorInteractable(currentTarget != null);
    }

    private void SetCursorInteractable(bool interactable)
    {
        CursorManager cursorManager = GameManager.Instance != null ? GameManager.Instance.Cursor : null;
        if (cursorManager != null)
        {
            cursorManager.SetInteractionAvailable(this, interactable);
        }
    }

    private bool TryGetMouseInteractable(Collider source, out IMouseInteractable interactable)
    {
        MonoBehaviour[] behaviours = source.GetComponentsInParent<MonoBehaviour>();
        for (int i = 0; i < behaviours.Length; i++)
        {
            if (behaviours[i] is IMouseInteractable candidate)
            {
                interactable = candidate;
                return true;
            }
        }

        interactable = null;
        return false;
    }

    private IInteractionHighlight FindHighlight(Transform targetTransform)
    {
        MonoBehaviour[] parentBehaviours = targetTransform.GetComponentsInParent<MonoBehaviour>();
        for (int i = 0; i < parentBehaviours.Length; i++)
        {
            if (parentBehaviours[i] is IInteractionHighlight highlight)
            {
                return highlight;
            }
        }

        MonoBehaviour[] childBehaviours = targetTransform.GetComponentsInChildren<MonoBehaviour>();
        for (int i = 0; i < childBehaviours.Length; i++)
        {
            if (childBehaviours[i] is IInteractionHighlight highlight)
            {
                return highlight;
            }
        }

        return null;
    }

    private void ResolveCamera()
    {
        if (targetCamera == null)
        {
            targetCamera = Camera.main;
        }
    }

    private void ResolvePlayerTransform()
    {
        if (playerTransform != null)
        {
            return;
        }

        PlayerCharacterInteractionController playerInteraction = FindAnyObjectByType<PlayerCharacterInteractionController>();
        if (playerInteraction != null)
        {
            playerTransform = playerInteraction.transform;
            return;
        }

        PlayerGrabMoveController grabMoveController = FindAnyObjectByType<PlayerGrabMoveController>();
        if (grabMoveController != null)
        {
            playerTransform = grabMoveController.transform;
            return;
        }

        try
        {
            GameObject playerObject = GameObject.FindGameObjectWithTag("Player");
            if (playerObject != null)
            {
                playerTransform = playerObject.transform;
            }
        }
        catch (UnityException)
        {
        }
    }

    private bool IsTargetInPlayerRange(IMouseInteractable target, out float playerDistance)
    {
        playerDistance = 0f;
        if (target == null || playerTransform == null || target.InteractionTransform == null)
        {
            return true;
        }

        playerDistance = Vector3.Distance(playerTransform.position, target.InteractionTransform.position);
        return playerDistance <= PlayerInteractionRange;
    }

    private bool IsCurrentTargetInPlayerRange()
    {
        return currentTargetInPlayerRange || currentTarget == null || playerTransform == null;
    }

    private void PublishTooFarFeedback(IMouseInteractable target, bool force)
    {
        if (target == null || string.IsNullOrWhiteSpace(TooFarMessage))
        {
            return;
        }

        if (!force)
        {
            if (!ShowTooFarMessageOnHover)
            {
                return;
            }

            float elapsed = Time.unscaledTime - lastTooFarFeedbackTime;
            if (target == lastTooFarFeedbackTarget && elapsed < TooFarMessageCooldown)
            {
                return;
            }
        }

        lastTooFarFeedbackTarget = target;
        lastTooFarFeedbackTime = Time.unscaledTime;
        lastBlockedMessage = TooFarMessage;
        GameDebugger.Log(TooFarMessage, this);
        EventBus.Publish(new InteractionBlockedEvent(TooFarMessage));
    }

    private bool IsPointerOverUi()
    {
        return IgnoreWhenPointerOverUi && EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
    }

    private Vector2 GetPointerPosition()
    {
#if ENABLE_INPUT_SYSTEM
        if (Mouse.current != null)
        {
            return Mouse.current.position.ReadValue();
        }
#endif
        return Input.mousePosition;
    }

    private bool WasMousePressed()
    {
#if ENABLE_INPUT_SYSTEM
        if (Mouse.current != null)
        {
            return Mouse.current.leftButton.wasPressedThisFrame;
        }
#endif
        return Input.GetMouseButtonDown(0);
    }

    private string GetTargetName(IMouseInteractable target)
    {
        if (target == null || target.InteractionTransform == null)
        {
            return string.Empty;
        }

        return target.InteractionTransform.name;
    }

    private GameObject InteractionActor => playerTransform != null ? playerTransform.gameObject : gameObject;
    private float MaxDistance => settings != null ? settings.MaxDistance : 100f;
    private LayerMask InteractableLayers => settings != null ? settings.InteractableLayers : ~0;
    private bool RequirePlayingState => settings == null || settings.RequirePlayingState;
    private bool IgnoreWhenPointerOverUi => settings == null || settings.IgnoreWhenPointerOverUi;
    private float PlayerInteractionRange => settings != null ? settings.PlayerInteractionRange : 2.5f;
    private bool DrawDebugGizmos => settings == null || settings.DrawDebugGizmos;
    private bool ShowOutOfRangeTarget => settings == null || settings.ShowOutOfRangeTarget;
    private bool ShowTooFarMessageOnHover => settings == null || settings.ShowTooFarMessageOnHover;
    private float TooFarMessageCooldown => settings != null ? Mathf.Max(0f, settings.TooFarMessageCooldown) : 1.25f;
    private string TooFarMessage => settings != null ? settings.TooFarMessage : "\uC870\uAE08 \uB354 \uAC00\uAE4C\uC774 \uB2E4\uAC00\uAC00\uC57C \uD560 \uAC83 \uAC19\uC544.";
}
