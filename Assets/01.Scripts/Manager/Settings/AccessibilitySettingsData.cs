using System;
using UnityEngine;

[Serializable]
public sealed class AccessibilitySettingsData
{
    [SerializeField] private bool subtitles = true;
    [SerializeField] private FontSizeLevel fontSize = FontSizeLevel.Normal;
    [SerializeField] private bool soundEffectVisualization;
    [SerializeField] private float screenShake = 1f;
    [SerializeField] private bool reduceFlashingEffects;
    [SerializeField] private ColorVisionMode colorVision = ColorVisionMode.Off;

    public bool Subtitles
    {
        get => subtitles;
        set => subtitles = value;
    }

    public FontSizeLevel FontSize
    {
        get => fontSize;
        set => fontSize = value;
    }

    public bool SoundEffectVisualization
    {
        get => soundEffectVisualization;
        set => soundEffectVisualization = value;
    }

    public float ScreenShake
    {
        get => screenShake;
        set => screenShake = Mathf.Clamp01(value);
    }

    public bool ReduceFlashingEffects
    {
        get => reduceFlashingEffects;
        set => reduceFlashingEffects = value;
    }

    public ColorVisionMode ColorVision
    {
        get => colorVision;
        set => colorVision = value;
    }
}
