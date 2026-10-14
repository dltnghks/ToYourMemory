using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.UI;

public sealed class UITitleScene : UISceneBase
{
    [Header("Buttons")]
    [SerializeField] private Button gameStartButton;
    [SerializeField] private Button loadButton;
    [SerializeField] private UnityEngine.UI.Button albumButton;
    [SerializeField] private Button optionButton;
    [SerializeField] private Button exitButton;

    [Header("Popup Prefabs")]
    [SerializeField] private AlbumPopup albumPopupPrefab;
    [SerializeField] private UISettingPopup settingPopupPrefab;

    [Header("Audio")]
    [SerializeField] private SoundId titleBgmSoundId = SoundId.TitleBgm;
    [SerializeField] private SoundId selectSoundId = SoundId.UiSelect;
    [SerializeField] private SoundId confirmSoundId = SoundId.UiConfirm;
    [SerializeField] private SoundId cancelSoundId = SoundId.UiCancel;

    [Header("Selection")]
    [SerializeField] private GameObject gameStartSelectIcon;
    [SerializeField] private GameObject loadSelectIcon;
    [SerializeField] private GameObject albumSelectIcon;
    [SerializeField] private GameObject optionSelectIcon;
    [SerializeField] private GameObject exitSelectIcon;
    [SerializeField] private TMP_Text gameStartText;
    [SerializeField] private TMP_Text loadText;
    [SerializeField] private TMP_Text albumText;
    [SerializeField] private TMP_Text optionText;
    [SerializeField] private TMP_Text exitText;

    private ButtonSelection[] buttonSelections;
    private GameObject currentSelectedObject;

    private void OnEnable()
    {
        InitializeButtonSelections();
        AddButtonListeners();
        RefreshLoadAvailability();
        if (GameServices.Save != null) { GameServices.Save.OperationCompleted += HandleSaveCompleted; }
        PlayTitleBgm();

        if (!IsPopupOpen())
        {
            SelectDefaultButton();
        }

        RefreshSelection();
    }

    private void OnDisable()
    {
        RemoveButtonListeners();
        if (GameServices.Save != null) { GameServices.Save.OperationCompleted -= HandleSaveCompleted; }
    }

    private void Update()
    {
        EventSystem eventSystem = EventSystem.current;
        if (eventSystem == null)
        {
            return;
        }

        if (IsPopupOpen())
        {
            if (currentSelectedObject != null)
            {
                currentSelectedObject = null;
                ClearSelection();
            }

            return;
        }

        if (eventSystem.currentSelectedGameObject == null || !IsTitleButton(eventSystem.currentSelectedGameObject))
        {
            SelectDefaultButton();
        }

        if (currentSelectedObject == eventSystem.currentSelectedGameObject)
        {
            return;
        }

        RefreshSelection();
    }

    private void InitializeButtonSelections()
    {
        if (buttonSelections != null)
        {
            return;
        }

        buttonSelections = new[]
        {
            new ButtonSelection(gameStartButton, gameStartSelectIcon, gameStartText),
            new ButtonSelection(loadButton, loadSelectIcon, loadText),
            new ButtonSelection(albumButton, albumSelectIcon, albumText),
            new ButtonSelection(optionButton, optionSelectIcon, optionText),
            new ButtonSelection(exitButton, exitSelectIcon, exitText)
        };
    }

    public void SelectHoveredButton(Button button)
    {
        EventSystem eventSystem = EventSystem.current;
        if (!isActiveAndEnabled || eventSystem == null || button == null
            || !button.IsActive() || !button.IsInteractable() || IsPopupOpen())
        {
            return;
        }

        InitializeButtonSelections();
        if (!IsTitleButton(button.gameObject) || eventSystem.currentSelectedGameObject == button.gameObject)
        {
            return;
        }

        eventSystem.SetSelectedGameObject(button.gameObject);
        RefreshSelection();
    }

    private void SelectDefaultButton()
    {
        EventSystem eventSystem = EventSystem.current;
        if (eventSystem == null || gameStartButton == null || IsPopupOpen())
        {
            return;
        }

        if (IsTitleButton(eventSystem.currentSelectedGameObject))
        {
            return;
        }

        eventSystem.SetSelectedGameObject(gameStartButton.gameObject);
    }

    private void RefreshSelection()
    {
        EventSystem eventSystem = EventSystem.current;
        GameObject previousSelectedObject = currentSelectedObject;
        currentSelectedObject = eventSystem != null ? eventSystem.currentSelectedGameObject : null;

        if (buttonSelections == null)
        {
            return;
        }

        for (int i = 0; i < buttonSelections.Length; i++)
        {
            buttonSelections[i].SetSelected(currentSelectedObject);
        }

        if (previousSelectedObject != null && currentSelectedObject != null && currentSelectedObject != previousSelectedObject)
        {
            PlayUiSound(selectSoundId);
        }
    }

    private void ClearSelection()
    {
        if (buttonSelections == null)
        {
            return;
        }

        for (int i = 0; i < buttonSelections.Length; i++)
        {
            buttonSelections[i].SetSelected(null);
        }
    }

    private bool IsTitleButton(GameObject selectedObject)
    {
        if (selectedObject == null || buttonSelections == null)
        {
            return false;
        }

        for (int i = 0; i < buttonSelections.Length; i++)
        {
            if (buttonSelections[i].IsButton(selectedObject))
            {
                return true;
            }
        }

        return false;
    }

    private bool IsPopupOpen()
    {
        UIManager uiManager = GameServices.UI;
        return uiManager != null && uiManager.HasOpenPopup;
    }

    private void AddButtonListeners()
    {
        // Selection changes play the same sound for both hover and keyboard navigation.
        UIButtonSound.Configure(gameStartButton, confirmSoundId, SoundId.None);
        UIButtonSound.Configure(loadButton, confirmSoundId, SoundId.None);
        UIButtonSound.Configure(albumButton, confirmSoundId, SoundId.None);
        UIButtonSound.Configure(optionButton, confirmSoundId, SoundId.None);
        UIButtonSound.Configure(exitButton, cancelSoundId, SoundId.None);
        AddListener(gameStartButton, OnClickGameStart);
        AddListener(loadButton, OnClickLoad);
        AddListener(albumButton, OnClickAlbum);
        AddListener(optionButton, OnClickOption);
        AddListener(exitButton, OnClickExit);
    }

    private void RemoveButtonListeners()
    {
        RemoveListener(gameStartButton, OnClickGameStart);
        RemoveListener(loadButton, OnClickLoad);
        RemoveListener(albumButton, OnClickAlbum);
        RemoveListener(optionButton, OnClickOption);
        RemoveListener(exitButton, OnClickExit);
    }

    private void AddListener(Button button, UnityAction action)
    {
        if (button == null)
        {
            return;
        }

        button.onClick.AddListener(action);
    }

    private void RemoveListener(Button button, UnityAction action)
    {
        if (button == null)
        {
            return;
        }

        button.onClick.RemoveListener(action);
    }

    private void OnClickGameStart()
    {
        if (GameServices.Manager == null)
        {
            Debug.LogError("UITitleScene requires GameManager in the scene.");
            return;
        }

        GameServices.SceneFlow.StartNewGame();
    }

    private async void OnClickLoad()
    {
        SaveManager save = GameServices.Save;
        if (save == null) { return; }
        SaveResult result = await save.LoadLatestAsync();
        if (!result.Success) { EventBus.Publish(new InteractionBlockedEvent(result.Message)); }
    }

    private void RefreshLoadAvailability()
    {
        if (loadButton != null) { loadButton.interactable = GameServices.Save != null && !GameServices.Save.IsBusy && GameServices.Save.GetLatestSave() != null; }
    }

    private void HandleSaveCompleted(SaveResult result) => RefreshLoadAvailability();

    private void OnClickAlbum()
    {
        UIManager uiManager = GameServices.UI;
        if (uiManager == null)
        {
            Debug.LogError("UITitleScene requires UIManager.");
            return;
        }

        AlbumPopup popup = albumPopupPrefab != null
            ? uiManager.OpenPopup(albumPopupPrefab)
            : uiManager.OpenPopup<AlbumPopup>();
        if (popup != null)
        {
            currentSelectedObject = null;
            ClearSelection();
        }
    }

    private void OnClickOption()
    {
        if (GameServices.Manager == null)
        {
            Debug.LogError("UITitleScene requires GameManager in the scene.");
            return;
        }

        UIManager uiManager = GameServices.UI;
        if (uiManager == null)
        {
            Debug.LogError("UITitleScene requires UIManager.");
            return;
        }

        if (settingPopupPrefab != null)
        {
            uiManager.OpenPopup(settingPopupPrefab);
        }
        else
        {
            uiManager.OpenPopup<UISettingPopup>();
        }
        currentSelectedObject = null;
        ClearSelection();
    }

    private void OnClickExit()
    {
        UIManager uiManager = GameServices.UI;
        if (uiManager == null)
        {
            Debug.LogError("UITitleScene requires UIManager.");
            return;
        }

        uiManager.OpenPopup<ExitConfirmationPopup>();
        currentSelectedObject = null;
        ClearSelection();
    }

    private void PlayTitleBgm()
    {
        AudioManager audioManager = GameServices.Audio;
        if (audioManager == null || titleBgmSoundId == SoundId.None)
        {
            return;
        }

        audioManager.PlayBgm(titleBgmSoundId);
    }

    private void PlayUiSound(SoundId soundId)
    {
        AudioManager audioManager = GameServices.Audio;
        if (audioManager == null || soundId == SoundId.None)
        {
            return;
        }

        audioManager.Play(soundId);
    }

    private sealed class ButtonSelection
    {
        private readonly Button button;
        private readonly GameObject selectIcon;
        private readonly TMP_Text text;
        private readonly Color normalTextColor;

        public ButtonSelection(Button button, GameObject selectIcon, TMP_Text text)
        {
            this.button = button;
            this.selectIcon = selectIcon;
            this.text = text;
            normalTextColor = text != null ? text.color : Color.white;
        }

        public bool IsButton(GameObject selectedObject)
        {
            return button != null && button.gameObject == selectedObject;
        }

        public void SetSelected(GameObject selectedObject)
        {
            bool isSelected = IsButton(selectedObject);

            if (selectIcon != null)
            {
                selectIcon.SetActive(isSelected);
            }

            if (text != null)
            {
                text.color = isSelected ? Color.white : normalTextColor;
            }
        }
    }
}
