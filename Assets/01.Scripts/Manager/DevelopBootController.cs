using UnityEngine;

[DisallowMultipleComponent]
public sealed class DevelopBootController : MonoBehaviour
{
    [SerializeField] private BootStartMode startMode = BootStartMode.Chapter;
    [SerializeField] private ChapterId developmentChapter = ChapterId.Attic;
    [SerializeField] private string developmentEndingId = "normal";

    private void Start()
    {
        if (GameManager.Instance == null)
        {
            Debug.LogError("DevelopBootController requires GameManager in the scene.");
            return;
        }

        StartDevelopmentFlow();
    }

    private void StartDevelopmentFlow()
    {
        SceneFlowManager sceneFlow = GameManager.Instance.SceneFlow;
        switch (startMode)
        {
            case BootStartMode.Title:
                sceneFlow.LoadTitle();
                break;
            case BootStartMode.ChapterSelect:
                sceneFlow.LoadChapterSelect();
                break;
            case BootStartMode.Chapter:
                sceneFlow.LoadChapter(developmentChapter);
                break;
            case BootStartMode.Ending:
                sceneFlow.LoadEnding(developmentEndingId);
                break;
            case BootStartMode.StayInBoot:
                break;
            default:
                sceneFlow.LoadTitle();
                break;
        }
    }
}
