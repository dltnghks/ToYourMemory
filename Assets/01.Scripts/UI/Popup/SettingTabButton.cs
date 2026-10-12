using System;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Button))]
public sealed class SettingTabButton : MonoBehaviour
{
    [SerializeField] private SettingCategory category;
    [SerializeField] private PopupTabButton tabButton;

    [Header("Audio")]
    [SerializeField] private SoundId clickSoundId = SoundId.UiConfirm;

    private Button button;
    private Action<SettingCategory> onClick;

    public SettingCategory Category => category;

    private void Awake()
    {
        button = GetComponent<Button>();
        tabButton = tabButton != null ? tabButton : GetComponent<PopupTabButton>();
    }

    public void Initialize(Action<SettingCategory> clickHandler)
    {
        onClick = clickHandler;

        if (button == null)
        {
            button = GetComponent<Button>();
        }

        tabButton = tabButton != null ? tabButton : GetComponent<PopupTabButton>();
        UIButtonSound.Configure(button, clickSoundId == SoundId.UiSelect ? SoundId.UiConfirm : clickSoundId);
        button.onClick.RemoveListener(HandleClick);
        button.onClick.AddListener(HandleClick);
    }

    public void SetSelected(bool selected)
    {
        if (selected && tabButton != null)
        {
            tabButton.Select();
        }
    }

    private void HandleClick()
    {
        onClick?.Invoke(category);
    }
}
