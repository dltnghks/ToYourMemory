using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[DisallowMultipleComponent]
public sealed class PointerInteractionController : MonoBehaviour
{
    [SerializeField] private PointerInteractionSettings settings;
    [SerializeField] private Camera targetCamera;
    [SerializeField] private Transform playerTransform;
    [Tooltip("Nearby outlines remain hidden until this scene's presentation gate is unlocked, except for its unlock puzzle.")]
    [SerializeField] private PuzzlePresentationGate presentationGate;

    [Header("Debug State")]
    [SerializeField] private string currentPrompt;
    [SerializeField] private string currentTargetName;
    [SerializeField] private float currentTargetDistance;
    [SerializeField] private float currentRaycastDistance;
    [SerializeField] private bool currentTargetInPlayerRange;
    [SerializeField] private string lastBlockedMessage;

    private IPointerInteractable currentTarget;
    private RaycastHit lastHit;
    private bool hasLastHit;
    private bool pointerInteractRequested;

    public IPointerInteractable CurrentTarget => currentTarget;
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

        if (pointerInteractRequested)
        {
            pointerInteractRequested = false;
            TryPointerInteract();
        }

        UpdateCursor();
        RefreshNearbyHighlights();
    }

    private void OnDisable()
    {
        pointerInteractRequested = false;
        ClearNearbyHighlights();
        SetCursorInteractable(false);
    }

    private void OnDrawGizmosSelected()
    {
        if (!DrawDebugGizmos)
        {
            return;
        }

        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(playerTransform != null ? playerTransform.position : transform.position, PlayerInteractionRange);
        if (!hasLastHit)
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

        if (!CanProcessPointerInteraction() || targetCamera == null || IsPointerOverUi())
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

        if (!TryGetPointerInteractable(hit.collider, out IPointerInteractable candidate) || !candidate.CanPointerInteract(InteractionActor))
        {
            SetCurrentTarget(null, hit.distance);
            return;
        }

        bool inPlayerRange = IsTargetInPlayerRange(candidate, out float playerDistance);
        SetCurrentTarget(ShowOutOfRangeTarget || inPlayerRange ? candidate : null, hit.distance, playerDistance, inPlayerRange);
    }

#if ENABLE_INPUT_SYSTEM
    public void OnPointerInteract(InputValue value)
    {
        if (value.isPressed)
        {
            pointerInteractRequested = true;
        }
    }
#endif

    private void TryPointerInteract()
    {
        RefreshTarget();
        if (!CanProcessPointerInteraction() || IsPointerOverUi() || currentTarget == null)
        {
            PlaytestLog.Record(PlaytestEventNames.WorldClick, hasLastHit ? lastHit.collider : null, result: PlaytestResults.Ignored,
                reason: !CanProcessPointerInteraction() ? PlaytestReasons.InputOrGameState : IsPointerOverUi() ? PlaytestReasons.PointerOverUi : PlaytestReasons.NoInteractableTarget,
                distance: currentTargetDistance);
            return;
        }

        if (!IsCurrentTargetInPlayerRange())
        {
            PlaytestLog.Record(PlaytestEventNames.WorldClick, currentTarget.InteractionTransform, result: PlaytestResults.Blocked, reason: PlaytestReasons.OutOfRange, distance: currentTargetDistance);
            PublishTooFarFeedback(currentTarget);
            return;
        }

        PlaytestLog.Record(PlaytestEventNames.WorldClick, currentTarget.InteractionTransform, result: PlaytestResults.Dispatched, distance: currentTargetDistance);
        currentTarget.PointerInteract(InteractionActor);
        GameServices.Audio?.Play(SoundId.UiObjectClick);
        RefreshTarget();
    }

    private bool CanProcessPointerInteraction()
    {
        if (Cursor.lockState == CursorLockMode.Locked)
        {
            return false;
        }

#if ENABLE_INPUT_SYSTEM
        // Restoring the cursor after a drag takes effect on the next input update.
        Mouse mouse = Mouse.current;
        if (mouse != null && (mouse.rightButton.isPressed || mouse.rightButton.wasReleasedThisFrame))
        {
            return false;
        }
#endif

        return CanProcessInteraction();
    }

    private bool CanProcessInteraction()
    {
        if (!RequirePlayingState)
        {
            return true;
        }

        GameManager gameManager = GameServices.Manager;
        return gameManager == null || gameManager.CurrentState == GameState.Playing;
    }

    private void SetCurrentTarget(IPointerInteractable target, float raycastDistance)
    {
        SetCurrentTarget(target, raycastDistance, 0f, target == null || playerTransform == null);
    }

    private void SetCurrentTarget(IPointerInteractable target, float raycastDistance, float playerDistance, bool inPlayerRange)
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
        EventBus.Publish(new InteractionTargetChangedEvent(target, currentPrompt, currentTargetDistance));
    }

    private void RefreshNearbyHighlights()
    {
        bool canHighlight = EnableNearbyHighlights && playerTransform != null && CanProcessInteraction() &&
            (GameServices.Dialogue == null || !GameServices.Dialogue.IsPlaying) &&
            (GameServices.UI == null || !GameServices.UI.HasOpenPopup);
        bool gateUnlocked = presentationGate == null || presentationGate.IsUnlocked;
        IReadOnlyList<RendererInteractionHighlight> highlights = RendererInteractionHighlight.ActiveHighlights;
        for (int i = highlights.Count - 1; i >= 0; i--)
        {
            RendererInteractionHighlight highlight = highlights[i];
            if (highlight == null)
            {
                continue;
            }

            bool isOpeningGuide = !gateUnlocked && highlight.IsForPuzzle(presentationGate.UnlockPuzzle);
            // Guide the first interaction even before Lolo enters clicking range.
            float highlightRange = isOpeningGuide ? float.PositiveInfinity : PlayerInteractionRange;
            highlight.SetHighlighted(canHighlight &&
                (gateUnlocked || isOpeningGuide) &&
                highlight.CanHighlight(InteractionActor, playerTransform.position, highlightRange, InteractableLayers));
        }
    }

    private void ClearNearbyHighlights()
    {
        IReadOnlyList<RendererInteractionHighlight> highlights = RendererInteractionHighlight.ActiveHighlights;
        for (int i = highlights.Count - 1; i >= 0; i--)
        {
            if (highlights[i] != null)
            {
                highlights[i].SetHighlighted(false);
            }
        }
    }

    private void UpdateCursor()
    {
        SetCursorInteractable(currentTarget != null);
    }

    private void SetCursorInteractable(bool interactable)
    {
        CursorManager cursorManager = GameServices.Cursor;
        if (cursorManager != null)
        {
            cursorManager.SetInteractionAvailable(this, interactable);
        }
    }

    private bool TryGetPointerInteractable(Collider source, out IPointerInteractable interactable)
    {
        MonoBehaviour[] behaviours = source.GetComponentsInParent<MonoBehaviour>();
        for (int i = 0; i < behaviours.Length; i++)
        {
            if (behaviours[i] != null && behaviours[i].isActiveAndEnabled && behaviours[i] is IPointerInteractable candidate)
            {
                interactable = candidate;
                return true;
            }
        }

        interactable = null;
        return false;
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

        ForwardInteractionController forwardInteraction = FindAnyObjectByType<ForwardInteractionController>();
        if (forwardInteraction != null)
        {
            playerTransform = forwardInteraction.transform;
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

    private bool IsTargetInPlayerRange(IPointerInteractable target, out float playerDistance)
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

    private void PublishTooFarFeedback(IPointerInteractable target)
    {
        string message = TooFarMessage;
        if (target == null || string.IsNullOrWhiteSpace(message))
        {
            return;
        }

        lastBlockedMessage = message;
        GameDebugger.Log(message, this);
        EventBus.Publish(new InteractionBlockedEvent(message));
    }

    private bool IsPointerOverUi()
    {
        if (Cursor.lockState == CursorLockMode.Locked)
        {
            return false;
        }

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
    private string GetTargetName(IPointerInteractable target)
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
    private bool EnableNearbyHighlights => settings == null || settings.EnableNearbyHighlights;
    private string TooFarMessage => settings != null ? settings.TooFarMessage : "\uC870\uAE08 \uB354 \uAC00\uAE4C\uC774 \uB2E4\uAC00\uAC00\uC57C \uD560 \uAC83 \uAC19\uC544.";
}
