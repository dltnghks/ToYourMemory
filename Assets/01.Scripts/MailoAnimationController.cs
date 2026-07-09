using UnityEngine;

public class MailoAnimationController : MonoBehaviour
{
    [SerializeField] private SoundId footstepSoundId = SoundId.PlayerFootstep;
    [SerializeField, Range(0f, 1f)] private float footstepVolume = 1f;

    private Animator animator;
    private Vector3 lastPosition;

    void Start()
    {
        animator = GetComponent<Animator>();
        lastPosition = transform.position;
    }

    void Update()
    {
        Vector3 currentPosition = transform.position;

        bool isMoving = Vector3.Distance(currentPosition, lastPosition) > 0.001f;

        animator.SetBool("iswalking", isMoving);

        lastPosition = currentPosition;
    }

    public void OnFootstep(AnimationEvent animationEvent)
    {
        if (animationEvent.animatorClipInfo.weight <= 0.5f)
        {
            return;
        }

        if (footstepSoundId == SoundId.None || GameManager.Instance == null || GameManager.Instance.Audio == null)
        {
            return;
        }

        GameManager.Instance.Audio.PlayAt(footstepSoundId, transform.position, footstepVolume);
    }
}
