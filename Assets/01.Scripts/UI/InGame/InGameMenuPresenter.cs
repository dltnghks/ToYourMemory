using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

[DisallowMultipleComponent]
[RequireComponent(typeof(InGameInputGate))]
public sealed class InGameMenuPresenter : UIPresenterBase
{
    [Header("Audio")]
    [SerializeField] private SoundId confirmSoundId = SoundId.UiConfirm;
    [SerializeField] private SoundId cancelSoundId = SoundId.UiCancel;

    private InGameMenu menu;
    private readonly Dictionary<UIPopupBase, InGameMenuSection> menuPopupSections = new Dictionary<UIPopupBase, InGameMenuSection>();
    private UIPopupBase activeMenuPopup;
    private PuzzlePresentationGate presentationGate;

    public bool IsMenuInputAvailable => menu != null && menu.IsOpen && !menu.IsTransitioning &&
        menu.gameObject.activeInHierarchy && (presentationGate == null || presentationGate.IsUnlocked);

    public bool IsManagedMenuPopup(UIPopupBase popup)
    {
        return popup != null && popup == activeMenuPopup && menuPopupSections.ContainsKey(popup);
    }

    public bool TryToggleMenuSection(InGameMenuSection section)
    {
        InGameInputGate inputGate = GetComponent<InGameInputGate>();
        if (inputGate == null || !inputGate.CanUseMenuShortcuts || Manager == null)
        {
            return false;
        }

        if (IsMenuSectionOpen(section))
        {
            Manager.ClosePopup(activeMenuPopup);
            GameServices.Audio?.Play(cancelSoundId);
            return true;
        }

        switch (section)
        {
            case InGameMenuSection.ProgressMap:
                OpenProgressMap();
                break;
            case InGameMenuSection.Album:
                OpenAlbum();
                break;
            case InGameMenuSection.Inventory:
                OpenInventory();
                break;
            case InGameMenuSection.Settings:
                OpenSettings();
                break;
            default:
                return false;
        }

        bool opened = IsMenuSectionOpen(section);
        if (opened)
        {
            GameServices.Audio?.Play(confirmSoundId);
        }

        return opened;
    }

    private void OnEnable()
    {
        EventBus.Subscribe<GameStateChangedEvent>(HandleGameStateChanged);
        EventBus.Subscribe<DialogueStartedEvent>(HandleDialogueStarted);
        EventBus.Subscribe<DialogueEndedEvent>(HandleDialogueEnded);
        EventBus.Subscribe<PopupStackChangedEvent>(HandlePopupStackChanged);
        EventBus.Subscribe<PuzzleStateChangedEvent>(HandlePuzzleStateChanged);
        SceneManager.activeSceneChanged += HandleActiveSceneChanged;
        ResolvePresentationGate(SceneManager.GetActiveScene());
        RefreshMenuVisibility();
    }

    private void OnDisable()
    {
        EventBus.Unsubscribe<GameStateChangedEvent>(HandleGameStateChanged);
        EventBus.Unsubscribe<DialogueStartedEvent>(HandleDialogueStarted);
        EventBus.Unsubscribe<DialogueEndedEvent>(HandleDialogueEnded);
        EventBus.Unsubscribe<PopupStackChangedEvent>(HandlePopupStackChanged);
        EventBus.Unsubscribe<PuzzleStateChangedEvent>(HandlePuzzleStateChanged);
        SceneManager.activeSceneChanged -= HandleActiveSceneChanged;
        ClearMenuPopupTracking();

        if (menu != null)
        {
            menu.Hide();
        }
    }

    private void OnDestroy()
    {
        ClearMenuPopupTracking();

        if (menu != null)
        {
            Destroy(menu.gameObject);
        }
    }

    protected override void OnInitialize()
    {
        ResolvePresentationGate(SceneManager.GetActiveScene());
        CreateMenu();
        RefreshMenuVisibility();
    }

    private void HandleGameStateChanged(GameStateChangedEvent stateChangedEvent)
    {
        RefreshMenuVisibility();
    }

    private void HandleDialogueStarted(DialogueStartedEvent eventData)
    {
        RefreshMenuVisibility();
    }

    private void HandleDialogueEnded(DialogueEndedEvent eventData)
    {
        RefreshMenuVisibility();
    }

    private void HandlePopupStackChanged(PopupStackChangedEvent eventData)
    {
        if (eventData.Manager == Manager)
        {
            RefreshChapterTitle();
        }
    }

    private void HandleActiveSceneChanged(Scene previousScene, Scene nextScene)
    {
        ResolvePresentationGate(nextScene);
        RefreshMenuControls();
        RefreshChapterTitle();
    }

    private void HandlePuzzleStateChanged(PuzzleStateChangedEvent eventData)
    {
        if (presentationGate != null && eventData.Puzzle == presentationGate.UnlockPuzzle)
        {
            RefreshMenuControls();
        }
    }

    private void ResolvePresentationGate(Scene scene)
    {
        presentationGate = null;
        if (!scene.IsValid() || !scene.isLoaded)
        {
            return;
        }

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            presentationGate = root.GetComponentInChildren<PuzzlePresentationGate>();
            if (presentationGate != null)
            {
                return;
            }
        }
    }

    private void RefreshMenuControls()
    {
        menu?.SetControlsVisible(presentationGate == null || presentationGate.IsUnlocked);
    }

    private void CreateMenu()
    {
        if (menu != null || Manager == null || Manager.OverlayRoot == null)
        {
            return;
        }

        menu = Manager.CreateOverlay<InGameMenu>();
        if (menu == null)
        {
            return;
        }

        menu.Initialize(Manager);
        menu.SetButtonSounds(confirmSoundId, cancelSoundId);
        menu.Configure(OpenProgressMap, OpenAlbum, OpenInventory, OpenSettings, ExitGame);
        menu.SetSelectedSection(InGameMenuSection.None);
        RefreshMenuControls();
    }

    private void RefreshMenuVisibility()
    {
        if (menu == null)
        {
            return;
        }

        RefreshMenuControls();

        GameManager gameManager = GameServices.Manager;
        DialogueManager dialogue = GameServices.Dialogue;
        bool shouldShow = gameManager != null &&
                          (dialogue == null || !dialogue.IsPlaying) &&
                          (gameManager.CurrentState == GameState.Playing || gameManager.CurrentState == GameState.Paused);

        if (shouldShow)
        {
            menu.Show();
            RefreshChapterTitle();
            return;
        }

        menu.Hide();
        menu.SetSelectedSection(InGameMenuSection.None);
    }

    private void RefreshChapterTitle()
    {
        if (menu == null)
        {
            return;
        }

        DataRegistry dataRegistry = GameServices.Data;
        if (dataRegistry == null)
        {
            menu.SetChapterTitle(string.Empty);
            menu.SetHintChapter(ChapterId.None);
            return;
        }

        Scene activeScene = SceneManager.GetActiveScene();
        SceneId sceneId = dataRegistry.GetSceneIdByPath(activeScene.path);
        ChapterDefinition chapter = dataRegistry.GetChapterByScene(sceneId);

        if (chapter == null || string.IsNullOrWhiteSpace(chapter.DisplayName))
        {
            menu.SetChapterTitle(string.Empty);
            menu.SetHintChapter(ChapterId.None);
            return;
        }

        menu.SetChapterTitle($"EP. {(int)chapter.ChapterId} - {chapter.DisplayName}");
        GameManager gameManager = GameServices.Manager;
        bool canInteractWithHint = gameManager != null && gameManager.CurrentState == GameState.Playing &&
                                   (Manager == null || !Manager.HasOpenPopup);
        menu.SetHintChapter(chapter.ChapterId);
        menu.SetHintInteractable(canInteractWithHint);
    }

    private void OpenProgressMap()
    {
        OpenInGamePopup(InGameMenuSection.ProgressMap);
    }

    private void OpenAlbum()
    {
        if (Manager == null || IsMenuSectionOpen(InGameMenuSection.Album))
        {
            return;
        }

        AlbumPopup popup = Manager.OpenPopup<AlbumPopup>();
        if (popup != null)
        {
            SelectMenuPopup(popup, InGameMenuSection.Album);
        }
    }

    private void OpenInventory()
    {
        if (Manager == null)
        {
            return;
        }

        if (IsMenuSectionOpen(InGameMenuSection.Inventory))
        {
            return;
        }

        InventoryPopup popup = Manager.OpenPopup<InventoryPopup>();
        if (popup == null)
        {
            return;
        }

        popup.SetInventory(GameServices.Inventory);
        SelectMenuPopup(popup, InGameMenuSection.Inventory);
    }

    private void OpenSettings()
    {
        if (Manager == null)
        {
            Debug.LogError("InGameMenuPresenter requires UIManager.", this);
            return;
        }

        if (IsMenuSectionOpen(InGameMenuSection.Settings))
        {
            return;
        }

        UISettingPopup popup = Manager.OpenPopup<UISettingPopup>();
        if (popup != null)
        {
            SelectMenuPopup(popup, InGameMenuSection.Settings);
        }
    }

    private void OpenInGamePopup(InGameMenuSection section)
    {
        if (Manager == null)
        {
            return;
        }

        if (IsMenuSectionOpen(section))
        {
            return;
        }

        InGameMenuPopup popup = Manager.OpenPopup<InGameMenuPopup>();
        if (popup != null)
        {
            SelectMenuPopup(popup, section);
        }
    }

    private void SelectMenuPopup(UIPopupBase popup, InGameMenuSection section)
    {
        if (popup == null)
        {
            return;
        }

        if (!menuPopupSections.ContainsKey(popup))
        {
            popup.VisibilityChanged += HandleMenuPopupVisibilityChanged;
        }

        menuPopupSections[popup] = section;
        if (activeMenuPopup == popup)
        {
            RefreshSelectedMenuSection();
            return;
        }

        UIPopupBase previousPopup = activeMenuPopup;
        activeMenuPopup = popup;

        if (previousPopup != null && previousPopup.IsOpen)
        {
            Manager.ClosePopup(previousPopup);
        }

        RefreshSelectedMenuSection();
    }

    private void HandleMenuPopupVisibilityChanged(UIBase popup, bool isVisible)
    {
        if (!(popup is UIPopupBase menuPopup) || !menuPopupSections.ContainsKey(menuPopup))
        {
            return;
        }

        if (isVisible)
        {
            SelectMenuPopup(menuPopup, menuPopupSections[menuPopup]);
            return;
        }

        if (activeMenuPopup == menuPopup)
        {
            activeMenuPopup = null;
        }

        RefreshSelectedMenuSection();
    }

    private void RefreshSelectedMenuSection()
    {
        if (menu == null)
        {
            return;
        }

        if (activeMenuPopup == null ||
            !activeMenuPopup.IsOpen ||
            !menuPopupSections.TryGetValue(activeMenuPopup, out InGameMenuSection section))
        {
            activeMenuPopup = null;
            menu.SetSelectedSection(InGameMenuSection.None);
            return;
        }

        menu.SetSelectedSection(section);
    }

    private void ClearMenuPopupTracking()
    {
        foreach (UIPopupBase popup in menuPopupSections.Keys)
        {
            if (popup != null)
            {
                popup.VisibilityChanged -= HandleMenuPopupVisibilityChanged;
            }
        }

        menuPopupSections.Clear();
        activeMenuPopup = null;

        if (menu != null)
        {
            menu.SetSelectedSection(InGameMenuSection.None);
        }
    }

    private bool IsMenuSectionOpen(InGameMenuSection section)
    {
        return activeMenuPopup != null &&
               activeMenuPopup.IsOpen &&
               menuPopupSections.TryGetValue(activeMenuPopup, out InGameMenuSection activeSection) &&
               activeSection == section;
    }

    private void ExitGame()
    {
        UIManager uiManager = GameServices.UI;
        if (uiManager == null)
        {
            Debug.LogError("InGameMenuPresenter requires UIManager.");
            return;
        }

        uiManager.OpenPopup<ExitConfirmationPopup>();
    }

}
