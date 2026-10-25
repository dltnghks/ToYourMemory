using System;
using UnityEngine;

[Serializable]
public sealed class SoundClipSettings
{
    [SerializeField] private AudioClip clip;
    [SerializeField, Min(0f)] private float startSeconds;
    [SerializeField, Min(0f)] private float endSeconds;
    [SerializeField, Min(0f)] private float fadeInSeconds;
    [SerializeField, Min(0f)] private float fadeOutSeconds;

    public AudioClip Clip => clip;
    public float StartSeconds => startSeconds;
    public float EndSeconds => endSeconds;
    public float FadeInSeconds => fadeInSeconds;
    public float FadeOutSeconds => fadeOutSeconds;
}
