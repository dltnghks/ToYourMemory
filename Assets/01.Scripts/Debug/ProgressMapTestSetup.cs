using System.Collections;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class ProgressMapTestSetup : MonoBehaviour
{
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    [SerializeField] private ChapterId lastCompletedChapter = ChapterId.Stairs;

    private IEnumerator Start()
    {
        yield return null;
        if (GameServices.Data == null || GameServices.SceneFlow == null || GameServices.Save == null)
        {
            Debug.LogError("ProgressMapTestSetup requires the core services.", this);
            yield break;
        }

        if (GameServices.Data.GetSceneIdByPath(gameObject.scene.path) != SceneId.TestScene)
        {
            yield break;
        }

        // Keep synthetic progress out of both manual saves and autosaves, including after test travel.
        GameServices.Save.enabled = false;
        GameServices.SceneFlow.ConfigureCompletedChaptersForDevelopment(lastCompletedChapter);
    }
#endif
}
