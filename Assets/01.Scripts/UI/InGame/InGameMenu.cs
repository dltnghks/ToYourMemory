using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public enum InGameMenuSection
{
    None,
    ProgressMap,
    Album,
    Inventory,
    Settings,
}

[DisallowMultipleComponent]
public sealed class InGameMenu : UIBase
{
    [Header("Chapter")]
    [SerializeField] private GameObject chapterHeader;
    [SerializeField] private TMP_Text chapterNameText;

    [Header("Menu")]
    [SerializeField] private Button progressMapButton;
    [SerializeField] private Button albumButton;
    [SerializeField] private Button inventoryButton;
    [SerializeField] private Button settingButton;
    [SerializeField] private Button exitButton;

    [Header("State Visuals")]
    [SerializeField] private UIButtonStateVisual progressMapVisual;
    [SerializeField] private UIButtonStateVisual albumVisual;
    [SerializeField] private UIButtonStateVisual inventoryVisual;
    [SerializeField] private UIButtonStateVisual settingVisual;

    private Action openProgressMap;
    private Action openAlbum;
    private Action openInventory;
    private Action openSettings;
    private Action exitGame;

    protected override void Awake()
    {
        base.Awake();
        BindButtons();
    }

    private void OnEnable()
    {
        BindButtons();
    }

    public void Configure(
        Action progressMapAction,
        Action albumAction,
        Action inventoryAction,
        Action settingAction,
        Action exitAction)
    {
        openProgressMap = progressMapAction;
        openAlbum = albumAction;
        openInventory = inventoryAction;
        openSettings = settingAction;
        exitGame = exitAction;
        BindButtons();
    }

    public void SetChapterTitle(string title)
    {
        bool shouldShow = !string.IsNullOrWhiteSpace(title);

        if (chapterHeader != null)
        {
            chapterHeader.SetActive(shouldShow);
        }

        if (chapterNameText != null)
        {
            chapterNameText.text = shouldShow ? title : string.Empty;
        }
    }

    public void SetSelectedSection(InGameMenuSection section)
    {
        SetSelected(progressMapVisual, section == InGameMenuSection.ProgressMap);
        SetSelected(albumVisual, section == InGameMenuSection.Album);
        SetSelected(inventoryVisual, section == InGameMenuSection.Inventory);
        SetSelected(settingVisual, section == InGameMenuSection.Settings);
    }

    private void BindButtons()
    {
        BindButton(progressMapButton, OpenProgressMap);
        BindButton(albumButton, OpenAlbum);
        BindButton(inventoryButton, OpenInventory);
        BindButton(settingButton, OpenSettings);
        BindButton(exitButton, ExitGame);
    }

    private void BindButton(Button button, UnityEngine.Events.UnityAction action)
    {
        if (button == null)
        {
            return;
        }

        button.onClick.RemoveListener(action);
        button.onClick.AddListener(action);
    }

    private void SetSelected(UIButtonStateVisual visual, bool selected)
    {
        if (visual != null)
        {
            visual.SetSelected(selected);
        }
    }

    private void OpenProgressMap()
    {
        openProgressMap?.Invoke();
    }

    private void OpenAlbum()
    {
        openAlbum?.Invoke();
    }

    private void OpenInventory()
    {
        openInventory?.Invoke();
    }

    private void OpenSettings()
    {
        openSettings?.Invoke();
    }

    private void ExitGame()
    {
        exitGame?.Invoke();
    }
}
