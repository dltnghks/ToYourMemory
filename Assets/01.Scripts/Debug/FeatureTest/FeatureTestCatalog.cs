using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "ToYourMemory/Debug/Feature Test Catalog", fileName = "FeatureTestCatalog")]
public sealed class FeatureTestCatalog : ScriptableObject
{
    [SerializeField] private List<SceneDefinition> scenes = new List<SceneDefinition>();
    [SerializeField] private List<ItemDefinition> items = new List<ItemDefinition>();
    [SerializeField] private List<AlbumEntryDefinition> albumEntries = new List<AlbumEntryDefinition>();
    [SerializeField] private List<AlbumMemoryDefinition> albumMemories = new List<AlbumMemoryDefinition>();
    [SerializeField] private List<PuzzleDefinition> puzzles = new List<PuzzleDefinition>();

    public IReadOnlyList<SceneDefinition> Scenes => scenes;
    public IReadOnlyList<ItemDefinition> Items => items;
    public IReadOnlyList<AlbumEntryDefinition> AlbumEntries => albumEntries;
    public IReadOnlyList<AlbumMemoryDefinition> AlbumMemories => albumMemories;
    public IReadOnlyList<PuzzleDefinition> Puzzles => puzzles;
}