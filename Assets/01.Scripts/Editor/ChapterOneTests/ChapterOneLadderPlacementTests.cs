using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

[Category("CH1")]
public sealed class ChapterOneLadderPlacementTests
{
    private const string MapPath = "Assets/04.Prefabs/Chapter01/CH01_Map.prefab";

    private GameObject map;
    private GameObject services;
    private PuzzleProgressManager previousProgress;
    private InventoryManager previousInventory;
    private ChapterOneLadderPlacement placement;
    private PuzzleController puzzle;
    private InventoryManager inventory;
    private ItemDefinition item;
    private GameObject parts;
    private GameObject assembled;
    private Collider partsCollision;
    private Collider assembledCollision;

    [SetUp]
    public void SetUp()
    {
        GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(MapPath);
        Assert.That(source, Is.Not.Null);

        services = new GameObject("ChapterOneLadderPlacementTests.Services");
        inventory = services.AddComponent<InventoryManager>();
        PuzzleProgressManager progress = services.AddComponent<PuzzleProgressManager>();
        previousInventory = SwapService("inventory", inventory) as InventoryManager;
        previousProgress = SwapService("puzzleProgress", progress) as PuzzleProgressManager;

        map = Object.Instantiate(source);
        placement = map.GetComponentInChildren<ChapterOneLadderPlacement>(true);
        Assert.That(placement, Is.Not.Null);
        puzzle = placement.GetComponent<PuzzleController>();
        SerializedObject settings = new SerializedObject(placement);
        item = settings.FindProperty("ladderItem").objectReferenceValue as ItemDefinition;
        parts = settings.FindProperty("brokenParts").objectReferenceValue as GameObject;
        assembled = settings.FindProperty("completeLadder").objectReferenceValue as GameObject;
        partsCollision = parts.GetComponentInChildren<Collider>(true);
        assembledCollision = assembled.GetComponentInChildren<Collider>(true);
        Assert.That(item, Is.Not.Null);
        Assert.That(parts, Is.Not.Null);
        Assert.That(assembled, Is.Not.Null);
        Assert.That(partsCollision, Is.Not.Null);
        Assert.That(assembledCollision, Is.Not.Null);
        Assert.That(partsCollision.transform.IsChildOf(parts.transform), Is.True);
        Assert.That(assembledCollision.transform.IsChildOf(assembled.transform), Is.True);
        InvokeLifecycle("OnDisable");
        InvokeLifecycle("OnEnable");
        placement.RefreshState();
    }

    [TearDown]
    public void TearDown()
    {
        if (map != null)
        {
            if (placement != null)
            {
                InvokeLifecycle("OnDisable");
            }

            Object.DestroyImmediate(map);
        }

        SwapService("inventory", previousInventory);
        SwapService("puzzleProgress", previousProgress);
        if (services != null)
        {
            Object.DestroyImmediate(services);
        }
    }

    [Test]
    public void Ladder_OnlyAppearsAfterRewardedItemIsUsed()
    {
        Assert.That(parts.activeSelf, Is.True);
        Assert.That(assembled.activeSelf, Is.False);
        Assert.That(partsCollision.gameObject.activeInHierarchy, Is.True);
        Assert.That(assembledCollision.gameObject.activeInHierarchy, Is.False);
        Assert.That(partsCollision.bounds.Contains(parts.GetComponent<Renderer>().bounds.min), Is.True);
        Assert.That(partsCollision.bounds.Contains(parts.GetComponent<Renderer>().bounds.max), Is.True);

        InventoryItemUseRequest earlyRequest = UseItem();
        Assert.That(earlyRequest.Handled, Is.False);

        SetPuzzleState(PuzzleState.Rewarded);
        Assert.That(parts.activeSelf, Is.False);
        Assert.That(assembled.activeSelf, Is.False);
        Assert.That(partsCollision.gameObject.activeInHierarchy, Is.False);
        Assert.That(assembledCollision.gameObject.activeInHierarchy, Is.False);

        inventory.AddItem(item);
        InventoryItemUseRequest request = UseItem();
        Assert.That(request.Handled, Is.True);
        Assert.That(placement.IsPlaced, Is.True);
        Assert.That(parts.activeSelf, Is.False);
        Assert.That(assembled.activeSelf, Is.True);
        Assert.That(partsCollision.gameObject.activeInHierarchy, Is.False);
        Assert.That(assembledCollision.gameObject.activeInHierarchy, Is.True);
        Assert.That(assembledCollision.bounds.Contains(assembled.GetComponent<Renderer>().bounds.min), Is.True);
        Assert.That(assembledCollision.bounds.Contains(assembled.GetComponent<Renderer>().bounds.max), Is.True);
        Assert.That(inventory.HasItem(item), Is.True, "The door flow still requires the ladder item to be owned.");

        placement.RefreshState();
        Assert.That(assembled.activeSelf, Is.True, "The placed state must restore from puzzle progress.");
        Assert.That(UseItem().Handled, Is.False, "An installed ladder cannot be used a second time.");
    }

    [Test]
    public void ResettingPuzzle_RestoresDebrisAndClearsPlacement()
    {
        SetPuzzleState(PuzzleState.Rewarded);
        inventory.AddItem(item);
        Assert.That(UseItem().Handled, Is.True);

        SetPuzzleState(PuzzleState.Available);

        Assert.That(placement.IsPlaced, Is.False);
        Assert.That(parts.activeSelf, Is.True);
        Assert.That(assembled.activeSelf, Is.False);
        Assert.That(partsCollision.gameObject.activeInHierarchy, Is.True);
        Assert.That(assembledCollision.gameObject.activeInHierarchy, Is.False);
    }

    private InventoryItemUseRequest UseItem()
    {
        InventoryItemUseRequest request = new InventoryItemUseRequest(inventory, item);
        EventBus.Publish(request);
        return request;
    }

    private void SetPuzzleState(PuzzleState state)
    {
        PuzzleState previous = puzzle.State;
        SerializedObject settings = new SerializedObject(puzzle);
        settings.FindProperty("state").enumValueIndex = (int)state;
        settings.ApplyModifiedPropertiesWithoutUndo();
        EventBus.Publish(new PuzzleStateChangedEvent(puzzle, previous, state));
    }

    private static Object SwapService(string name, Object value)
    {
        FieldInfo field = typeof(GameServices).GetField(name, BindingFlags.Static | BindingFlags.NonPublic);
        Object previous = field.GetValue(null) as Object;
        field.SetValue(null, value);
        return previous;
    }

    private void InvokeLifecycle(string method)
    {
        typeof(ChapterOneLadderPlacement).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(placement, null);
    }
}
