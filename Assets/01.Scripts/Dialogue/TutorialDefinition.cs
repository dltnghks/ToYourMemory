using System.Collections.Generic;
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
    [Tooltip("Pages shown after the first popup. The tutorial completes after the last page closes.")]
    [SerializeField] private TutorialPopupView[] additionalPages = new TutorialPopupView[0];

    public string TutorialId => tutorialId;
    public string Title => title;
    public string Body => body;
    public string ConfirmLabel => confirmLabel;
    public TutorialPopupView PopupPrefab => popupPrefab;
    public IReadOnlyList<TutorialPopupView> AdditionalPages => additionalPages;
}
