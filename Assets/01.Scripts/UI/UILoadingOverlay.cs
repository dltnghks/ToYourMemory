using DG.Tweening;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class UILoadingOverlay : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private UnityEngine.UI.Image animationImage;

    [Header("Animation")]
    [SerializeField] private Sprite[] animationFrames;
    [SerializeField, Min(0.01f)] private float frameDuration = 0.12f;

    private Sequence frameSequence;

    public bool IsVisible => gameObject.activeSelf;

    private void Awake()
    {
        if (canvasGroup == null)
        {
            canvasGroup = GetComponent<CanvasGroup>();
        }

        SetVisible(false);
    }

    private void OnDisable()
    {
        StopAnimation();
    }

    private void OnDestroy()
    {
        StopAnimation();
    }

    public void Show()
    {
        SetVisible(true);
        StartAnimation();
    }

    public void Hide()
    {
        StopAnimation();
        SetVisible(false);
    }

    private void StartAnimation()
    {
        StopAnimation();

        if (animationImage == null || animationFrames == null || animationFrames.Length == 0)
        {
            Debug.LogError("Loading overlay animation is not configured.", this);
            return;
        }

        SetFrame(0);

        frameSequence = DOTween.Sequence()
            .SetUpdate(true)
            .SetLink(gameObject, LinkBehaviour.KillOnDisable);

        for (int i = 1; i < animationFrames.Length; i++)
        {
            int frameIndex = i;
            frameSequence.AppendInterval(frameDuration);
            frameSequence.AppendCallback(() => SetFrame(frameIndex));
        }

        frameSequence.AppendInterval(frameDuration);
        frameSequence.AppendCallback(() => SetFrame(0));
        frameSequence.SetLoops(-1, LoopType.Restart);
    }

    private void StopAnimation()
    {
        if (frameSequence == null)
        {
            return;
        }

        frameSequence.Kill();
        frameSequence = null;
    }

    private void SetFrame(int frameIndex)
    {
        if (animationImage == null || animationFrames == null || frameIndex < 0 || frameIndex >= animationFrames.Length)
        {
            return;
        }

        animationImage.sprite = animationFrames[frameIndex];
    }

    private void SetVisible(bool visible)
    {
        gameObject.SetActive(visible);

        if (canvasGroup == null)
        {
            return;
        }

        canvasGroup.alpha = visible ? 1f : 0f;
        canvasGroup.interactable = false;
        canvasGroup.blocksRaycasts = visible;
    }
}
