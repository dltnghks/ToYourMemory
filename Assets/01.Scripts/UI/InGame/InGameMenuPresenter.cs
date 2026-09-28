using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

[DisallowMultipleComponent]
public sealed class InGameMenuPresenter : UIPresenterBase
{
    private const string DefaultMenuResourcePath = "UI/InGame/InGameMenu";
    private const string DefaultProgressMapPopupResourcePath = "UI/Popup/InGame/ProgressMapPopup";
    private const string DefaultAlbumPopupResourcePath = "UI/Popup/InGame/AlbumPopup";
    private const string DefaultInventoryPopupResourcePath = "UI/Popup/UIInventory/InventoryPopup";
    private const string ExitConfirmationPopupResourcePath = "UI/Popup/System/ExitConfirmationPopup";

    [Header("Resources")]
    [SerializeField] private string menuResourcePath = DefaultMenuResourcePath;
    [SerializeField] private string progressMapPopupResourcePath = DefaultProgressMapPopupResourcePath;
    [SerializeField] private string albumPopupResourcePath = DefaultAlbumPopupResourcePath;
    [SerializeField] private string inventoryPopupResourcePath = DefaultInventoryPopupResourcePath;

    [Header("Popup References")]
    [SerializeField] private UISettingPopup settingPopupPrefab;

    [Header("Audio")]
    [SerializeField] private SoundId confirmSoundId = SoundId.UiConfirm;
    [SerializeField] private SoundId cancelSoundId = SoundId.UiCancel;

    private InGameMenu menu;
    private readonly Dictionary<UIPopupBase, InGameMenuSection> menuPopupSections = new Dictionary<UIPopupBase, InGameMenuSection>();
    private UIPopupBase activeMenuPopup;

    private void OnEnable()
    {
        EventBus.Subscribe<GameStateChangedEvent>(HandleGameStateChanged);
        SceneManager.activeSceneChanged += HandleActiveSceneChanged;
    }

    private void OnDisable()
    {
        EventBus.Unsubscribe<GameStateChangedEvent>(HandleGameStateChanged);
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
        CreateMenu();
        RefreshMenuVisibility();
    }

    private void HandleGameStateChanged(GameStateChangedEvent stateChangedEvent)
    {
        RefreshMenuVisibility();
    }

    private void HandleActiveSceneChanged(Scene previousScene, Scene nextScene)
    {
        RefreshChapterTitle();
    }

    private void CreateMenu()
    {
        if (menu != null || Manager == null || Manager.OverlayRoot == null)
        {
            return;
        }

        ResourceManager resourceManager = GameServices.Resources;
        if (resourceManager == null)
        {
            Debug.LogError("InGameMenuPresenter requires ResourceManager.", this);
            return;
        }

        menu = resourceManager.InstantiatePrefab<InGameMenu>(GetMenuResourcePath(), Manager.OverlayRoot);
        if (menu == null)
        {
            return;
        }

        menu.Initialize(Manager);
        menu.Configure(OpenProgressMap, OpenAlbum, OpenInventory, OpenSettings, ExitGame);
        menu.SetSelectedSection(InGameMenuSection.None);
    }

    private void RefreshMenuVisibility()
    {
        if (menu == null)
        {
            return;
        }

        GameManager gameManager = GameServices.Manager;
        bool shouldShow = gameManager != null &&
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
            return;
        }

        Scene activeScene = SceneManager.GetActiveScene();
        SceneId sceneId = dataRegistry.GetSceneIdByPath(activeScene.path);
        ChapterDefinition chapter = dataRegistry.GetChapterByScene(sceneId);

        if (chapter == null || string.IsNullOrWhiteSpace(chapter.DisplayName))
        {
            menu.SetChapterTitle(string.Empty);
            return;
        }

        menu.SetChapterTitle($"EP. {(int)chapter.ChapterId} - {chapter.DisplayName}");
    }

    private void OpenProgressMap()
    {
        OpenInGamePopup(GetProgressMapPopupResourcePath(), InGameMenuSection.ProgressMap);
    }

    private void OpenAlbum()
    {
        if (Manager == null || IsMenuSectionOpen(InGameMenuSection.Album))
        {
            return;
        }

        AlbumPopup popup = Manager.OpenPopup<AlbumPopup>(GetAlbumPopupResourcePath());
        if (popup != null)
        {
            SelectMenuPopup(popup, InGameMenuSection.Album);
            PlaySound(confirmSoundId);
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

        InventoryPopup popup = Manager.OpenPopup<InventoryPopup>(GetInventoryPopupResourcePath());
        if (popup == null)
        {
            return;
        }

        popup.SetInventory(GameServices.Inventory);
        SelectMenuPopup(popup, InGameMenuSection.Inventory);
        PlaySound(confirmSoundId);
    }

    private void OpenSettings()
    {
        if (Manager == null || settingPopupPrefab == null)
        {
            Debug.LogError("InGameMenuPresenter requires a setting popup prefab.", this);
            return;
        }

        if (IsMenuSectionOpen(InGameMenuSection.Settings))
        {
            return;
        }

        UISettingPopup popup = Manager.OpenPopup(settingPopupPrefab);
        if (popup != null)
        {
            SelectMenuPopup(popup, InGameMenuSection.Settings);
            PlaySound(confirmSoundId);
        }
    }

    private void OpenInGamePopup(string resourcesPath, InGameMenuSection section)
    {
        if (Manager == null)
        {
            return;
        }

        if (IsMenuSectionOpen(section))
        {
            return;
        }

        InGameMenuPopup popup = Manager.OpenPopup<InGameMenuPopup>(resourcesPath);
        if (popup != null)
        {
            SelectMenuPopup(popup, section);
            PlaySound(confirmSoundId);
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
        PlaySound(cancelSoundId);

        UIManager uiManager = GameServices.UI;
        if (uiManager == null)
        {
            Debug.LogError("InGameMenuPresenter requires UIManager.");
            return;
        }

        uiManager.OpenPopup<ExitConfirmationPopup>(ExitConfirmationPopupResourcePath);
    }

    private void PlaySound(SoundId soundId)
    {
        AudioManager audioManager = GameServices.Audio;
        if (audioManager != null && soundId != SoundId.None)
        {
            audioManager.Play(soundId);
        }
    }

    private string GetMenuResourcePath()
    {
        return string.IsNullOrWhiteSpace(menuResourcePath) ? DefaultMenuResourcePath : menuResourcePath;
    }

    private string GetProgressMapPopupResourcePath()
    {
        return string.IsNullOrWhiteSpace(progressMapPopupResourcePath)
            ? DefaultProgressMapPopupResourcePath
            : progressMapPopupResourcePath;
    }

    private string GetAlbumPopupResourcePath()
    {
        return string.IsNullOrWhiteSpace(albumPopupResourcePath) ? DefaultAlbumPopupResourcePath : albumPopupResourcePath;
    }

    private string GetInventoryPopupResourcePath()
    {
        return string.IsNullOrWhiteSpace(inventoryPopupResourcePath)
            ? DefaultInventoryPopupResourcePath
            : inventoryPopupResourcePath;
    }
}
