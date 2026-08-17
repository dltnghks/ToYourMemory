using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class PuzzleItemUseAnimator : MonoBehaviour
{
    private Coroutine animationRoutine;
    private PlayableGraph animationGraph;

    public void Play(Image image, AnimationClip animationClip, Action completed)
    {
        Stop();

        if (image == null ||
            !image.gameObject.activeInHierarchy ||
            animationClip == null ||
            animationClip.length <= 0f)
        {
            completed?.Invoke();
            return;
        }

        animationRoutine = StartCoroutine(PlayRoutine(image, animationClip, completed));
    }

    public void Stop()
    {
        if (animationRoutine != null)
        {
            StopCoroutine(animationRoutine);
            animationRoutine = null;
        }

        DestroyAnimationGraph();
    }

    private IEnumerator PlayRoutine(
        Image image,
        AnimationClip animationClip,
        Action completed)
    {
        PlayAnimationClip(image, animationClip);

        float elapsed = 0f;
        while (elapsed < animationClip.length)
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        DestroyAnimationGraph();
        animationRoutine = null;
        completed?.Invoke();
    }

    private void PlayAnimationClip(Image image, AnimationClip animationClip)
    {
        Animator animator = image.GetComponent<Animator>();
        if (animator == null)
        {
            animator = image.gameObject.AddComponent<Animator>();
        }

        animator.enabled = true;
        animationGraph = PlayableGraph.Create("PuzzleItemUseAnimation");
        animationGraph.SetTimeUpdateMode(DirectorUpdateMode.UnscaledGameTime);

        AnimationPlayableOutput output = AnimationPlayableOutput.Create(
            animationGraph,
            "ItemUseAnimation",
            animator);
        AnimationClipPlayable clipPlayable = AnimationClipPlayable.Create(animationGraph, animationClip);
        output.SetSourcePlayable(clipPlayable);
        animationGraph.Play();
    }

    private void DestroyAnimationGraph()
    {
        if (animationGraph.IsValid())
        {
            animationGraph.Destroy();
        }

        animationGraph = default;
    }

    private void OnDestroy()
    {
        Stop();
    }
}