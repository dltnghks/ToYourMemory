using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class AlbumMemoryIllustrationView : MonoBehaviour
{
    [SerializeField] private Image thumbnail;
    [SerializeField] private Image illustration;
    [SerializeField] private TMP_Text title;
    [SerializeField] private TMP_Text description;

    public void ShowEntry(AlbumEntryDefinition entry)
    {
        SetSprite(thumbnail, entry.Thumbnail);
        SetSprite(illustration, entry.Portrait);

        if (title != null)
        {
            title.text = entry.DisplayName;
        }

        if (description != null)
        {
            description.text = entry.Description;
        }
    }

    private static void SetSprite(Image image, Sprite sprite)
    {
        if (image == null)
        {
            return;
        }

        image.sprite = sprite;
        image.enabled = sprite != null;
    }
}