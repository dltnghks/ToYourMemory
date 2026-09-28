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
    [SerializeField] private Button optionButton;
    [SerializeField] private Button exitButton;

    [Header("Popups")]
    [SerializeField] private UISettingPopup settingPopupPrefab;

    [Header("Audio")]
    [SerializeField] private SoundId titleBgmSoundId = SoundId.TitleBgm;
    [SerializeField] private SoundId selectSoundId = SoundId.UiSelect;
    [SerializeField] private SoundId confirmSoundId = SoundId.UiConfirm;
    [SerializeField] private SoundId cancelSoundId = SoundId.UiCancel;

    [Header("Selection")]
    [SerializeField] private GameObject gameStartSelectIcon;
    [SerializeField] private GameObject loadSelectIcon;
    [SerializeField] private GameObject optionSelectIcon;
    [SerializeField] private GameObject exitSelectIcon;
    [SerializeField] private TMP_Text gameStartText;
    [SerializeField] private TMP_Text loadText;
    [SerializeField] private TMP_Text optionText;
    [SerializeField] private TMP_Text exitText;

    private ButtonSelection[] buttonSelections;
    private GameObject currentSelectedObject;

    private void OnEnable()
    {
        InitializeButtonSelections();
        AddButtonListeners();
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
            new ButtonSelection(optionButton, optionSelectIcon, optionText),
            new ButtonSelection(exitButton, exitSelectIcon, exitText)
        };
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

        if (currentSelectedObject != null && currentSelectedObject != previousSelectedObject)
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
        AddListener(gameStartButton, OnClickGameStart);
        AddListener(loadButton, OnClickLoad);
        AddListener(optionButton, OnClickOption);
        AddListener(exitButton, OnClickExit);
    }

    private void RemoveButtonListeners()
    {
        RemoveListener(gameStartButton, OnClickGameStart);
        RemoveListener(loadButton, OnClickLoad);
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
        PlayUiSound(confirmSoundId);

        if (GameServices.Manager == null)
        {
            Debug.LogError("UITitleScene requires GameManager in the scene.");
            return;
        }

        GameServices.SceneFlow.StartNewGame();
    }

    private void OnClickLoad()
    {
        PlayUiSound(confirmSoundId);
        Debug.Log("Load is not implemented yet.");
    }

    private void OnClickOption()
    {
        PlayUiSound(confirmSoundId);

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

        if (settingPopupPrefab == null)
        {
            Debug.LogError("Setting popup prefab is not assigned.");
            return;
        }

        uiManager.OpenPopup(settingPopupPrefab);
        currentSelectedObject = null;
        ClearSelection();
    }

    private void OnClickExit()
    {
        PlayUiSound(cancelSoundId);

        UIManager uiManager = GameServices.UI;
        if (uiManager == null)
        {
            Debug.LogError("UITitleScene requires UIManager.");
            return;
        }

        uiManager.OpenPopup<ExitConfirmationPopup>("UI/Popup/System/ExitConfirmationPopup");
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
