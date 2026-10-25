using TMPro;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class AlbumCardDetailView : MonoBehaviour
{
    [SerializeField] private TMP_Text englishName;
    [SerializeField] private TMP_Text displayName;
    [SerializeField] private TMP_Text description;

    public void ShowEntry(AlbumEntryDefinition entry)
    {
        englishName.text = entry.EnglishName;
        displayName.text = entry.DisplayName;
        description.text = entry.Description;
    }
}
