using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public sealed class FeatureTestItemGrant
{
    [SerializeField] private ItemDefinition item;
    [Min(1)] [SerializeField] private int quantity = 1;

    public ItemDefinition Item => item;
    public int Quantity => Mathf.Max(1, quantity);
}

[Serializable]
public sealed class FeatureTestPuzzleState
{
    [SerializeField] private PuzzleDefinition puzzle;
    [SerializeField] private string puzzleId;
    [SerializeField] private PuzzleState state = PuzzleState.Available;

    public string PuzzleId => puzzle != null ? puzzle.PuzzleId : puzzleId;
    public PuzzleState State => state;
}

[Serializable]
public sealed class FeatureTestPlacementProgress
{
    [SerializeField] private PuzzleDefinition puzzle;
    [SerializeField] private string puzzleId;
    [SerializeField] private string pieceId;
    [SerializeField] private string slotId;

    public string PuzzleId => puzzle != null ? puzzle.PuzzleId : puzzleId;
    public string PieceId => pieceId;
    public string SlotId => slotId;
}

[Serializable]
public sealed class FeatureTestScrewProgress
{
    [SerializeField] private PuzzleDefinition puzzle;
    [SerializeField] private string puzzleId;
    [SerializeField] private string screwId;

    public string PuzzleId => puzzle != null ? puzzle.PuzzleId : puzzleId;
    public string ScrewId => screwId;
}

[CreateAssetMenu(menuName = "ToYourMemory/Debug/Feature Test Profile", fileName = "FeatureTestProfile")]
public sealed class FeatureTestProfile : ScriptableObject
{
    [TextArea]
    [SerializeField] private string description;
    [SerializeField] private List<FeatureTestItemGrant> itemGrants = new List<FeatureTestItemGrant>();
    [SerializeField] private List<AlbumEntryDefinition> acquiredAlbumEntries = new List<AlbumEntryDefinition>();
    [SerializeField] private List<AlbumMemoryDefinition> acquiredAlbumMemories = new List<AlbumMemoryDefinition>();
    [SerializeField] private List<FeatureTestPuzzleState> puzzleStates = new List<FeatureTestPuzzleState>();
    [SerializeField] private List<FeatureTestPlacementProgress> placementProgress = new List<FeatureTestPlacementProgress>();
    [SerializeField] private List<FeatureTestScrewProgress> screwProgress = new List<FeatureTestScrewProgress>();

    public string Description => description;

    public bool ApplyTo(InventoryManager inventory, AlbumCollection album, PuzzleProgressManager puzzleProgress)
    {
        if (inventory == null || album == null || puzzleProgress == null)
        {
            Debug.LogError("Feature test state could not be applied because a core state service is missing.");
            return false;
        }

        inventory.Clear();
        album.Clear();
        puzzleProgress.ClearAll();

        ApplyInventory(inventory);
        ApplyAlbum(album);
        ApplyPuzzleProgress(puzzleProgress);
        return true;
    }

    private void ApplyInventory(InventoryManager inventory)
    {
        for (int i = 0; i < itemGrants.Count; i++)
        {
            FeatureTestItemGrant grant = itemGrants[i];
            if (grant != null && grant.Item != null)
            {
                inventory.AddItem(grant.Item, grant.Quantity);
            }
        }
    }

    private void ApplyAlbum(AlbumCollection album)
    {
        for (int i = 0; i < acquiredAlbumEntries.Count; i++)
        {
            album.Acquire(acquiredAlbumEntries[i]);
        }

        for (int i = 0; i < acquiredAlbumMemories.Count; i++)
        {
            album.Acquire(acquiredAlbumMemories[i]);
        }
    }

    private void ApplyPuzzleProgress(PuzzleProgressManager puzzleProgress)
    {
        for (int i = 0; i < puzzleStates.Count; i++)
        {
            FeatureTestPuzzleState entry = puzzleStates[i];
            if (entry != null && !string.IsNullOrWhiteSpace(entry.PuzzleId))
            {
                puzzleProgress.SetState(entry.PuzzleId, entry.State);
            }
        }

        for (int i = 0; i < placementProgress.Count; i++)
        {
            FeatureTestPlacementProgress entry = placementProgress[i];
            if (entry != null)
            {
                puzzleProgress.SavePlacement(entry.PuzzleId, entry.PieceId, entry.SlotId);
            }
        }

        for (int i = 0; i < screwProgress.Count; i++)
        {
            FeatureTestScrewProgress entry = screwProgress[i];
            if (entry != null)
            {
                puzzleProgress.SaveScrewProgress(entry.PuzzleId, entry.ScrewId);
            }
        }
    }
}