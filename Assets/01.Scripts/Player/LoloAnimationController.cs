using System.Collections.Generic;
using StarterAssets;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(Animator))]
public sealed class LoloAnimationController : MonoBehaviour
{
    private static readonly int WalkingId = Animator.StringToHash("iswalking");
    private static readonly int SittingId = Animator.StringToHash("issitting");
    private static readonly int PushingId = Animator.StringToHash("ispushing");
    private static readonly int WalkingStateId = Animator.StringToHash("Armature|Walk");
    private static readonly int PushingStateId = Animator.StringToHash("Armature|Push");

    [SerializeField] private Animator animator;
    [SerializeField] private ThirdPersonController movementController;
    [SerializeField] private StarterAssetsInputs input;
    [SerializeField] private ForwardInteractionController forwardInteraction;
    [SerializeField] private PlayerStateController stateController;
    [SerializeField, Min(0f)] private float idleSitDelaySeconds = 5f;
    [SerializeField] private SoundId footstepSoundId = SoundId.PlayerFootstep;
    [SerializeField, Range(0f, 1f)] private float footstepVolume = 1f;

    private Transform characterTransform;
    private Vector3 lastPosition;
    private float idleTime;
    private readonly List<AnimatorClipInfo> footstepClipInfos = new List<AnimatorClipInfo>();
    private readonly Dictionary<AnimationClip, bool> clipsWithFootstepEvents = new Dictionary<AnimationClip, bool>();
    private int lastFootstepState;
    private int lastFootstepIndex;
    private bool hasFootstepPhase;

    public bool IsSitting { get; private set; }
    public bool IsPushing { get; private set; }

    private void Awake()
    {
        if (animator == null)
        {
            animator = GetComponent<Animator>();
        }

        if (movementController == null)
        {
            movementController = GetComponentInParent<ThirdPersonController>();
        }

        if (input == null)
        {
            input = GetComponentInParent<StarterAssetsInputs>();
        }

        if (forwardInteraction == null)
        {
            forwardInteraction = GetComponentInParent<ForwardInteractionController>();
        }

        if (stateController == null)
        {
            stateController = GetComponentInParent<PlayerStateController>();
        }

        characterTransform = movementController != null ? movementController.transform : transform;
    }

    private void OnEnable()
    {
        lastPosition = characterTransform != null ? characterTransform.position : transform.position;
        idleTime = 0f;
        IsSitting = false;
        IsPushing = false;
        hasFootstepPhase = false;
    }

    private void LateUpdate()
    {
        Vector3 displacement = characterTransform.position - lastPosition;
        lastPosition = characterTransform.position;
        Vector3 velocity = movementController != null ? movementController.Velocity :
            (Time.deltaTime > 0f ? displacement / Time.deltaTime : Vector3.zero);
        Vector3 horizontalVelocity = new Vector3(velocity.x, 0f, velocity.z);
        bool hasMoved = displacement.sqrMagnitude > 0.000001f || velocity.sqrMagnitude > 0.0001f;
        bool isWalking = Time.deltaTime > 0f && horizontalVelocity.sqrMagnitude > 0.01f * 0.01f;
        bool canAnimate = CanAnimateGameplay();
        bool isGrabbing = forwardInteraction != null && forwardInteraction.IsGrabbing;
        bool isGrounded = movementController != null && movementController.Grounded;
        bool hasInput = input != null && (input.move.sqrMagnitude > 0.0001f ||
            input.look.sqrMagnitude > 0.0001f || input.jump || input.sprint);
        bool hasAction = stateController != null &&
            (stateController.HasActionState || stateController.HasLockState);

        IsPushing = canAnimate && isGrounded && isGrabbing &&
            forwardInteraction.IsMovingObject;
        bool canSit = canAnimate && isGrounded && !hasInput && !hasMoved &&
            !isWalking && !isGrabbing && !hasAction;
        idleTime = canSit ? Mathf.Min(idleTime + Time.deltaTime, idleSitDelaySeconds) : 0f;
        IsSitting = canSit && idleTime >= idleSitDelaySeconds;

        animator.SetBool(WalkingId, canAnimate && isWalking && !IsPushing);
        animator.SetBool(SittingId, IsSitting);
        animator.SetBool(PushingId, IsPushing);
        UpdateFootstepAudio(canAnimate && isGrounded && isWalking);
    }

    private void OnDisable()
    {
        idleTime = 0f;
        IsSitting = false;
        IsPushing = false;
        hasFootstepPhase = false;
        if (animator != null && animator.isInitialized)
        {
            animator.SetBool(WalkingId, false);
            animator.SetBool(SittingId, false);
            animator.SetBool(PushingId, false);
        }
    }

    private bool CanAnimateGameplay()
    {
        GameManager manager = GameServices.Manager;
        if (manager != null && manager.CurrentState != GameState.Playing)
        {
            return false;
        }

        DialogueManager dialogue = GameServices.Dialogue;
        UIManager ui = GameServices.UI;
        return (dialogue == null || !dialogue.IsPlaying) && (ui == null || !ui.HasOpenPopup);
    }

    public void OnFootstep(AnimationEvent animationEvent)
    {
        if (animationEvent.animatorClipInfo.weight <= 0.5f || !CanAnimateGameplay() ||
            movementController == null || !movementController.Grounded || Time.deltaTime <= 0f)
        {
            return;
        }

        PlayFootstep();
    }

    private void UpdateFootstepAudio(bool isWalking)
    {
        if (!isWalking || !animator.isInitialized)
        {
            hasFootstepPhase = false;
            return;
        }

        AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
        if ((state.shortNameHash != WalkingStateId && state.shortNameHash != PushingStateId) ||
            HasFootstepEvents())
        {
            hasFootstepPhase = false;
            return;
        }

        // Lolo's imported walk/push clips have no animation events; use their two-step loop.
        int stepIndex = Mathf.FloorToInt(state.normalizedTime * 2f);
        if (!hasFootstepPhase || lastFootstepState != state.fullPathHash || stepIndex < lastFootstepIndex)
        {
            hasFootstepPhase = true;
            lastFootstepState = state.fullPathHash;
            lastFootstepIndex = stepIndex;
            return;
        }

        if (stepIndex > lastFootstepIndex)
        {
            PlayFootstep();
            lastFootstepIndex = stepIndex;
        }
    }

    private bool HasFootstepEvents()
    {
        animator.GetCurrentAnimatorClipInfo(0, footstepClipInfos);
        for (int i = 0; i < footstepClipInfos.Count; i++)
        {
            AnimationClip clip = footstepClipInfos[i].clip;
            if (clip == null)
            {
                continue;
            }
            if (!clipsWithFootstepEvents.TryGetValue(clip, out bool hasEvents))
            {
                AnimationEvent[] events = clip.events;
                for (int j = 0; j < events.Length; j++)
                {
                    if (events[j].functionName == nameof(OnFootstep))
                    {
                        hasEvents = true;
                        break;
                    }
                }
                clipsWithFootstepEvents.Add(clip, hasEvents);
            }
            if (hasEvents)
            {
                return true;
            }
        }
        return false;
    }

    private void PlayFootstep()
    {
        AudioManager audioManager = GameServices.Audio;
        if (footstepSoundId == SoundId.None || audioManager == null)
        {
            return;
        }

        audioManager.PlayAt(footstepSoundId, transform.position, footstepVolume);
    }
}
