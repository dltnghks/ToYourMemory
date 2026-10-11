using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(Button))]
public sealed class UIButtonSound : MonoBehaviour, IPointerEnterHandler
{
    [SerializeField] private SoundId hoverSoundId = SoundId.UiSelect;
    [SerializeField] private SoundId clickSoundId = SoundId.UiConfirm;

    private Button button;
    private bool configured;

    public static void Configure(Button target, SoundId clickSound)
    {
        Configure(target, clickSound, null);
    }

    public static void Configure(Button target, SoundId clickSound, SoundId? hoverSound)
    {
        UIButtonSound sound = Ensure(target);
        if (sound == null)
        {
            return;
        }

        sound.clickSoundId = clickSound;
        sound.configured = true;
        if (hoverSound.HasValue)
        {
            sound.hoverSoundId = hoverSound.Value;
        }
    }

    public static void ConfigureDefault(Button target)
    {
        Ensure(target);
    }

    public static void ConfigureDefault(Button target, SoundId clickSound)
    {
        ConfigureDefault(target, clickSound, null);
    }

    public static void ConfigureDefault(Button target, SoundId clickSound, SoundId? hoverSound)
    {
        UIButtonSound sound = Ensure(target);
        if (sound != null && !sound.configured && clickSound != SoundId.UiConfirm)
        {
            sound.clickSoundId = clickSound;
        }

        if (sound != null && hoverSound.HasValue)
        {
            sound.hoverSoundId = hoverSound.Value;
        }
    }

    private static UIButtonSound Ensure(Button target)
    {
        if (target == null)
        {
            return null;
        }

        UIButtonSound sound = target.GetComponent<UIButtonSound>();
        if (sound == null)
        {
            sound = target.gameObject.AddComponent<UIButtonSound>();
        }

        return sound;
    }

    private void Awake()
    {
        button = GetComponent<Button>();
        button.onClick.AddListener(HandleClick);
    }

    private void OnDestroy()
    {
        if (button != null)
        {
            button.onClick.RemoveListener(HandleClick);
        }
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (isActiveAndEnabled && button != null && button.IsInteractable())
        {
            Play(hoverSoundId);
        }
    }

    private void HandleClick()
    {
        if (button != null && button.IsInteractable())
        {
            Play(clickSoundId);
        }
    }

    private static void Play(SoundId soundId)
    {
        AudioManager audio = GameServices.Audio;
        if (audio != null && soundId != SoundId.None)
        {
            audio.Play(soundId);
        }
    }
}
