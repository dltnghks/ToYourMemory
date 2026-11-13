using StarterAssets;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(Animator))]
[RequireComponent(typeof(ThirdPersonController))]
public sealed class StarterAssetsAnimationController : MonoBehaviour
{
    private static readonly int SpeedId = Animator.StringToHash("Speed");
    private static readonly int GroundedId = Animator.StringToHash("Grounded");
    private static readonly int JumpId = Animator.StringToHash("Jump");
    private static readonly int FreeFallId = Animator.StringToHash("FreeFall");
    private static readonly int MotionSpeedId = Animator.StringToHash("MotionSpeed");

    [SerializeField] private SoundId footstepSoundId = SoundId.PlayerFootstep;
    [SerializeField] private SoundId landingSoundId = SoundId.PlayerLand;
    [SerializeField, Range(0f, 1f)] private float volume = 1f;

    private Animator animator;
    private ThirdPersonController movement;
    private CharacterController character;
    private float animationBlend;
    private float fallTimeout;

    private void Awake()
    {
        animator = GetComponent<Animator>();
        movement = GetComponent<ThirdPersonController>();
        character = GetComponent<CharacterController>();
        fallTimeout = movement.FallTimeout;
    }

    private void LateUpdate()
    {
        if (movement.Grounded)
        {
            fallTimeout = movement.FallTimeout;
        }
        else if (fallTimeout >= 0f)
        {
            fallTimeout -= Time.deltaTime;
        }

        animationBlend = movement.IsMovementBlocked ? 0f :
            Mathf.Lerp(animationBlend, movement.RequestedMoveSpeed, Time.deltaTime * movement.SpeedChangeRate);
        if (animationBlend < 0.01f)
        {
            animationBlend = 0f;
        }

        animator.SetFloat(SpeedId, animationBlend);
        animator.SetFloat(MotionSpeedId, movement.InputMagnitude);
        animator.SetBool(GroundedId, movement.Grounded);
        animator.SetBool(JumpId, movement.IsJumping);
        animator.SetBool(FreeFallId, !movement.Grounded && fallTimeout < 0f);
    }

    public void OnFootstep(AnimationEvent animationEvent)
    {
        PlaySound(animationEvent, footstepSoundId);
    }

    public void OnLand(AnimationEvent animationEvent)
    {
        PlaySound(animationEvent, landingSoundId);
    }

    private void PlaySound(AnimationEvent animationEvent, SoundId soundId)
    {
        if (animationEvent.animatorClipInfo.weight > 0.5f && soundId != SoundId.None)
        {
            MovementMotor motor = movement.Motor;
            Vector3 center = motor != null && motor.Controlled ? motor.CapsuleCenter : character.center;
            GameServices.Audio?.PlayAt(soundId, transform.TransformPoint(center), volume);
        }
    }
}
