using UnityEngine;

public static class CoreBootstrapper
{
    private const string CoreName = "__Core";

    private static bool initialized;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Initialize()
    {
        EnsureInitialized();
    }

    public static void EnsureInitialized()
    {
        if (initialized)
        {
            return;
        }

        GameManager gameManager = Object.FindAnyObjectByType<GameManager>();
        GameObject core = ResolveCoreHost(gameManager);
        EnsureCoreServices(core);
        RemoveLegacySettingsManagers(core);

        if (gameManager == null)
        {
            core.AddComponent<GameManager>();
        }

        Object.DontDestroyOnLoad(core);
        initialized = true;
    }

    public static void EnsureServices(GameObject core)
    {
        if (core == null)
        {
            return;
        }

        EnsureCoreServices(core);
        Object.DontDestroyOnLoad(core);
    }

    private static GameObject ResolveCoreHost(GameManager gameManager)
    {
        if (gameManager != null)
        {
            gameManager.gameObject.name = CoreName;
            return gameManager.gameObject;
        }

        GameObject core = GameObject.Find(CoreName);
        if (core != null)
        {
            return core;
        }

        return new GameObject(CoreName);
    }

    private static void EnsureCoreServices(GameObject core)
    {
        EnsureComponent<SceneFlowManager>(core, "SceneFlow");
        EnsureComponent<DataRegistry>(core, "Data");
        EnsureComponent<ResourceManager>(core, "Resources");
        EnsureComponent<UIManager>(core, "UI");
        EnsureComponent<CursorManager>(core, "UI");
        EnsureComponent<AudioManager>(core, "Audio");
        EnsureComponent<InventoryManager>(core, "Inventory");
        EnsureComponent<AlbumCollection>(core, "Album");
        EnsureComponent<PuzzleProgressManager>(core, "Progress");
        EnsureComponent<FlowProgressManager>(core, "Progress");
        EnsureComponent<DialogueManager>(core, "Dialogue");
        EnsureComponent<SequenceRunner>(core, "Sequence");
        EnsureComponent<SettingsManager>(core, "Settings");
        EnsureComponent<SaveManager>(core, "Save");
    }

    private static void RemoveLegacySettingsManagers(GameObject core)
    {
        SettingsManager[] settingsManagers = Object.FindObjectsByType<SettingsManager>(FindObjectsInactive.Include);
        for (int i = 0; i < settingsManagers.Length; i++)
        {
            SettingsManager settingsManager = settingsManagers[i];
            if (settingsManager != null && !settingsManager.transform.IsChildOf(core.transform) && settingsManager.gameObject != core)
            {
                Object.Destroy(settingsManager);
            }
        }
    }

    private static T EnsureComponent<T>(GameObject core, string systemName) where T : Component
    {
        T existingComponent = core.GetComponentInChildren<T>(true);
        if (existingComponent != null)
        {
            return existingComponent;
        }

        GameObject systemObject = EnsureSystemObject(core, systemName);
        return systemObject.AddComponent<T>();
    }

    private static GameObject EnsureSystemObject(GameObject core, string systemName)
    {
        Transform systemTransform = core.transform.Find(systemName);
        if (systemTransform != null)
        {
            return systemTransform.gameObject;
        }

        GameObject systemObject = new GameObject(systemName);
        systemObject.transform.SetParent(core.transform);
        return systemObject;
    }
}
