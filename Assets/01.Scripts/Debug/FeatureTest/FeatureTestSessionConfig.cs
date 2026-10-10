using System.Collections.Generic;
using UnityEngine;

public sealed class FeatureTestSessionConfig
{
    private readonly Dictionary<ItemDefinition, int> itemQuantities = new Dictionary<ItemDefinition, int>();
    private readonly HashSet<AlbumEntryDefinition> acquiredAlbumEntries = new HashSet<AlbumEntryDefinition>();
    private readonly HashSet<AlbumMemoryDefinition> acquiredAlbumMemories = new HashSet<AlbumMemoryDefinition>();
    private readonly Dictionary<PuzzleDefinition, PuzzleState> puzzleStates = new Dictionary<PuzzleDefinition, PuzzleState>();

    public SceneId TargetScene { get; set; } = SceneId.Chapter01Attic;
    public PuzzleDefinition PuzzleToOpen { get; set; }
    public IReadOnlyDictionary<ItemDefinition, int> ItemQuantities => itemQuantities;
    public IReadOnlyCollection<AlbumEntryDefinition> AcquiredAlbumEntries => acquiredAlbumEntries;
    public IReadOnlyCollection<AlbumMemoryDefinition> AcquiredAlbumMemories => acquiredAlbumMemories;
    public IReadOnlyDictionary<PuzzleDefinition, PuzzleState> PuzzleStates => puzzleStates;

    public int GetItemQuantity(ItemDefinition item)
    {
        return item != null && itemQuantities.TryGetValue(item, out int quantity) ? quantity : 0;
    }

    public void SetItemQuantity(ItemDefinition item, int quantity)
    {
        if (item == null)
        {
            return;
        }

        int safeQuantity = Mathf.Clamp(quantity, 0, item.MaxStack);
        if (safeQuantity == 0)
        {
            itemQuantities.Remove(item);
            return;
        }

        itemQuantities[item] = safeQuantity;
    }

    public bool IsAlbumEntryAcquired(AlbumEntryDefinition entry)
    {
        return entry != null && acquiredAlbumEntries.Contains(entry);
    }

    public void SetAlbumEntryAcquired(AlbumEntryDefinition entry, bool isAcquired)
    {
        if (entry == null)
        {
            return;
        }

        if (isAcquired)
        {
            acquiredAlbumEntries.Add(entry);
        }
        else
        {
            acquiredAlbumEntries.Remove(entry);
        }
    }

    public bool IsAlbumMemoryAcquired(AlbumMemoryDefinition memory)
    {
        return memory != null && acquiredAlbumMemories.Contains(memory);
    }

    public void SetAlbumMemoryAcquired(AlbumMemoryDefinition memory, bool isAcquired)
    {
        if (memory == null)
        {
            return;
        }

        if (isAcquired)
        {
            acquiredAlbumMemories.Add(memory);
        }
        else
        {
            acquiredAlbumMemories.Remove(memory);
        }
    }

    public void SetPuzzleState(PuzzleDefinition puzzle, PuzzleState state)
    {
        if (puzzle != null)
        {
            puzzleStates[puzzle] = state;
        }
    }

    public void Clear()
    {
        PuzzleToOpen = null;
        itemQuantities.Clear();
        acquiredAlbumEntries.Clear();
        acquiredAlbumMemories.Clear();
        puzzleStates.Clear();
    }

    public FeatureTestSessionConfig Clone()
    {
        FeatureTestSessionConfig clone = new FeatureTestSessionConfig
        {
            TargetScene = TargetScene,
            PuzzleToOpen = PuzzleToOpen
        };

        foreach (KeyValuePair<ItemDefinition, int> item in itemQuantities)
        {
            clone.itemQuantities.Add(item.Key, item.Value);
        }

        foreach (AlbumEntryDefinition entry in acquiredAlbumEntries)
        {
            clone.acquiredAlbumEntries.Add(entry);
        }

        foreach (AlbumMemoryDefinition memory in acquiredAlbumMemories)
        {
            clone.acquiredAlbumMemories.Add(memory);
        }

        foreach (KeyValuePair<PuzzleDefinition, PuzzleState> puzzle in puzzleStates)
        {
            clone.puzzleStates.Add(puzzle.Key, puzzle.Value);
        }

        return clone;
    }

    public bool ApplyTo(InventoryManager inventory, AlbumCollection album, PuzzleProgressManager puzzleProgress)
    {
        if (inventory == null || album == null || puzzleProgress == null)
        {
            Debug.LogError("Custom feature test state could not be applied because a core state service is missing.");
            return false;
        }

        inventory.Clear();
        album.Clear();
        puzzleProgress.ClearAll();

        foreach (KeyValuePair<ItemDefinition, int> item in itemQuantities)
        {
            inventory.AddItem(item.Key, item.Value);
        }

        foreach (AlbumEntryDefinition entry in acquiredAlbumEntries)
        {
            album.Acquire(entry);
        }

        foreach (AlbumMemoryDefinition memory in acquiredAlbumMemories)
        {
            album.Acquire(memory);
        }

        foreach (KeyValuePair<PuzzleDefinition, PuzzleState> puzzle in puzzleStates)
        {
            if (puzzle.Key != null && !string.IsNullOrWhiteSpace(puzzle.Key.PuzzleId))
            {
                puzzleProgress.SetState(puzzle.Key.PuzzleId, puzzle.Value);
            }
        }

        return true;
    }
}
