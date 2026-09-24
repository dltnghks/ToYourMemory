using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class AlbumMemoryIllustrationView : MonoBehaviour
{
    [SerializeField] private Image thumbnail;
    [SerializeField] private Image illustration;
    [SerializeField] private TMP_Text photoTitle;
    [SerializeField] private TMP_Text photoDate;
    [SerializeField] private TMP_Text currentReflection;
    [SerializeField] private TMP_Text diary;
    [SerializeField] private TMP_Text quote;

    public void ShowMemory(AlbumMemoryDefinition memory)
    {
        SetSprite(thumbnail, memory.Photo);
        SetSprite(illustration, memory.Photo);

        SetText(photoTitle, memory.PhotoTitle);
        SetText(photoDate, memory.PhotoDate);
        SetText(currentReflection, memory.CurrentReflection);
        SetText(diary, memory.Diary);
        SetText(quote, memory.Quote);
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

    private static void SetText(TMP_Text text, string value)
    {
        if (text != null)
        {
            text.text = value;
        }
    }
}
