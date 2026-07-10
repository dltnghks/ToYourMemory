using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "ToYourMemory/Chapter Definition", fileName = "ChapterDefinition")]
public sealed class ChapterDefinition : ScriptableObject
{
    [SerializeField] private ChapterId chapterId;
    [SerializeField] private string displayName;
    [SerializeField] private SceneId sceneId;
    [SerializeField] private string mainNpcId;
    [SerializeField] private string memorySymbolId;

    [Header("Chapter Content")]
    [SerializeField] private List<ItemDefinition> items = new List<ItemDefinition>();
    [SerializeField] private List<ItemCombinationRecipe> combinationRecipes = new List<ItemCombinationRecipe>();
    [SerializeField] private List<PuzzleDefinition> puzzles = new List<PuzzleDefinition>();

    public ChapterId ChapterId => chapterId;
    public string DisplayName => displayName;
    public SceneId SceneId => sceneId;
    public string MainNpcId => mainNpcId;
    public string MemorySymbolId => memorySymbolId;
    public IReadOnlyList<ItemDefinition> Items => items;
    public IReadOnlyList<ItemCombinationRecipe> CombinationRecipes => combinationRecipes;
    public IReadOnlyList<PuzzleDefinition> Puzzles => puzzles;
}
