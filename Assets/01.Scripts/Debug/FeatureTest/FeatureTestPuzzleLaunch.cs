using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

[DisallowMultipleComponent]
public sealed class FeatureTestPuzzleLaunch : MonoBehaviour
{
    private const float LoadingTimeout = 60f;
    private static FeatureTestPuzzleLaunch pendingLaunch;

    private PuzzleDefinition puzzleToOpen;
    private string sceneName;
    private Scene loadedScene;
    private bool hasLoadedScene;

    public static bool IsPending => pendingLaunch != null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        pendingLaunch = null;
    }

    public static FeatureTestPuzzleLaunch Prepare(SceneId sceneId, PuzzleDefinition puzzle)
    {
        if (IsPending || puzzle == null || GameServices.Data == null)
        {
            return null;
        }

        string targetSceneName = GameServices.Data.GetSceneLoadName(sceneId);
        if (string.IsNullOrWhiteSpace(targetSceneName))
        {
            Debug.LogError("The direct puzzle test has no configured target scene.");
            return null;
        }

        GameObject launchObject = new GameObject("FeatureTestPuzzleLaunch");
        DontDestroyOnLoad(launchObject);
        FeatureTestPuzzleLaunch launch = launchObject.AddComponent<FeatureTestPuzzleLaunch>();
        launch.puzzleToOpen = puzzle;
        launch.sceneName = targetSceneName;
        pendingLaunch = launch;
        SceneManager.sceneLoaded += launch.HandleSceneLoaded;
        return launch;
    }

    public void WaitAndOpen()
    {
        StartCoroutine(OpenAfterLoad());
    }

    public void Cancel()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        if (pendingLaunch == this)
        {
            pendingLaunch = null;
        }
        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        if (pendingLaunch == this)
        {
            pendingLaunch = null;
        }
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != sceneName && scene.path != sceneName)
        {
            return;
        }

        loadedScene = scene;
        hasLoadedScene = true;
        SceneManager.sceneLoaded -= HandleSceneLoaded;

        // sceneLoaded runs before Start, so only the opening flow is skipped.
        GameObject[] roots = scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            FlowSystem[] flows = roots[i].GetComponentsInChildren<FlowSystem>(true);
            for (int j = 0; j < flows.Length; j++)
            {
                flows[j].SkipSceneStart();
            }
        }
    }

    private IEnumerator OpenAfterLoad()
    {
        float deadline = Time.realtimeSinceStartup + LoadingTimeout;
        try
        {
            while (!hasLoadedScene || (GameServices.SceneFlow != null && GameServices.SceneFlow.IsTransitioning))
            {
                if (GameServices.SceneFlow == null || Time.realtimeSinceStartup >= deadline)
                {
                    Debug.LogError("The direct puzzle test could not finish loading its target scene.");
                    yield break;
                }

                if (!hasLoadedScene && !GameServices.SceneFlow.IsTransitioning)
                {
                    Debug.LogError("The direct puzzle test's target scene did not load.");
                    yield break;
                }
                yield return null;
            }

            if (!loadedScene.IsValid() || !loadedScene.isLoaded)
            {
                yield break;
            }

            PuzzleController controller = null;
            StarterAssets.ThirdPersonController player = null;
            GameObject[] roots = loadedScene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                if (player == null)
                {
                    player = roots[i].GetComponentInChildren<StarterAssets.ThirdPersonController>();
                }

                PuzzleController[] controllers = roots[i].GetComponentsInChildren<PuzzleController>();
                for (int j = 0; j < controllers.Length; j++)
                {
                    if (controllers[j].Definition == puzzleToOpen)
                    {
                        controller = controllers[j];
                        break;
                    }
                }
            }

            if (controller == null || player == null)
            {
                Debug.LogError($"The direct test could not find {puzzleToOpen.name} or its player in {loadedScene.name}.");
                yield break;
            }

            if (!controller.OpenPuzzle(player.gameObject))
            {
                Debug.LogError($"Could not open {puzzleToOpen.name}. Check the test profile's puzzle state and required items.");
            }
        }
        finally
        {
            Cancel();
        }
    }
}
