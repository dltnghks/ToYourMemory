using UnityEngine;

[CreateAssetMenu(menuName = "ToYourMemory/Chapter Definition", fileName = "ChapterDefinition")]
public sealed class ChapterDefinition : ScriptableObject
{
    [SerializeField] private ChapterId chapterId;
    [SerializeField] private string displayName;
    [SerializeField] private SceneId sceneId;
    [SerializeField] private string mainNpcId;
    [SerializeField] private string memorySymbolId;

    public ChapterId ChapterId => chapterId;
    public string DisplayName => displayName;
    public SceneId SceneId => sceneId;
    public string MainNpcId => mainNpcId;
    public string MemorySymbolId => memorySymbolId;
}
