using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[DisallowMultipleComponent]
public class InGameMenuPopup : UIPopupBase
{
    [SerializeField] private Button closeButton;
    [SerializeField] private SoundId cancelSoundId = SoundId.UiCancel;

    protected virtual bool CanHandleBackInput => Manager == null || Manager.TopPopup == this;

    protected override void Awake()
    {
        base.Awake();
        BindCloseButton();
    }

    private void OnEnable()
    {
        BindCloseButton();
    }

    private void Update()
    {
        if (!IsOpen || !CanHandleBackInput || Keyboard.current == null || !Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            return;
        }

        CloseWithSound();
    }

    protected override void OnShow()
    {
        BindCloseButton();

        if (closeButton != null && EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(closeButton.gameObject);
        }
    }

    private void BindCloseButton()
    {
        if (closeButton == null)
        {
            return;
        }

        UIButtonSound.Configure(closeButton, cancelSoundId);
        closeButton.onClick.RemoveListener(CloseWithSound);
        closeButton.onClick.RemoveListener(Close);
        closeButton.onClick.AddListener(Close);
    }

    private void CloseWithSound()
    {
        AudioManager audioManager = GameServices.Audio;
        if (audioManager != null && cancelSoundId != SoundId.None)
        {
            audioManager.Play(cancelSoundId);
        }

        Close();
    }
}
