using UnityEngine;

public static class GameServices
{
    private static SceneFlowManager sceneFlow;
    private static DataRegistry data;
    private static UIManager ui;
    private static CursorManager cursor;
    private static AudioManager audio;
    private static InventoryManager inventory;
    private static AlbumCollection album;
    private static ResourceManager resources;
    private static PuzzleProgressManager puzzleProgress;
    private static DialogueManager dialogue;
    private static SequenceRunner sequence;
    private static SettingsManager settings;
    private static FlowSystem flow;
    private static FlowProgressManager flowProgress;
    private static SaveManager save;

    public static GameManager Manager => GameManager.Instance;

    public static SceneFlowManager SceneFlow => Resolve(ref sceneFlow);
    public static DataRegistry Data => Resolve(ref data);
    public static UIManager UI => Resolve(ref ui);
    public static CursorManager Cursor => Resolve(ref cursor);
    public static AudioManager Audio => Resolve(ref audio);
    public static InventoryManager Inventory => Resolve(ref inventory);
    public static AlbumCollection Album => Resolve(ref album);
    public static ResourceManager Resources => Resolve(ref resources);
    public static PuzzleProgressManager PuzzleProgress => Resolve(ref puzzleProgress);
    public static DialogueManager Dialogue => Resolve(ref dialogue);
    public static SequenceRunner Sequence => Resolve(ref sequence);
    public static SettingsManager Settings => Resolve(ref settings);
    public static FlowSystem Flow => Resolve(ref flow);
    public static FlowProgressManager FlowProgress => Resolve(ref flowProgress);
    public static SaveManager Save => Resolve(ref save);

    public static void ValidateCoreServices()
    {
        Validate(SceneFlow, "SceneFlowManager");
        Validate(Data, "DataRegistry");
        Validate(Resources, "ResourceManager");
        Validate(UI, "UIManager");
        Validate(Cursor, "CursorManager");
        Validate(Audio, "AudioManager");
        Validate(Inventory, "InventoryManager");
        Validate(Album, "AlbumCollection");
        Validate(PuzzleProgress, "PuzzleProgressManager");
        Validate(FlowProgress, "FlowProgressManager");
        Validate(Dialogue, "DialogueManager");
        Validate(Sequence, "SequenceRunner");
        Validate(Settings, "SettingsManager");
    }

    private static T Resolve<T>(ref T cache) where T : Component
    {
        if (cache != null)
        {
            return cache;
        }

        cache = Object.FindAnyObjectByType<T>();
        return cache;
    }

    private static void Validate<T>(T service, string serviceName) where T : Component
    {
        if (service == null)
        {
            Debug.LogError($"Core service is missing: {serviceName}");
        }
    }
}
