using UnityEngine;

[CreateAssetMenu(menuName = "ToYourMemory/Tutorial Definition", fileName = "TutorialDefinition")]
public sealed class TutorialDefinition : ScriptableObject
{
    [SerializeField] private string tutorialId;
    [SerializeField] private string title;
    [TextArea(2, 5)]
    [SerializeField] private string body;
    [SerializeField] private string confirmLabel = "확인";
    [SerializeField] private TutorialPopupView popupPrefab;

    public string TutorialId => tutorialId;
    public string Title => title;
    public string Body => body;
    public string ConfirmLabel => confirmLabel;
    public TutorialPopupView PopupPrefab => popupPrefab;
}
