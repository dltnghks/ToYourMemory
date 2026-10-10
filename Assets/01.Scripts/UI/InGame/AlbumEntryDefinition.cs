using UnityEngine;

[CreateAssetMenu(menuName = "ToYourMemory/Album/Entry", fileName = "AlbumEntry")]
public sealed class AlbumEntryDefinition : ScriptableObject
{
    [SerializeField] private string entryId;
    [SerializeField] private string displayName;
    [SerializeField] private string englishName;
    [TextArea(5, 12)]
    [SerializeField] private string description;
    [SerializeField] private Sprite thumbnail;
    [SerializeField] private AlbumCardDetailView detailPrefab;

    public string EntryId => entryId;
    public string DisplayName => displayName;
    public string EnglishName => englishName;
    public string Description => description;
    public Sprite Thumbnail => thumbnail;
    public AlbumCardDetailView DetailPrefab => detailPrefab;
}
