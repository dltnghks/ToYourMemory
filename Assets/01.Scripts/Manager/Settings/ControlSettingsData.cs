using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public sealed class ControlSettingsData
{
    [SerializeField] private float mouseSensitivity = 1f;
    [SerializeField] private float cameraZoomSpeed = 1f;
    [SerializeField] private float controllerSensitivity = 1f;
    [SerializeField] private string controllerPreset = "default";
    [SerializeField] private List<KeyBindingData> keyBindings = new List<KeyBindingData>();

    public float MouseSensitivity
    {
        get => mouseSensitivity;
        set => mouseSensitivity = Mathf.Clamp01(value);
    }

    public float CameraZoomSpeed
    {
        get => cameraZoomSpeed;
        set => cameraZoomSpeed = Mathf.Clamp01(value);
    }

    public float ControllerSensitivity
    {
        get => controllerSensitivity;
        set => controllerSensitivity = Mathf.Clamp01(value);
    }

    public string ControllerPreset
    {
        get => controllerPreset;
        set => controllerPreset = string.IsNullOrWhiteSpace(value) ? "default" : value;
    }

    public List<KeyBindingData> KeyBindings => keyBindings;

    public void EnsureDefaultBindings()
    {
        if (keyBindings == null)
        {
            keyBindings = new List<KeyBindingData>();
        }

        if (keyBindings.Count > 0)
        {
            return;
        }

        keyBindings.Add(new KeyBindingData("MoveUp", "<Keyboard>/w", "<Gamepad>/leftStick/up"));
        keyBindings.Add(new KeyBindingData("MoveDown", "<Keyboard>/s", "<Gamepad>/leftStick/down"));
        keyBindings.Add(new KeyBindingData("MoveLeft", "<Keyboard>/a", "<Gamepad>/leftStick/left"));
        keyBindings.Add(new KeyBindingData("MoveRight", "<Keyboard>/d", "<Gamepad>/leftStick/right"));
        keyBindings.Add(new KeyBindingData("Interact", "<Mouse>/leftButton", "<Gamepad>/buttonSouth"));
        keyBindings.Add(new KeyBindingData("Cancel", "<Keyboard>/escape", "<Gamepad>/buttonEast"));
    }
}
