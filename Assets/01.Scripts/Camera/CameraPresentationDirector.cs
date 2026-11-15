using System;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class CameraPresentationDirector : MonoBehaviour
{
    [SerializeField] private CameraFocusPresentation focusCamera;
    [SerializeField] private Transform player;
    [SerializeField] private Transform sebastian;
    [SerializeField] private DialogueGroupAsset[] featuredDialogues = new DialogueGroupAsset[0];
    [SerializeField, Min(0.05f)] private float blendInDuration = 0.45f;
    [SerializeField, Min(0.05f)] private float blendOutDuration = 0.35f;

    [Header("Sebastian Dialogue Camera")]
    [Tooltip("Optional camera or pose Transform. Uses its position and rotation instead of automatic dialogue framing. A Camera component also supplies its field of view; keep that Camera disabled.")]
    [SerializeField] private Transform dialogueCameraPose;
    [Tooltip("Optional look-at target for the dialogue camera pose. Leave empty to use the pose's forward direction.")]
    [SerializeField] private Transform dialogueFocusTarget;
    [Tooltip("Field of view for automatic framing or a pose without a Camera component.")]
    [SerializeField, Range(1f, 179f)] private float dialogueFieldOfView = 48f;

    private readonly HashSet<DialogueGroupAsset> seenDialogues = new HashSet<DialogueGroupAsset>();
    private UnityEngine.Object owner;
    private Action onFocused;
    private Transform dialogueTarget;
    private GameManager lockedManager;
    private bool ownsGameState;
    private bool returning;
    private float elapsed;
    private float holdDuration;
    private float returnStartWeight;
    private int dialogueSession;
    private bool focused;
    private bool presenting;

    public bool IsPresenting => presenting;

    private void OnEnable()
    {
        EventBus.Subscribe<DialogueStartedEvent>(HandleDialogueStarted);
        EventBus.Subscribe<DialogueEndedEvent>(HandleDialogueEnded);
    }

    private void OnDisable()
    {
        EventBus.Unsubscribe<DialogueStartedEvent>(HandleDialogueStarted);
        EventBus.Unsubscribe<DialogueEndedEvent>(HandleDialogueEnded);
        CancelImmediately();
    }

    private void Update()
    {
        if (focusCamera == null || !focusCamera.isActiveAndEnabled)
        {
            CancelImmediately();
            return;
        }

        if ((presenting && (owner == null || focusCamera.FocusTarget == null)) ||
            (GameServices.SceneFlow != null && GameServices.SceneFlow.IsTransitioning))
        {
            CancelImmediately();
            return;
        }

        GameManager game = GameServices.Manager;
        if (game != null && game.IsPaused && (GameServices.Dialogue == null || !GameServices.Dialogue.IsPlaying))
        {
            return;
        }

        Tick(Time.unscaledDeltaTime);
    }

    public bool TryFocus(UnityEngine.Object requester, Vector3 position, Transform target, float fieldOfView,
        float holdSeconds = -1f, Action whenFocused = null, Transform ignoreRoot = null, Vector3? cameraUp = null)
    {
        if (!isActiveAndEnabled || requester == null || focusCamera == null || !focusCamera.isActiveAndEnabled ||
            target == null || IsPresenting || (position - target.position).sqrMagnitude < 0.0001f)
        {
            return false;
        }

        owner = requester;
        presenting = true;
        onFocused = whenFocused;
        holdDuration = holdSeconds;
        elapsed = 0f;
        focused = false;
        returning = false;
        focusCamera.Position = position;
        focusCamera.FocusTarget = target;
        focusCamera.UpDirection = cameraUp ?? Vector3.up;
        focusCamera.IgnoreRoot = ignoreRoot;
        focusCamera.FieldOfView = Mathf.Clamp(fieldOfView, 1f, 179f);
        focusCamera.Weight = 0f;
        LockGameplay();
        return true;
    }

    public bool IsOwnedBy(UnityEngine.Object requester)
    {
        return IsPresenting && owner == requester;
    }

    public void ReturnToGameplay(UnityEngine.Object requester)
    {
        if (!IsOwnedBy(requester) || returning)
        {
            return;
        }

        onFocused = null;
        returning = true;
        elapsed = 0f;
        returnStartWeight = focusCamera.Weight;
        LockGameplay();
    }

    public void ReturnToGameplayForPuzzleTransition(UnityEngine.Object requester)
    {
        ReturnToGameplay(requester);
        if (IsOwnedBy(requester) && returning &&
            (lockedManager == null || lockedManager.CurrentState != GameState.Paused))
        {
            // The next puzzle needs to capture the gameplay state while the blend continues.
            ReleaseGameplay();
        }
    }

    public void Cancel(UnityEngine.Object requester)
    {
        if (IsOwnedBy(requester))
        {
            CancelImmediately();
        }
    }

    private void Tick(float deltaTime)
    {
        if (!IsPresenting)
        {
            return;
        }

        elapsed += Mathf.Max(0f, deltaTime);
        if (returning)
        {
            float progress = Mathf.Clamp01(elapsed / Mathf.Max(0.05f, blendOutDuration));
            focusCamera.Weight = returnStartWeight * (1f - Mathf.SmoothStep(0f, 1f, progress));
            if (progress >= 1f)
            {
                CancelImmediately();
            }
            return;
        }

        if (!focused)
        {
            float progress = Mathf.Clamp01(elapsed / Mathf.Max(0.05f, blendInDuration));
            focusCamera.Weight = Mathf.SmoothStep(0f, 1f, progress);
            if (progress >= 1f)
            {
                focused = true;
                elapsed = 0f;
                Action callback = onFocused;
                onFocused = null;
                if (callback != null)
                {
                    // The puzzle must capture Playing, not our temporary Cutscene state.
                    ReleaseGameplay();
                    callback.Invoke();
                }
            }
        }
        else if (holdDuration >= 0f && elapsed >= holdDuration)
        {
            ReturnToGameplay(owner);
        }
    }

    private void LockGameplay()
    {
        GameManager game = GameServices.Manager;
        if (!ownsGameState && game != null && game.CurrentState == GameState.Playing)
        {
            lockedManager = game;
            ownsGameState = true;
            game.SetState(GameState.Cutscene);
        }
    }

    private void ReleaseGameplay()
    {
        if (ownsGameState && lockedManager != null && lockedManager.CurrentState == GameState.Cutscene)
        {
            lockedManager.SetState(GameState.Playing);
        }
        ownsGameState = false;
        lockedManager = null;
    }

    private void CancelImmediately()
    {
        if (focusCamera != null)
        {
            focusCamera.Weight = 0f;
            focusCamera.FocusTarget = null;
            focusCamera.IgnoreRoot = null;
        }
        owner = null;
        presenting = false;
        onFocused = null;
        dialogueSession = 0;
        ReleaseGameplay();
    }

    private void HandleDialogueStarted(DialogueStartedEvent eventData)
    {
        // Any dialogue preempts a pending puzzle preview, including non-featured tutorials.
        CancelImmediately();
        if (sebastian == null || !sebastian.gameObject.activeInHierarchy || eventData.Group == null ||
            Array.IndexOf(featuredDialogues, eventData.Group) < 0 || seenDialogues.Contains(eventData.Group))
        {
            return;
        }

        if (dialogueCameraPose != null)
        {
            Transform target = dialogueFocusTarget;
            if (target == null)
            {
                target = GetDialogueTarget();
                // Keep obstruction checks long enough to cover the dialogue subject.
                float focusDistance = Mathf.Max(1f, Vector3.Distance(dialogueCameraPose.position,
                    sebastian.position + Vector3.up * 0.12f));
                target.position = dialogueCameraPose.position + dialogueCameraPose.forward * focusDistance;
            }

            Camera authoredCamera = dialogueCameraPose.GetComponent<Camera>();
            float fieldOfView = authoredCamera != null ? authoredCamera.fieldOfView : dialogueFieldOfView;
            if (TryFocus(this, dialogueCameraPose.position, target, fieldOfView,
                ignoreRoot: transform, cameraUp: dialogueCameraPose.up))
            {
                dialogueSession = eventData.SessionId;
                seenDialogues.Add(eventData.Group);
            }
            return;
        }

        Vector3 focus = sebastian.position + Vector3.up * 0.12f;
        float distance = 1.25f;
        if (player != null && Vector3.Distance(player.position, sebastian.position) < 1.5f)
        {
            Vector3 playerFocus = player.position + Vector3.up * 0.2f;
            focus = Vector3.Lerp(focus, playerFocus, 0.4f);
            distance = Mathf.Max(distance, Vector3.Distance(playerFocus, sebastian.position) * 1.5f);
        }
        Transform automaticTarget = GetDialogueTarget();
        automaticTarget.position = focus;
        // This side of Sebastian faces the room, rather than the wall behind him.
        Vector3 position = focus + transform.TransformDirection(new Vector3(1f, 0.25f, 0.45f).normalized) * distance;
        if (TryFocus(this, position, automaticTarget, dialogueFieldOfView, ignoreRoot: transform))
        {
            dialogueSession = eventData.SessionId;
            seenDialogues.Add(eventData.Group);
        }
    }

    private Transform GetDialogueTarget()
    {
        if (dialogueTarget == null)
        {
            dialogueTarget = new GameObject("DialogueCameraFocus").transform;
            dialogueTarget.SetParent(transform, false);
        }
        return dialogueTarget;
    }

    private void HandleDialogueEnded(DialogueEndedEvent eventData)
    {
        if (dialogueSession == 0 || eventData.SessionId != dialogueSession)
        {
            return;
        }

        dialogueSession = 0;
        if (eventData.Reason == DialogueEndReason.Completed)
        {
            ReturnToGameplay(this);
        }
        else
        {
            CancelImmediately();
        }
    }
}
