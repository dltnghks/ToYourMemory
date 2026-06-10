using UnityEngine;

[CreateAssetMenu(menuName = "ToYourMemory/Chapter Definition", fileName = "ChapterDefinition")]
public sealed class ChapterDefinition : ScriptableObject
{
    [SerializeField] private string chapterId;
    [SerializeField] private string displayName;
    [SerializeField] private string sceneName;
    [SerializeField] private string mainNpcId;
    [SerializeField] private string memorySymbolId;

    public string ChapterId => chapterId;
    public string DisplayName => displayName;
    public string SceneName => sceneName;
    public string MainNpcId => mainNpcId;
    public string MemorySymbolId => memorySymbolId;
}
