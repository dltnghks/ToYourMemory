using UnityEngine;

public static class FeatureTestRunner
{
    public static FeatureTestCase ActiveCase { get; private set; }

    public static bool ResetState()
    {
        InventoryManager inventory = GameServices.Inventory;
        AlbumCollection album = GameServices.Album;
        PuzzleProgressManager puzzleProgress = GameServices.PuzzleProgress;
        if (inventory == null || album == null || puzzleProgress == null)
        {
            Debug.LogError("Feature test state could not be reset because a core state service is missing.");
            return false;
        }

        inventory.Clear();
        album.Clear();
        puzzleProgress.ClearAll();
        ActiveCase = null;
        return true;
    }

    public static bool ApplyAndLoad(FeatureTestCase testCase)
    {
        if (testCase == null)
        {
            return false;
        }

        InventoryManager inventory = GameServices.Inventory;
        AlbumCollection album = GameServices.Album;
        PuzzleProgressManager puzzleProgress = GameServices.PuzzleProgress;
        if (inventory == null || album == null || puzzleProgress == null)
        {
            Debug.LogError("Feature test case could not be applied because a core state service is missing.");
            return false;
        }

        if (testCase.Profile != null && !testCase.Profile.ApplyTo(inventory, album, puzzleProgress))
        {
            return false;
        }

        if (testCase.Profile == null && !ResetState())
        {
            return false;
        }

        SceneFlowManager sceneFlow = GameServices.SceneFlow;
        if (sceneFlow == null || !sceneFlow.LoadScene(testCase.TargetScene, GameState.Playing))
        {
            return false;
        }

        ActiveCase = testCase;
        return true;
    }

    public static bool ApplyAndLoad(FeatureTestSessionConfig sessionConfig)
    {
        if (sessionConfig == null)
        {
            return false;
        }

        InventoryManager inventory = GameServices.Inventory;
        AlbumCollection album = GameServices.Album;
        PuzzleProgressManager puzzleProgress = GameServices.PuzzleProgress;
        if (!sessionConfig.ApplyTo(inventory, album, puzzleProgress))
        {
            return false;
        }

        SceneFlowManager sceneFlow = GameServices.SceneFlow;
        if (sceneFlow == null || !sceneFlow.LoadScene(sessionConfig.TargetScene, GameState.Playing))
        {
            return false;
        }

        ActiveCase = null;
        return true;
    }
}
