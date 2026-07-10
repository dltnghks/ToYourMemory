#if UNITY_EDITOR
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class GameManagerBootstrapper
{
    private const string ManagersName = "@Managers";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Initialize()
    {
        if (GameManager.Instance != null)
        {
            return;
        }

        Scene activeScene = EditorSceneManager.GetActiveScene();
        if (activeScene.name == "Boot" || activeScene.name == "DevelopBoot")
        {
            return;
        }

        GameObject managers = GameObject.Find(ManagersName);
        if (managers == null)
        {
            managers = new GameObject(ManagersName);
        }

        GetOrAddComponent<SceneFlowManager>(managers);
        GetOrAddComponent<DataRegistry>(managers);
        GetOrAddComponent<ResourceManager>(managers);
        GetOrAddComponent<LocalizationManager>(managers);
        GetOrAddComponent<UIManager>(managers);
        GetOrAddComponent<CursorManager>(managers);
        GetOrAddComponent<AudioManager>(managers);
        GetOrAddComponent<InventoryManager>(managers);
        GetOrAddComponent<InventoryUIController>(managers);
        GetOrAddComponent<GameManager>(managers);
    }

    private static T GetOrAddComponent<T>(GameObject gameObject) where T : Component
    {
        if (gameObject.TryGetComponent(out T component))
        {
            return component;
        }

        return gameObject.AddComponent<T>();
    }
}
#endif
