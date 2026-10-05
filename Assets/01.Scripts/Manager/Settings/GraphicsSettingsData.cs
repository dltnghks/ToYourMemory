using System;
using UnityEngine;

[Serializable]
public sealed class GraphicsSettingsData
{
    [SerializeField] private GameScreenMode screenMode = GameScreenMode.Fullscreen;
    [SerializeField] private int resolutionWidth = 1920;
    [SerializeField] private int resolutionHeight = 1080;
    [SerializeField] private float brightness = 1f;
    [SerializeField] private FrameRateLimit frameRateLimit = FrameRateLimit.Fps60;
    [SerializeField] private bool vSync = true;
    [SerializeField] private int qualityLevel = (int)GraphicsQualityLevel.Medium;
    [SerializeField] private GraphicsQualityLevel shadowQuality = GraphicsQualityLevel.High;
    [SerializeField] private GraphicsQualityLevel particleQuality = GraphicsQualityLevel.High;

    public GameScreenMode ScreenMode
    {
        get => screenMode;
        set => screenMode = value;
    }

    public int ResolutionWidth
    {
        get => resolutionWidth;
        set => resolutionWidth = Mathf.Max(1, value);
    }

    public int ResolutionHeight
    {
        get => resolutionHeight;
        set => resolutionHeight = Mathf.Max(1, value);
    }

    public float Brightness
    {
        get => brightness;
        set => brightness = Mathf.Clamp01(value);
    }

    public FrameRateLimit FrameRateLimit
    {
        get => frameRateLimit;
        set => frameRateLimit = value;
    }

    public bool VSync
    {
        get => vSync;
        set => vSync = value;
    }

    public int QualityLevel
    {
        get => qualityLevel;
        set => qualityLevel = Mathf.Clamp(value, -1, (int)GraphicsQualityLevel.High);
    }

    public GraphicsQualityLevel ShadowQuality
    {
        get => shadowQuality;
        set => shadowQuality = value;
    }

    public GraphicsQualityLevel ParticleQuality
    {
        get => particleQuality;
        set => particleQuality = value;
    }
}
