using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

[DisallowMultipleComponent]
public sealed class SceneFlowManager : MonoBehaviour
{
    [SerializeField] private string titleSceneName = "Title";
    [SerializeField] private string chapterSelectSceneName = "ChapterSelect";
    [SerializeField] private string endingSceneName = "Ending";

    public string CurrentChapterId { get; private set; }
    public bool IsLoading { get; private set; }

    public void LoadTitle()
    {
        CurrentChapterId = string.Empty;
        LoadScene(titleSceneName, GameState.Title);
    }

    public void LoadChapterSelect()
    {
        CurrentChapterId = string.Empty;
        LoadScene(chapterSelectSceneName, GameState.ChapterSelect);
    }

    public void LoadChapter(string chapterId)
    {
        ChapterDefinition chapter = GameManager.Instance.Data.GetChapter(chapterId);
        if (chapter == null)
        {
            Debug.LogError($"Chapter not found: {chapterId}");
            return;
        }

        CurrentChapterId = chapter.ChapterId;
        EventBus.Publish(new ChapterLoadRequestedEvent(chapter.ChapterId, chapter.SceneName));
        LoadScene(chapter.SceneName, GameState.Playing);
    }

    public void LoadEnding(string endingId)
    {
        EventBus.Publish(new EndingRequestedEvent(endingId));
        LoadScene(endingSceneName, GameState.Ending);
    }

    public void ReloadActiveScene()
    {
        LoadScene(SceneManager.GetActiveScene().name, GameManager.Instance.CurrentState);
    }

    private void LoadScene(string sceneName, GameState stateAfterLoad)
    {
        if (string.IsNullOrWhiteSpace(sceneName))
        {
            Debug.LogError("Scene name is empty.");
            return;
        }

        if (IsLoading)
        {
            return;
        }

        StartCoroutine(LoadSceneRoutine(sceneName, stateAfterLoad));
    }

    private IEnumerator LoadSceneRoutine(string sceneName, GameState stateAfterLoad)
    {
        IsLoading = true;
        GameManager.Instance.SetState(GameState.Cutscene);

        AsyncOperation operation = SceneManager.LoadSceneAsync(sceneName);
        if (operation == null)
        {
            Debug.LogError($"Failed to load scene: {sceneName}");
            IsLoading = false;
            GameManager.Instance.SetState(GameState.Playing);
            yield break;
        }

        while (!operation.isDone)
        {
            yield return null;
        }

        IsLoading = false;
        GameManager.Instance.SetState(stateAfterLoad);
    }
}


