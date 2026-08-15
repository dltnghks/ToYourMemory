using System;
using UnityEngine;

[Serializable]
public sealed class AudioSettingsData
{
    [SerializeField] private float masterVolume = 1f;
    [SerializeField] private float bgmVolume = 1f;
    [SerializeField] private float sfxVolume = 1f;
    [SerializeField] private float ambienceVolume = 1f;

    public float MasterVolume
    {
        get => masterVolume;
        set => masterVolume = Mathf.Clamp01(value);
    }

    public float BgmVolume
    {
        get => bgmVolume;
        set => bgmVolume = Mathf.Clamp01(value);
    }

    public float SfxVolume
    {
        get => sfxVolume;
        set => sfxVolume = Mathf.Clamp01(value);
    }

    public float AmbienceVolume
    {
        get => ambienceVolume;
        set => ambienceVolume = Mathf.Clamp01(value);
    }
}
