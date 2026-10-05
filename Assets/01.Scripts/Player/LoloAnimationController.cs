using StarterAssets;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(Animator))]
public sealed class LoloAnimationController : MonoBehaviour
{
    private static readonly int WalkingId = Animator.StringToHash("iswalking");
    private static readonly int SittingId = Animator.StringToHash("issitting");
    private static readonly int PushingId = Animator.StringToHash("ispushing");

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
    }

    private void LateUpdate()
    {
        Vector3 displacement = characterTransform.position - lastPosition;
        lastPosition = characterTransform.position;
        Vector3 horizontalDisplacement = new Vector3(displacement.x, 0f, displacement.z);
        bool hasMoved = displacement.sqrMagnitude > 0.000001f;
        bool isWalking = Time.deltaTime > 0f && horizontalDisplacement.sqrMagnitude >
            0.01f * 0.01f * Time.deltaTime * Time.deltaTime;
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
    }

    private void OnDisable()
    {
        idleTime = 0f;
        IsSitting = false;
        IsPushing = false;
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

        if (movementController != null && movementController.IsRespawning)
        {
            return false;
        }

        DialogueManager dialogue = GameServices.Dialogue;
        UIManager ui = GameServices.UI;
        return (dialogue == null || !dialogue.IsPlaying) && (ui == null || !ui.HasOpenPopup);
    }

    public void OnFootstep(AnimationEvent animationEvent)
    {
        if (animationEvent.animatorClipInfo.weight <= 0.5f)
        {
            return;
        }

        AudioManager audioManager = GameServices.Audio;
        if (footstepSoundId == SoundId.None || audioManager == null)
        {
            return;
        }

        audioManager.PlayAt(footstepSoundId, transform.position, footstepVolume);
    }
}
