using UnityEngine;
using UnityEngine.SceneManagement;

[DisallowMultipleComponent]
public sealed class InGameMenuPresenter : UIPresenterBase
{
    private const string DefaultMenuResourcePath = "UI/InGame/InGameMenu";
    private const string DefaultProgressMapPopupResourcePath = "UI/Popup/InGame/ProgressMapPopup";
    private const string DefaultAlbumPopupResourcePath = "UI/Popup/InGame/AlbumPopup";
    private const string DefaultInventoryPopupResourcePath = "UI/Popup/UIInventory/InventoryPopup";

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

    private void OnEnable()
    {
        EventBus.Subscribe<GameStateChangedEvent>(HandleGameStateChanged);
        SceneManager.activeSceneChanged += HandleActiveSceneChanged;
    }

    private void OnDisable()
    {
        EventBus.Unsubscribe<GameStateChangedEvent>(HandleGameStateChanged);
        SceneManager.activeSceneChanged -= HandleActiveSceneChanged;

        if (menu != null)
        {
            menu.Hide();
        }
    }

    private void OnDestroy()
    {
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
        OpenInGamePopup(GetProgressMapPopupResourcePath());
    }

    private void OpenAlbum()
    {
        OpenInGamePopup(GetAlbumPopupResourcePath());
    }

    private void OpenInventory()
    {
        if (Manager == null)
        {
            return;
        }

        InventoryPopup popup = Manager.OpenPopup<InventoryPopup>(GetInventoryPopupResourcePath());
        if (popup == null)
        {
            return;
        }

        popup.SetInventory(GameServices.Inventory);
        PlaySound(confirmSoundId);
    }

    private void OpenSettings()
    {
        if (Manager == null || settingPopupPrefab == null)
        {
            Debug.LogError("InGameMenuPresenter requires a setting popup prefab.", this);
            return;
        }

        UISettingPopup popup = Manager.OpenPopup(settingPopupPrefab);
        if (popup != null)
        {
            PlaySound(confirmSoundId);
        }
    }

    private void OpenInGamePopup(string resourcesPath)
    {
        if (Manager == null)
        {
            return;
        }

        InGameMenuPopup popup = Manager.OpenPopup<InGameMenuPopup>(resourcesPath);
        if (popup != null)
        {
            PlaySound(confirmSoundId);
        }
    }

    private void ExitGame()
    {
        PlaySound(cancelSoundId);

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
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
