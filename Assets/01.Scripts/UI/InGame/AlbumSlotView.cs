using System;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(Button))]
public sealed class AlbumSlotView : MonoBehaviour
{
    [SerializeField] private Image artwork;

    private Button button;
    private AlbumEntryDefinition entry;
    private Action<AlbumEntryDefinition> selected;

    private void Awake()
    {
        button = GetComponent<Button>();
        UIButtonSound.ConfigureDefault(button, SoundId.UiConfirm, SoundId.AlbumCardHover);
        button.onClick.AddListener(HandleClick);
    }

    private void OnDestroy()
    {
        if (button != null)
        {
            button.onClick.RemoveListener(HandleClick);
        }

        selected = null;
    }

    public void Bind(AlbumEntryDefinition definition, bool acquired, Action<AlbumEntryDefinition> onSelected)
    {
        entry = acquired ? definition : null;
        selected = onSelected;
        button = button != null ? button : GetComponent<Button>();
        button.interactable = entry != null;
        artwork.sprite = entry != null ? entry.Thumbnail : null;
        artwork.enabled = artwork.sprite != null;

        Color color = artwork.color;
        color.a = artwork.sprite != null ? 1f : 0f;
        artwork.color = color;
    }

    private void HandleClick()
    {
        if (entry != null)
        {
            selected?.Invoke(entry);
        }
    }
}
