using UnityEngine;

[CreateAssetMenu(menuName = "ToYourMemory/Album/Memory", fileName = "AlbumMemory")]
public sealed class AlbumMemoryDefinition : ScriptableObject
{
    [SerializeField] private string memoryId;
    [SerializeField] private string photoTitle;
    [SerializeField] private string photoDate;
    [TextArea(3, 8)]
    [SerializeField] private string currentReflection;
    [TextArea(5, 12)]
    [SerializeField] private string diary;
    [TextArea(2, 5)]
    [SerializeField] private string quote;
    [SerializeField] private Sprite photo;

    public string MemoryId => memoryId;
    public string PhotoTitle => photoTitle;
    public string PhotoDate => photoDate;
    public string CurrentReflection => currentReflection;
    public string Diary => diary;
    public string Quote => quote;
    public Sprite Photo => photo;
}
