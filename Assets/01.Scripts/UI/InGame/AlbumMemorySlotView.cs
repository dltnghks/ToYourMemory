using System;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(Button))]
public sealed class AlbumMemorySlotView : MonoBehaviour
{
    [SerializeField] private Image artwork;
    [SerializeField] private TMPro.TMP_Text photoDate;

    private Button button;
    private AlbumMemoryDefinition memory;
    private Action<AlbumMemoryDefinition> selected;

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

    public void Bind(AlbumMemoryDefinition definition, bool acquired, Action<AlbumMemoryDefinition> onSelected)
    {
        memory = acquired ? definition : null;
        selected = onSelected;
        button = button != null ? button : GetComponent<Button>();
        button.interactable = memory != null;
        artwork.sprite = memory != null ? memory.Photo : null;
        artwork.enabled = artwork.sprite != null;

        Color color = artwork.color;
        color.a = artwork.sprite != null ? 1f : 0f;
        artwork.color = color;
        if (photoDate != null)
        {
            photoDate.text = memory != null ? memory.PhotoDate : string.Empty;
        }
    }

    private void HandleClick()
    {
        if (memory != null)
        {
            selected?.Invoke(memory);
        }
    }
}
