#if UNITY_EDITOR
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public sealed class FeatureTestHubStateTests
{
    private GameObject host;
    private InventoryManager inventory;
    private AlbumCollection album;
    private PuzzleProgressManager puzzleProgress;

    [SetUp]
    public void SetUp()
    {
        host = new GameObject("FeatureTestHubStateTests");
        inventory = host.AddComponent<InventoryManager>();
        album = host.AddComponent<AlbumCollection>();
        puzzleProgress = host.AddComponent<PuzzleProgressManager>();
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(host);
    }

    [Test]
    public void InventoryClear_RemovesEveryGrantedItem()
    {
        ItemDefinition first = CreateItem("first");
        ItemDefinition second = CreateItem("second");
        inventory.AddItem(first, 2);
        inventory.AddItem(second, 1);

        inventory.Clear();

        Assert.That(inventory.Items, Is.Empty);
        Assert.That(inventory.GetQuantity(first), Is.Zero);
        Assert.That(inventory.GetQuantity(second), Is.Zero);
        Object.DestroyImmediate(first);
        Object.DestroyImmediate(second);
    }

    [Test]
    public void PuzzleProgressClearAll_RemovesStateAndDetailedProgress()
    {
        puzzleProgress.SetState("test.puzzle", PuzzleState.InProgress);
        puzzleProgress.SavePlacement("test.puzzle", "piece.a", "slot.a");
        puzzleProgress.SaveScrewProgress("test.puzzle", "screw.a");

        puzzleProgress.ClearAll();

        Assert.That(puzzleProgress.TryGetState("test.puzzle", out _), Is.False);
        Assert.That(puzzleProgress.TryGetPlacement("test.puzzle", "piece.a", out _), Is.False);
        Assert.That(puzzleProgress.IsScrewTightened("test.puzzle", "screw.a"), Is.False);
    }

    [Test]
    public void ProfileApply_ReplacesPreviousInventoryAlbumAndPuzzleState()
    {
        ItemDefinition previousItem = CreateItem("previous");
        ItemDefinition grantedItem = CreateItem("granted");
        AlbumEntryDefinition previousEntry = CreateAlbumEntry("previous.entry");
        AlbumEntryDefinition acquiredEntry = CreateAlbumEntry("acquired.entry");
        FeatureTestProfile profile = ScriptableObject.CreateInstance<FeatureTestProfile>();

        inventory.AddItem(previousItem);
        album.Acquire(previousEntry);
        puzzleProgress.SetState("old.puzzle", PuzzleState.Completed);

        SerializedObject serializedProfile = new SerializedObject(profile);
        SerializedProperty grants = serializedProfile.FindProperty("itemGrants");
        grants.arraySize = 1;
        grants.GetArrayElementAtIndex(0).FindPropertyRelative("item").objectReferenceValue = grantedItem;
        grants.GetArrayElementAtIndex(0).FindPropertyRelative("quantity").intValue = 2;

        SerializedProperty entries = serializedProfile.FindProperty("acquiredAlbumEntries");
        entries.arraySize = 1;
        entries.GetArrayElementAtIndex(0).objectReferenceValue = acquiredEntry;

        SerializedProperty puzzleStates = serializedProfile.FindProperty("puzzleStates");
        puzzleStates.arraySize = 1;
        SerializedProperty puzzleState = puzzleStates.GetArrayElementAtIndex(0);
        puzzleState.FindPropertyRelative("puzzle").objectReferenceValue = null;
        puzzleState.FindPropertyRelative("puzzleId").stringValue = "new.puzzle";
        puzzleState.FindPropertyRelative("state").enumValueIndex = (int)PuzzleState.InProgress;
        serializedProfile.ApplyModifiedPropertiesWithoutUndo();

        bool applied = profile.ApplyTo(inventory, album, puzzleProgress);

        Assert.That(applied, Is.True);
        Assert.That(inventory.GetQuantity(previousItem), Is.Zero);
        Assert.That(inventory.GetQuantity(grantedItem), Is.EqualTo(2));
        Assert.That(album.IsAcquired(previousEntry), Is.False);
        Assert.That(album.IsAcquired(acquiredEntry), Is.True);
        Assert.That(puzzleProgress.TryGetState("old.puzzle", out _), Is.False);
        Assert.That(puzzleProgress.TryGetState("new.puzzle", out PuzzleState state), Is.True);
        Assert.That(state, Is.EqualTo(PuzzleState.InProgress));

        Object.DestroyImmediate(profile);
        Object.DestroyImmediate(previousItem);
        Object.DestroyImmediate(grantedItem);
        Object.DestroyImmediate(previousEntry);
        Object.DestroyImmediate(acquiredEntry);
    }

    [Test]
    public void SessionConfigApply_ReplacesExistingState()
    {
        ItemDefinition previousItem = CreateItem("previous");
        ItemDefinition configuredItem = CreateItem("configured");
        AlbumEntryDefinition previousEntry = CreateAlbumEntry("previous.entry");
        AlbumEntryDefinition configuredEntry = CreateAlbumEntry("configured.entry");
        PuzzleDefinition configuredPuzzle = CreatePuzzle("configured.puzzle");
        FeatureTestSessionConfig sessionConfig = new FeatureTestSessionConfig();

        inventory.AddItem(previousItem);
        album.Acquire(previousEntry);
        puzzleProgress.SetState("old.puzzle", PuzzleState.Completed);

        sessionConfig.SetItemQuantity(configuredItem, 3);
        sessionConfig.SetAlbumEntryAcquired(configuredEntry, true);
        sessionConfig.SetPuzzleState(configuredPuzzle, PuzzleState.InProgress);

        bool applied = sessionConfig.ApplyTo(inventory, album, puzzleProgress);

        Assert.That(applied, Is.True);
        Assert.That(inventory.GetQuantity(previousItem), Is.Zero);
        Assert.That(inventory.GetQuantity(configuredItem), Is.EqualTo(3));
        Assert.That(album.IsAcquired(previousEntry), Is.False);
        Assert.That(album.IsAcquired(configuredEntry), Is.True);
        Assert.That(puzzleProgress.TryGetState("old.puzzle", out _), Is.False);
        Assert.That(puzzleProgress.TryGetState(configuredPuzzle.PuzzleId, out PuzzleState state), Is.True);
        Assert.That(state, Is.EqualTo(PuzzleState.InProgress));

        Object.DestroyImmediate(previousItem);
        Object.DestroyImmediate(configuredItem);
        Object.DestroyImmediate(previousEntry);
        Object.DestroyImmediate(configuredEntry);
        Object.DestroyImmediate(configuredPuzzle);
    }


    [Test]
    public void SessionConfigApply_AcquiresAlbumMemory()
    {
        AlbumMemoryDefinition memory = CreateAlbumMemory("memory.test");
        FeatureTestSessionConfig sessionConfig = new FeatureTestSessionConfig();

        sessionConfig.SetAlbumMemoryAcquired(memory, true);
        bool applied = sessionConfig.ApplyTo(inventory, album, puzzleProgress);

        Assert.That(applied, Is.True);
        Assert.That(sessionConfig.IsAlbumMemoryAcquired(memory), Is.True);
        Assert.That(album.IsAcquired(memory), Is.True);

        Object.DestroyImmediate(memory);
    }
    [Test]
    public void SessionConfigClone_PreservesSavedCaseWhenWorkingSetupChanges()
    {
        ItemDefinition firstItem = CreateItem("first");
        ItemDefinition secondItem = CreateItem("second");
        FeatureTestSessionConfig workingSetup = new FeatureTestSessionConfig();

        workingSetup.TargetScene = SceneId.Chapter02Stairs;
        workingSetup.SetItemQuantity(firstItem, 2);
        FeatureTestSessionConfig savedCase = workingSetup.Clone();

        workingSetup.TargetScene = SceneId.Chapter03LivingRoom;
        workingSetup.SetItemQuantity(firstItem, 0);
        workingSetup.SetItemQuantity(secondItem, 1);

        Assert.That(savedCase.TargetScene, Is.EqualTo(SceneId.Chapter02Stairs));
        Assert.That(savedCase.GetItemQuantity(firstItem), Is.EqualTo(2));
        Assert.That(savedCase.GetItemQuantity(secondItem), Is.Zero);

        Object.DestroyImmediate(firstItem);
        Object.DestroyImmediate(secondItem);
    }

    private static ItemDefinition CreateItem(string itemId)
    {
        ItemDefinition item = ScriptableObject.CreateInstance<ItemDefinition>();
        SerializedObject serializedItem = new SerializedObject(item);
        serializedItem.FindProperty("itemId").stringValue = itemId;
        serializedItem.FindProperty("stackable").boolValue = true;
        serializedItem.FindProperty("maxStack").intValue = 99;
        serializedItem.ApplyModifiedPropertiesWithoutUndo();
        return item;
    }

    private static AlbumEntryDefinition CreateAlbumEntry(string entryId)
    {
        AlbumEntryDefinition entry = ScriptableObject.CreateInstance<AlbumEntryDefinition>();
        SerializedObject serializedEntry = new SerializedObject(entry);
        serializedEntry.FindProperty("entryId").stringValue = entryId;
        serializedEntry.ApplyModifiedPropertiesWithoutUndo();
        return entry;
    }

    private static AlbumMemoryDefinition CreateAlbumMemory(string memoryId)
    {
        AlbumMemoryDefinition memory = ScriptableObject.CreateInstance<AlbumMemoryDefinition>();
        SerializedObject serializedMemory = new SerializedObject(memory);
        serializedMemory.FindProperty("memoryId").stringValue = memoryId;
        serializedMemory.ApplyModifiedPropertiesWithoutUndo();
        return memory;
    }
    private static PuzzleDefinition CreatePuzzle(string puzzleId)
    {
        PuzzleDefinition puzzle = ScriptableObject.CreateInstance<PuzzleDefinition>();
        SerializedObject serializedPuzzle = new SerializedObject(puzzle);
        serializedPuzzle.FindProperty("puzzleId").stringValue = puzzleId;
        serializedPuzzle.ApplyModifiedPropertiesWithoutUndo();
        return puzzle;
    }
}
#endif

