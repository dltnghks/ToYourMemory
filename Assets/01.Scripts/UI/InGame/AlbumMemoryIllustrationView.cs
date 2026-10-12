using TMPro;
using UnityEngine;
using UnityEngine.Serialization;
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
    [FormerlySerializedAs("quote")]
    [SerializeField] private TMP_Text quoteFirstLine;
    [SerializeField] private TMP_Text quoteSecondLine;

    public void ShowMemory(AlbumMemoryDefinition memory)
    {
        SetSprite(thumbnail, memory.Photo);
        SetSprite(illustration, memory.Photo);

        SetText(photoTitle, memory.PhotoTitle);
        SetText(photoDate, memory.PhotoDate);
        SetText(currentReflection, memory.CurrentReflection);
        SetText(diary, memory.Diary);
        SetQuote(memory.Quote);
    }

    private void SetQuote(string value)
    {
        string normalized = (value ?? string.Empty)
            .Replace("\\r\\n", "\n")
            .Replace("\\n", "\n")
            .Replace("\r\n", "\n")
            .Replace('\r', '\n');
        int lineBreak = normalized.IndexOf('\n');

        if (lineBreak < 0)
        {
            SetText(quoteFirstLine, normalized.Trim());
            SetText(quoteSecondLine, string.Empty);
            return;
        }

        SetText(quoteFirstLine, normalized.Substring(0, lineBreak).Trim());
        SetText(quoteSecondLine, normalized.Substring(lineBreak + 1).Trim());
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
