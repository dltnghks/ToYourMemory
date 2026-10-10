using System;
using UnityEngine;

public readonly struct SoundPlaybackSettings
{
    private SoundPlaybackSettings(AudioClip clip, int startSample, int endSample, float fadeInSeconds, float fadeOutSeconds)
    {
        Clip = clip;
        StartSample = startSample;
        EndSample = endSample;
        StartSeconds = (float)startSample / clip.frequency;
        EndSeconds = (float)endSample / clip.frequency;
        FadeInSeconds = fadeInSeconds;
        FadeOutSeconds = fadeOutSeconds;
    }

    public AudioClip Clip { get; }
    public float StartSeconds { get; }
    public float EndSeconds { get; }
    public float DurationSeconds => Clip != null ? (float)(EndSample - StartSample) / Clip.frequency : 0f;
    public float FadeInSeconds { get; }
    public float FadeOutSeconds { get; }
    public int StartSample { get; }
    public int EndSample { get; }
    public bool HasCustomRange => Clip != null && (StartSample > 0 || EndSample < Clip.samples);

    public static SoundPlaybackSettings Resolve(AudioClip clip, SoundClipSettings settings)
    {
        if (clip == null || clip.frequency <= 0 || clip.samples <= 0)
        {
            return default;
        }

        float startSeconds = settings != null ? FiniteOrDefault(settings.StartSeconds, 0f) : 0f;
        float endSeconds = settings != null ? FiniteOrDefault(settings.EndSeconds, 0f) : 0f;
        int startSample = ToSample(startSeconds, clip, 0, clip.samples - 1);
        int endSample = endSeconds <= 0f ? clip.samples : Mathf.Clamp(
            ToSample(endSeconds, clip, 0, clip.samples), startSample + 1, clip.samples);
        float duration = (float)(endSample - startSample) / clip.frequency;
        float fadeIn = settings != null ? Mathf.Clamp(FiniteOrDefault(settings.FadeInSeconds, 0f), 0f, duration) : 0f;
        float fadeOut = settings != null ? Mathf.Clamp(FiniteOrDefault(settings.FadeOutSeconds, 0f), 0f, duration) : 0f;
        return new SoundPlaybackSettings(clip, startSample, endSample, fadeIn, fadeOut);
    }

    public float GetGain(float clipSeconds)
    {
        if (Clip == null || float.IsNaN(clipSeconds) || float.IsInfinity(clipSeconds) ||
            clipSeconds < StartSeconds || clipSeconds >= EndSeconds)
        {
            return 0f;
        }

        float fadeIn = FadeInSeconds > 0f ? Mathf.Clamp01((clipSeconds - StartSeconds) / FadeInSeconds) : 1f;
        float fadeOut = FadeOutSeconds > 0f ? Mathf.Clamp01((EndSeconds - clipSeconds) / FadeOutSeconds) : 1f;
        return fadeIn * fadeOut;
    }

    private static float FiniteOrDefault(float value, float fallback)
    {
        return float.IsNaN(value) || float.IsInfinity(value) ? fallback : value;
    }

    private static int ToSample(float seconds, AudioClip clip, int minimum, int maximum)
    {
        double sample = Math.Round((double)seconds * clip.frequency);
        return (int)Math.Max(minimum, Math.Min(maximum, sample));
    }
}
