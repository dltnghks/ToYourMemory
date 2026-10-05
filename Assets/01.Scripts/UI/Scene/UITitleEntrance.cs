using System;
using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class UITitleEntrance : MonoBehaviour
{
    [SerializeField] private RectTransform referenceRect;
    [SerializeField] private List<EntranceElement> elements = new List<EntranceElement>();

    private Sequence activeSequence;
    private Coroutine pendingPlay;
    private bool hasRestingPose;

    public bool IsPlaying => activeSequence != null && activeSequence.IsActive();

    private void OnEnable()
    {
        CacheRestingPose();
        foreach (EntranceElement element in elements)
        {
            if (element.Visibility != null)
            {
                element.Visibility.alpha = 0f;
            }
        }

        pendingPlay = StartCoroutine(PlayAfterLayout());
    }

    private IEnumerator PlayAfterLayout()
    {
        yield return null;
        pendingPlay = null;
        Play();
    }

    private void OnDisable()
    {
        Stop();
        RestoreRestingPose();
    }

    private void OnDestroy()
    {
        Stop();
    }

    [ContextMenu("Replay Entrance")]
    public void Play()
    {
        if (!Application.isPlaying)
        {
            return;
        }

        Stop();
        CacheRestingPose();
        RestoreRestingPose();
        Canvas.ForceUpdateCanvases();
        Vector2 scale = referenceRect != null
            ? new Vector2(referenceRect.rect.width / 1920f, referenceRect.rect.height / 1080f)
            : Vector2.one;

        Sequence sequence = DOTween.Sequence().SetUpdate(true).SetLink(gameObject, LinkBehaviour.KillOnDisable);
        foreach (EntranceElement element in elements)
        {
            if (element.Target == null)
            {
                continue;
            }

            element.Target.anchoredPosition = element.RestingPosition + Vector2.Scale(element.EntryOffset, scale);
            if (element.Visibility != null)
            {
                element.Visibility.alpha = 0f;
                sequence.InsertCallback(element.Delay, () => element.Visibility.alpha = 1f);
            }

            sequence.Insert(element.Delay, element.Target.DOAnchorPos(element.RestingPosition, element.Duration).SetEase(Ease.OutCubic));
        }

        sequence.OnComplete(() =>
        {
            if (activeSequence == sequence)
            {
                activeSequence = null;
            }
        });
        activeSequence = sequence;
    }

    public void CompleteImmediately()
    {
        Stop();
        RestoreRestingPose();
    }

    private void Stop()
    {
        if (pendingPlay != null)
        {
            StopCoroutine(pendingPlay);
            pendingPlay = null;
        }

        if (activeSequence != null)
        {
            activeSequence.Kill();
            activeSequence = null;
        }
    }

    private void CacheRestingPose()
    {
        if (hasRestingPose)
        {
            return;
        }

        foreach (EntranceElement element in elements)
        {
            if (element.Target != null)
            {
                element.RestingPosition = element.Target.anchoredPosition;
            }
        }

        hasRestingPose = true;
    }

    private void RestoreRestingPose()
    {
        foreach (EntranceElement element in elements)
        {
            if (element.Target != null)
            {
                element.Target.anchoredPosition = element.RestingPosition;
            }

            if (element.Visibility != null)
            {
                element.Visibility.alpha = 1f;
            }
        }
    }

    [Serializable]
    public sealed class EntranceElement
    {
        [SerializeField] private RectTransform target;
        [SerializeField] private CanvasGroup visibility;
        [SerializeField] private Vector2 entryOffset;
        [SerializeField, Min(0f)] private float delay = 1f;
        [SerializeField, Min(0.01f)] private float duration = 0.65f;

        public RectTransform Target => target;
        public CanvasGroup Visibility => visibility;
        public Vector2 EntryOffset => entryOffset;
        public float Delay => delay;
        public float Duration => duration;
        public Vector2 RestingPosition { get; set; }
    }
}
