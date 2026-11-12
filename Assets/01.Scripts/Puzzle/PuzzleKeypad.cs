using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class PuzzleKeypad : MonoBehaviour
{
    [Header("Keypad UI")]
    [SerializeField] private Button upButton;
    [SerializeField] private Button downButton;
    [SerializeField] private TMP_Text numberText;
    [SerializeField, Range(0, 9)] private int initialValue;

    public int Value { get; private set; }
    public event Action<int> ValueChanged;

    private void Awake()
    {
        RebuildReferences();
        BindButtons();
        SetValue(initialValue, false);
    }

    private void OnDestroy()
    {
        if (upButton != null)
        {
            upButton.onClick.RemoveListener(Increase);
        }

        if (downButton != null)
        {
            downButton.onClick.RemoveListener(Decrease);
        }
    }

    public void Increase()
    {
        if (upButton != null && !upButton.IsInteractable())
        {
            return;
        }

        GameServices.Audio?.Play(SoundId.PasswordChange);
        PlaytestLog.Record(PlaytestEventNames.KeypadInput, this, value: ((Value + 1) % 10).ToString(), reason: PlaytestReasons.Increase);
        SetValue(Value + 1);
    }

    public void Decrease()
    {
        if (downButton != null && !downButton.IsInteractable())
        {
            return;
        }

        GameServices.Audio?.Play(SoundId.PasswordChange);
        PlaytestLog.Record(PlaytestEventNames.KeypadInput, this, value: ((Value + 9) % 10).ToString(), reason: PlaytestReasons.Decrease);
        SetValue(Value - 1);
    }

    public void SetValue(int value)
    {
        SetValue(value, true);
    }

    public void SetInteractable(bool interactable)
    {
        if (upButton != null)
        {
            upButton.interactable = interactable;
        }

        if (downButton != null)
        {
            downButton.interactable = interactable;
        }
    }

    private void SetValue(int value, bool notify)
    {
        Value = value % 10;
        if (Value < 0)
        {
            Value += 10;
        }

        RefreshText();

        if (notify)
        {
            ValueChanged?.Invoke(Value);
        }
    }

    private void RebuildReferences()
    {
        upButton = upButton != null ? upButton : FindChild<Button>("UpButton");
        downButton = downButton != null ? downButton : FindChild<Button>("DownButton");
        numberText = numberText != null ? numberText : FindChild<TMP_Text>("NumberText");
    }

    private void BindButtons()
    {
        if (upButton != null)
        {
            UIButtonSound.Configure(upButton, SoundId.None);
            upButton.onClick.RemoveListener(Increase);
            upButton.onClick.AddListener(Increase);
        }

        if (downButton != null)
        {
            UIButtonSound.Configure(downButton, SoundId.None);
            downButton.onClick.RemoveListener(Decrease);
            downButton.onClick.AddListener(Decrease);
        }
    }

    private void RefreshText()
    {
        if (numberText != null)
        {
            numberText.text = Value.ToString();
            numberText.raycastTarget = false;
        }
    }

    private T FindChild<T>(string childName) where T : Component
    {
        Transform[] children = GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < children.Length; i++)
        {
            Transform child = children[i];
            if (child.name == childName && child.TryGetComponent(out T component))
            {
                return component;
            }
        }

        return null;
    }
}
