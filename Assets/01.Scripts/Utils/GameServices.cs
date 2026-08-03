using UnityEngine;

public static class GameServices
{
    private const string ManagersName = "@Managers";

    private static SceneFlowManager sceneFlow;
    private static DataRegistry data;
    private static UIManager ui;
    private static CursorManager cursor;
    private static AudioManager audio;
    private static InventoryManager inventory;
    private static ResourceManager resources;
    private static LocalizationManager localization;
    private static PuzzleProgressService puzzleProgress;
    private static DialogueManager dialogue;
    private static SequenceRunner sequence;
    private static FlowSystem flow;

    public static GameManager Manager => GameManager.Instance;

    public static SceneFlowManager SceneFlow => Resolve(ref sceneFlow);
    public static DataRegistry Data => Resolve(ref data);
    public static UIManager UI => Resolve(ref ui);
    public static CursorManager Cursor => Resolve(ref cursor);
    public static AudioManager Audio => Resolve(ref audio);
    public static InventoryManager Inventory => Resolve(ref inventory);
    public static ResourceManager Resources => Resolve(ref resources);
    public static LocalizationManager Localization => Resolve(ref localization);
    public static PuzzleProgressService PuzzleProgress => Resolve(ref puzzleProgress);
    public static DialogueManager Dialogue => Resolve(ref dialogue);
    public static SequenceRunner Sequence => Resolve(ref sequence);
    public static FlowSystem Flow => Resolve(ref flow);

    public static void EnsureCoreServices()
    {
        _ = SceneFlow;
        _ = Data;
        _ = Resources;
        _ = Localization;
        _ = UI;
        _ = Cursor;
        _ = Audio;
        _ = Inventory;
        _ = PuzzleProgress;
        _ = Dialogue;
        _ = Sequence;
        _ = Flow;
    }

    private static T Resolve<T>(ref T cache) where T : Component
    {
        if (cache != null)
        {
            return cache;
        }

        GameObject host = GetServiceHost();
        if (host != null && host.TryGetComponent(out T localService))
        {
            cache = localService;
            return cache;
        }

        cache = Object.FindAnyObjectByType<T>();
        if (cache != null)
        {
            return cache;
        }

        return host != null ? host.AddComponent<T>() : null;
    }

    private static GameObject GetServiceHost()
    {
        if (Manager != null)
        {
            return Manager.gameObject;
        }

        GameObject managers = GameObject.Find(ManagersName);
        if (managers != null)
        {
            return managers;
        }

        return new GameObject(ManagersName);
    }
}
