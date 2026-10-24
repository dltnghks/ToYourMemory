using DG.Tweening;
using TMPro;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class HintChecklistItem : MonoBehaviour
{
    [SerializeField] private TMP_Text label;
    [SerializeField] private GameObject checkmark;
    [SerializeField] private HintCheckmarkStroke checkmarkStroke;
    [SerializeField] private SoundId checkSoundId = SoundId.UiHintCheck;

    private Tween completionTween;
    private Tween emphasisTween;
    private Vector3 labelRestingScale;
    private bool hasLabelRestingScale;

    private void OnDisable()
    {
        StopCompletionAnimation();
    }

    public void SetContent(string text, bool completed)
    {
        StopCompletionAnimation();
        if (label != null)
        {
            label.text = text;
        }

        if (checkmark != null)
        {
            checkmark.SetActive(completed);
        }
    }

    public void AnimateCompletion(float duration)
    {
        StopCompletionAnimation();
        if (checkmark == null)
        {
            return;
        }

        checkmark.SetActive(true);
        if (label != null && duration > 0f)
        {
            if (!hasLabelRestingScale)
            {
                labelRestingScale = label.rectTransform.localScale;
                hasLabelRestingScale = true;
            }
            emphasisTween = label.rectTransform.DOPunchScale(labelRestingScale * 0.06f, duration, 1, 0.3f)
                .SetUpdate(true)
                .SetLink(gameObject, LinkBehaviour.KillOnDisable)
                .OnComplete(() => emphasisTween = null);
        }
        if (Application.isPlaying && checkSoundId != SoundId.None)
        {
            GameServices.Audio?.Play(checkSoundId);
        }
        if (checkmarkStroke == null)
        {
            checkmarkStroke = checkmark.GetComponent<HintCheckmarkStroke>();
        }
        if (checkmarkStroke == null || duration <= 0f)
        {
            return;
        }

        checkmarkStroke.Progress = 0f;
        completionTween = DOTween.Sequence()
            .Append(DOTween.To(() => checkmarkStroke.Progress, value => checkmarkStroke.Progress = value,
                checkmarkStroke.CornerProgress, duration * 0.35f).SetEase(Ease.InOutSine))
            .AppendInterval(duration * 0.08f)
            .Append(DOTween.To(() => checkmarkStroke.Progress, value => checkmarkStroke.Progress = value,
                1f, duration * 0.57f).SetEase(Ease.OutSine))
            .SetUpdate(true)
            .SetLink(gameObject, LinkBehaviour.KillOnDisable)
            .OnComplete(() => completionTween = null);
    }

    public void StopCompletionAnimation()
    {
        completionTween?.Kill();
        completionTween = null;
        emphasisTween?.Kill();
        emphasisTween = null;
        if (label != null && hasLabelRestingScale)
        {
            label.rectTransform.localScale = labelRestingScale;
        }
        if (checkmarkStroke != null)
        {
            checkmarkStroke.Progress = 1f;
        }
    }
}
