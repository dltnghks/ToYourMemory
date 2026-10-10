using UnityEngine;

public static class FeatureTestRunner
{
    public static FeatureTestCase ActiveCase { get; private set; }

    public static bool ResetState()
    {
        if (!CanStartTest())
        {
            return false;
        }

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
        ResetFlowProgress();
        ActiveCase = null;
        return true;
    }

    public static bool ApplyAndLoad(FeatureTestCase testCase)
    {
        if (testCase == null || !CanStartTest())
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

        if (testCase.Profile == null)
        {
            inventory.Clear();
            album.Clear();
            puzzleProgress.ClearAll();
        }

        ResetFlowProgress();
        if (!LoadTestScene(testCase.TargetScene, testCase.PuzzleToOpen))
        {
            return false;
        }

        ActiveCase = testCase;
        return true;
    }

    public static bool ApplyAndLoad(FeatureTestSessionConfig sessionConfig)
    {
        if (sessionConfig == null || !CanStartTest())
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

        ResetFlowProgress();
        if (!LoadTestScene(sessionConfig.TargetScene, sessionConfig.PuzzleToOpen))
        {
            return false;
        }

        ActiveCase = null;
        return true;
    }

    private static bool CanStartTest()
    {
        return GameServices.Manager != null && GameServices.SceneFlow != null &&
            !GameServices.SceneFlow.IsTransitioning && !FeatureTestPuzzleLaunch.IsPending;
    }

    private static void ResetFlowProgress()
    {
        GameServices.FlowProgress?.ClearAll();
        GameServices.SceneFlow.ResetChapterProgress();
    }

    private static bool LoadTestScene(SceneId sceneId, PuzzleDefinition puzzleToOpen)
    {
        FeatureTestPuzzleLaunch launch = puzzleToOpen != null
            ? FeatureTestPuzzleLaunch.Prepare(sceneId, puzzleToOpen)
            : null;
        if (puzzleToOpen != null && launch == null)
        {
            return false;
        }

        if (!GameServices.SceneFlow.LoadScene(sceneId, GameState.Playing))
        {
            launch?.Cancel();
            return false;
        }

        launch?.WaitAndOpen();
        return true;
    }
}
