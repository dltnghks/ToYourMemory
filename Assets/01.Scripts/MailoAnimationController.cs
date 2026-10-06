using StarterAssets;
using UnityEngine;

public class MailoAnimationController : MonoBehaviour
{
    [SerializeField] private SoundId footstepSoundId = SoundId.PlayerFootstep;
    [SerializeField, Range(0f, 1f)] private float footstepVolume = 1f;

    private Animator animator;
    private Vector3 lastPosition;
    private ThirdPersonController movementController;

    void Start()
    {
        animator = GetComponent<Animator>();
        movementController = GetComponentInParent<ThirdPersonController>();
        lastPosition = transform.position;
    }

    void Update()
    {
        Vector3 currentPosition = transform.position;

        bool isMoving = Vector3.Distance(currentPosition, lastPosition) > 0.001f;

        animator.SetBool("iswalking", isMoving && CanPlayFootsteps());

        lastPosition = currentPosition;
    }

    public void OnFootstep(AnimationEvent animationEvent)
    {
        if (animationEvent.animatorClipInfo.weight <= 0.5f || !CanPlayFootsteps())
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

    private bool CanPlayFootsteps()
    {
        GameManager manager = GameServices.Manager;
        DialogueManager dialogue = GameServices.Dialogue;
        UIManager ui = GameServices.UI;
        return Time.deltaTime > 0f &&
            (manager == null || manager.CurrentState == GameState.Playing) &&
            (movementController == null || (movementController.Grounded && !movementController.IsRespawning)) &&
            (dialogue == null || !dialogue.IsPlaying) && (ui == null || !ui.HasOpenPopup);
    }
}
