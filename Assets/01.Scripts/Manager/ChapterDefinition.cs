using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Video;

[CreateAssetMenu(menuName = "ToYourMemory/Chapter Definition", fileName = "ChapterDefinition")]
public sealed class ChapterDefinition : ScriptableObject
{
    [SerializeField] private ChapterId chapterId;
    [SerializeField] private string displayName;
    [SerializeField] private SceneId sceneId;
    [SerializeField] private string mainNpcId;
    [SerializeField] private string memorySymbolId;

    [Header("Chapter Transition")]
    [SerializeField] private VideoClip clearVideoClip;
    [SerializeField] private ChapterId nextChapterId;

    [Header("Chapter Audio")]
    [SerializeField] private SoundId bgmSoundId;
    [SerializeField] private SoundId ambienceSoundId;

    [Header("Chapter Content")]
    [SerializeField] private List<ItemDefinition> items = new List<ItemDefinition>();
    [SerializeField] private List<ItemCombinationRecipe> combinationRecipes = new List<ItemCombinationRecipe>();
    [SerializeField] private List<PuzzleDefinition> puzzles = new List<PuzzleDefinition>();

    public ChapterId ChapterId => chapterId;
    public string DisplayName => displayName;
    public SceneId SceneId => sceneId;
    public string MainNpcId => mainNpcId;
    public string MemorySymbolId => memorySymbolId;
    public VideoClip ClearVideoClip => clearVideoClip;
    public ChapterId NextChapterId => nextChapterId;
    public SoundId BgmSoundId => bgmSoundId;
    public SoundId AmbienceSoundId => ambienceSoundId;
    public IReadOnlyList<ItemDefinition> Items => items;
    public IReadOnlyList<ItemCombinationRecipe> CombinationRecipes => combinationRecipes;
    public IReadOnlyList<PuzzleDefinition> Puzzles => puzzles;
}
