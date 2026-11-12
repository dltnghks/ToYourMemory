using System.Collections.Generic;

public static class SaveDataMigration
{
    public static void Upgrade(GameSaveData data)
    {
        if (data == null || data.schemaVersion != 1)
        {
            return;
        }

        if (data.puzzles != null)
        {
            foreach (GameSaveData.PuzzleProgress puzzle in data.puzzles)
            {
                if (puzzle == null)
                {
                    continue;
                }

                puzzle.completedTargets = puzzle.completedTargets ?? new List<string>();
                // In v1, installing the doorknob consumed its unique item without recording placement.
                if (puzzle.progressKey != "attic_door" || puzzle.placements == null || data.acquiredItems == null || !data.acquiredItems.Contains("attic_doorknob") || data.inventory == null)
                {
                    continue;
                }

                bool hasKnob = data.inventory.Exists(item => item != null && item.itemId == "attic_doorknob");
                bool installed = puzzle.placements.Exists(placement => placement != null && placement.pieceId == DoorPuzzlePopup.DoorknobPlacementId);
                if (!hasKnob && !installed)
                {
                    puzzle.placements.Add(new GameSaveData.Placement{pieceId = DoorPuzzlePopup.DoorknobPlacementId, slotId = DoorPuzzlePopup.DoorknobSlotId});
                }
            }
        }

        data.schemaVersion = GameSaveData.CurrentVersion;
    }
}
