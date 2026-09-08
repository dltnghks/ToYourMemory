using System.Collections.Generic;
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
    [SerializeField] private Sprite portrait;
    [SerializeField] private Sprite decoration;
    [SerializeField] private Sprite doodle;
    [SerializeField] private Sprite[] badges = new Sprite[3];

    public string EntryId => entryId;
    public string DisplayName => displayName;
    public string EnglishName => englishName;
    public string Description => description;
    public Sprite Thumbnail => thumbnail;
    public Sprite Portrait => portrait != null ? portrait : thumbnail;
    public Sprite Decoration => decoration;
    public Sprite Doodle => doodle;
    public IReadOnlyList<Sprite> Badges => badges;
}
