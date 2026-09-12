using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class AlbumDetailView : MonoBehaviour
{
    [SerializeField] private GameObject cardLayout;
    [SerializeField] private GameObject photoLayout;
    [SerializeField] private TMP_Text englishName;
    [SerializeField] private TMP_Text displayName;
    [SerializeField] private TMP_Text description;
    [SerializeField] private Image portrait;
    [SerializeField] private Image decoration;
    [SerializeField] private Image doodle;
    [SerializeField] private Image[] badges;
    [SerializeField] private Image photo;
    [SerializeField] private TMP_Text photoCaption;
    [SerializeField] private AlbumMemoryIllustrationView photoMemoryView;

    public void ShowEntry(AlbumEntryDefinition entry, bool isPhoto)
    {
        cardLayout.SetActive(!isPhoto);
        photoLayout.SetActive(isPhoto);

        if (isPhoto)
        {
            if (photoMemoryView != null)
            {
                photoMemoryView.ShowEntry(entry);
                return;
            }

            SetSprite(photo, entry.Portrait);
            photoCaption.text = entry.DisplayName;
            return;
        }

        englishName.text = entry.EnglishName;
        displayName.text = entry.DisplayName;
        description.text = entry.Description;
        SetSprite(portrait, entry.Portrait);
        SetSprite(decoration, entry.Decoration);
        SetSprite(doodle, entry.Doodle);

        for (int i = 0; i < badges.Length; i++)
        {
            SetSprite(badges[i], entry.Badges != null && i < entry.Badges.Count ? entry.Badges[i] : null);
        }
    }

    private static void SetSprite(Image image, Sprite sprite)
    {
        image.sprite = sprite;
        image.enabled = sprite != null;
    }
}
