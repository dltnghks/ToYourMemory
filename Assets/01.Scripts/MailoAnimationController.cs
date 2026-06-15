using UnityEngine;

public class MailoAnimationController : MonoBehaviour
{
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
}