using UnityEngine;
using UnityEngine.EventSystems;

[DisallowMultipleComponent]
public sealed class ChapterTravelConfirmationPopup : InGameMenuPopup
{
    [SerializeField] private UnityEngine.UI.Button confirmButton;
    [SerializeField] private UnityEngine.UI.Button cancelButton;
    [SerializeField] private TMPro.TMP_Text destinationText;

    private ProgressMapPopup sourceMap;
    private ChapterId destination;
    private bool hasPendingTravel;

    public ChapterId Destination => destination;

    protected override void Awake()
    {
        base.Awake();
        BindButtons();
    }

    internal bool Prepare(ProgressMapPopup source, ChapterId chapterId)
    {
        if (IsOpen || IsTransitioning || source == null || Manager == null || source.Manager != Manager)
        {
            return false;
        }

        sourceMap = source;
        destination = chapterId;
        hasPendingTravel = true;
        ChapterDefinition chapter = GameServices.Data != null ? GameServices.Data.GetChapter(chapterId) : null;
        if (destinationText != null)
        {
            string chapterName = chapter != null && !string.IsNullOrWhiteSpace(chapter.DisplayName)
                ? chapter.DisplayName.Trim() : "선택한 챕터";
            char lastCharacter = chapterName[chapterName.Length - 1];
            int finalConsonant = lastCharacter >= '가' && lastCharacter <= '힣' ? (lastCharacter - '가') % 28 : -1;
            // No final consonant, or a final ㄹ, takes 로 instead of 으로.
            string particle = finalConsonant == 0 || finalConsonant == 8 ? "로" : "으로";
            destinationText.text = $"[{chapterName}]{particle} 이동하시겠습니까?";
        }
        return true;
    }

    protected override void OnShow()
    {
        base.OnShow();
        BindButtons();
        if (cancelButton != null && EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(cancelButton.gameObject);
        }
    }

    protected override void OnHide()
    {
        ReleaseRequest();
        base.OnHide();
    }

    private void OnDisable()
    {
        ReleaseRequest();
    }

    private void OnDestroy()
    {
        ReleaseRequest();
        if (confirmButton != null)
        {
            confirmButton.onClick.RemoveListener(HandleConfirmClicked);
        }
        if (cancelButton != null)
        {
            cancelButton.onClick.RemoveListener(CancelTravel);
        }
    }

    public bool ConfirmTravel()
    {
        if (!hasPendingTravel || !IsOpen || PresentationState != UIPresentationState.Visible ||
            sourceMap == null || Manager == null || Manager.TopPopup != this)
        {
            return false;
        }

        hasPendingTravel = false;
        bool travelling = sourceMap.ConfirmTravelTo(this, destination);
        Close();
        return travelling;
    }

    public void CancelTravel()
    {
        ReleaseRequest();
        Close();
    }

    public override bool HandleBack()
    {
        CancelTravel();
        return true;
    }

    internal void CancelFor(ProgressMapPopup source)
    {
        if (sourceMap == source)
        {
            CancelTravel();
        }
    }

    private void ReleaseRequest()
    {
        hasPendingTravel = false;
        ProgressMapPopup source = sourceMap;
        sourceMap = null;
        if (source != null)
        {
            source.ReleaseTravelConfirmation(this);
        }
    }

    private void HandleConfirmClicked()
    {
        ConfirmTravel();
    }

    private void BindButtons()
    {
        if (confirmButton != null)
        {
            confirmButton.onClick.RemoveListener(HandleConfirmClicked);
            confirmButton.onClick.AddListener(HandleConfirmClicked);
        }
        if (cancelButton != null)
        {
            cancelButton.onClick.RemoveListener(CancelTravel);
            cancelButton.onClick.AddListener(CancelTravel);
        }
    }
}
