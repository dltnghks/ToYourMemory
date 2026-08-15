using System;
using UnityEngine;

[Serializable]
public sealed class KeyBindingData
{
    [SerializeField] private string actionId;
    [SerializeField] private string keyboardBinding;
    [SerializeField] private string controllerBinding;

    public string ActionId => actionId;

    public string KeyboardBinding
    {
        get => keyboardBinding;
        set => keyboardBinding = value ?? string.Empty;
    }

    public string ControllerBinding
    {
        get => controllerBinding;
        set => controllerBinding = value ?? string.Empty;
    }

    public KeyBindingData(string actionId, string keyboardBinding, string controllerBinding)
    {
        this.actionId = actionId ?? string.Empty;
        this.keyboardBinding = keyboardBinding ?? string.Empty;
        this.controllerBinding = controllerBinding ?? string.Empty;
    }
}
