using System;
using UnityEngine;

[Serializable]
public sealed class SettingsData
{
    [SerializeField] private GameSettingsData game = new GameSettingsData();
    [SerializeField] private GraphicsSettingsData graphics = new GraphicsSettingsData();
    [SerializeField] private AudioSettingsData audio = new AudioSettingsData();
    [SerializeField] private ControlSettingsData control = new ControlSettingsData();
    [SerializeField] private AccessibilitySettingsData accessibility = new AccessibilitySettingsData();

    public GameSettingsData Game => game;
    public GraphicsSettingsData Graphics => graphics;
    public AudioSettingsData Audio => audio;
    public ControlSettingsData Control => control;
    public AccessibilitySettingsData Accessibility => accessibility;

    public static SettingsData CreateDefault()
    {
        SettingsData settings = new SettingsData();
        settings.Sanitize();
        return settings;
    }

    public SettingsData Clone()
    {
        SettingsData clone = new SettingsData();
        JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(this), clone);
        clone.Sanitize();
        return clone;
    }

    public void Sanitize()
    {
        if (game == null)
        {
            game = new GameSettingsData();
        }

        if (graphics == null)
        {
            graphics = new GraphicsSettingsData();
        }

        if (audio == null)
        {
            audio = new AudioSettingsData();
        }

        if (control == null)
        {
            control = new ControlSettingsData();
        }

        if (accessibility == null)
        {
            accessibility = new AccessibilitySettingsData();
        }

        game.Language = game.Language;
        graphics.ResolutionWidth = graphics.ResolutionWidth;
        graphics.ResolutionHeight = graphics.ResolutionHeight;
        graphics.Brightness = graphics.Brightness;
        graphics.QualityLevel = graphics.QualityLevel;
        if (!Enum.IsDefined(typeof(GameScreenMode), graphics.ScreenMode))
        {
            graphics.ScreenMode = GameScreenMode.Fullscreen;
        }
        if (!Enum.IsDefined(typeof(FrameRateLimit), graphics.FrameRateLimit))
        {
            graphics.FrameRateLimit = FrameRateLimit.Fps60;
        }
        if (!Enum.IsDefined(typeof(DialogueSpeed), game.DialogueSpeed))
        {
            game.DialogueSpeed = DialogueSpeed.Normal;
        }
        if (!Enum.IsDefined(typeof(FontSizeLevel), accessibility.FontSize))
        {
            accessibility.FontSize = FontSizeLevel.Normal;
        }
        audio.MasterVolume = audio.MasterVolume;
        audio.BgmVolume = audio.BgmVolume;
        audio.SfxVolume = audio.SfxVolume;
        audio.AmbienceVolume = audio.AmbienceVolume;
        control.MouseSensitivity = control.MouseSensitivity;
        control.CameraZoomSpeed = control.CameraZoomSpeed;
        control.ControllerSensitivity = control.ControllerSensitivity;
        control.ControllerPreset = control.ControllerPreset;
        control.EnsureDefaultBindings();
        accessibility.ScreenShake = accessibility.ScreenShake;
    }
}
