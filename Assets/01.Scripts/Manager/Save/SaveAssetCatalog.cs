using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "ToYourMemory/Save/Asset Catalog")]
public sealed class SaveAssetCatalog : ScriptableObject
{
    [SerializeField]
    private List<ChapterDefinition> chapters = new List<ChapterDefinition>();
    [SerializeField]
    private List<SceneDefinition> scenes = new List<SceneDefinition>();
    [SerializeField]
    private List<ItemDefinition> items = new List<ItemDefinition>();
    [SerializeField]
    private List<PuzzleDefinition> puzzles = new List<PuzzleDefinition>();
    [SerializeField]
    private List<DialogueGroupAsset> dialogues = new List<DialogueGroupAsset>();
    [SerializeField]
    private List<FlowDefinition> flows = new List<FlowDefinition>();
    [SerializeField]
    private List<FlowFlagKey> flags = new List<FlowFlagKey>();
    [SerializeField]
    private List<HintChecklistDefinition> checklists = new List<HintChecklistDefinition>();
    [SerializeField]
    private List<AlbumEntryDefinition> albumEntries = new List<AlbumEntryDefinition>();
    [SerializeField]
    private List<AlbumMemoryDefinition> albumMemories = new List<AlbumMemoryDefinition>();
    [SerializeField]
    private List<string> auxiliaryProgressKeys = new List<string>{"attic_ladder_world"};
    private readonly Dictionary<string, UnityEngine.Object> assets = new Dictionary<string, UnityEngine.Object>(StringComparer.Ordinal);
    private readonly Dictionary<string, HintChecklistEntry> entries = new Dictionary<string, HintChecklistEntry>(StringComparer.Ordinal);
    private readonly Dictionary<string, PuzzleSaveLayout> puzzleLayouts = new Dictionary<string, PuzzleSaveLayout>(StringComparer.Ordinal);
    private bool initialized;
    public IReadOnlyList<ChapterDefinition> Chapters => chapters;
    public IReadOnlyList<SceneDefinition> Scenes => scenes;
    public static SaveAssetCatalog GetDefault() => Resources.Load<SaveAssetCatalog>("Save/SaveAssetCatalog");
    public void Initialize()
    {
        initialized = false;
        assets.Clear();
        entries.Clear();
        puzzleLayouts.Clear();
        foreach (ItemDefinition item in items)
        {
            Add("item", item != null ? item.ItemId : null, item);
        }

        foreach (PuzzleDefinition puzzle in puzzles)
        {
            Add("puzzle", puzzle != null ? puzzle.PuzzleId : null, puzzle);
            puzzleLayouts.Add(puzzle.PuzzleId, new PuzzleSaveLayout(puzzle.PopupPrefab));
        }

        foreach (string key in auxiliaryProgressKeys) { puzzleLayouts.Add(key, PuzzleSaveLayout.ForAuxiliaryKey(key)); }

        foreach (DialogueGroupAsset dialogue in dialogues)
        {
            Add("dialogue", dialogue != null ? dialogue.GroupId : null, dialogue);
        }

        foreach (FlowDefinition flow in flows)
        {
            Add("flow", flow != null ? flow.FlowId : null, flow);
        }

        foreach (FlowFlagKey flag in flags)
        {
            Add("flag", flag != null ? flag.FlagId : null, flag);
        }

        foreach (AlbumEntryDefinition entry in albumEntries)
        {
            Add("album", entry != null ? entry.EntryId : null, entry);
        }

        foreach (AlbumMemoryDefinition memory in albumMemories)
        {
            Add("album", memory != null ? memory.MemoryId : null, memory);
        }

        foreach (HintChecklistDefinition checklist in checklists)
        {
            Add("checklist", checklist != null ? checklist.ChecklistId : null, checklist);
            HashSet<string> checklistIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (HintChecklistPage page in checklist.Pages)
            {
                foreach (HintChecklistEntry entry in page.Entries)
                {
                    if (entry == null || string.IsNullOrWhiteSpace(entry.EntryId) || !checklistIds.Add(entry.EntryId))
                    {
                        throw new InvalidOperationException("Checklist save IDs must be present and unique: " + checklist.name);
                    }

                    entries.Add(checklist.ChecklistId + "/" + entry.EntryId, entry);
                }
            }
        }

        initialized = true;
    }

    public ItemDefinition GetItem(string id) => Get<ItemDefinition>("item", id);
    public PuzzleDefinition GetPuzzle(string id) => Get<PuzzleDefinition>("puzzle", id);
    public DialogueGroupAsset GetDialogue(string id) => Get<DialogueGroupAsset>("dialogue", id);
    public FlowDefinition GetFlow(string id) => Get<FlowDefinition>("flow", id);
    public FlowFlagKey GetFlag(string id) => Get<FlowFlagKey>("flag", id);
    public HintChecklistDefinition GetChecklist(string id) => Get<HintChecklistDefinition>("checklist", id);
    public bool HasAlbumId(string id) => Get<UnityEngine.Object>("album", id) != null;
    public bool HasProgressKey(string id) => GetPuzzle(id) != null || auxiliaryProgressKeys.Contains(id);
    public PuzzleSaveLayout GetPuzzleLayout(string id)
    {
        EnsureInitialized();
        return !string.IsNullOrWhiteSpace(id) && puzzleLayouts.TryGetValue(id, out PuzzleSaveLayout layout) ? layout : null;
    }
    public HintChecklistEntry GetChecklistEntry(string checklistId, string entryId)
    {
        EnsureInitialized();
        return entries.TryGetValue(checklistId + "/" + entryId, out HintChecklistEntry entry) ? entry : null;
    }

    private T Get<T>(string kind, string id)
        where T : UnityEngine.Object
    {
        EnsureInitialized();
        return !string.IsNullOrWhiteSpace(id) && assets.TryGetValue(kind + "/" + id, out UnityEngine.Object asset) ? asset as T : null;
    }

    private void EnsureInitialized()
    {
        if (!initialized)
        {
            Initialize();
        }
    }

    private void Add(string kind, string id, UnityEngine.Object asset)
    {
        if (asset == null || string.IsNullOrWhiteSpace(id))
        {
            throw new InvalidOperationException("A save catalog entry has no stable ID: " + kind);
        }

        string key = kind + "/" + id;
        if (assets.ContainsKey(key))
        {
            throw new InvalidOperationException("Duplicate save ID: " + key);
        }

        assets.Add(key, asset);
    }
}
