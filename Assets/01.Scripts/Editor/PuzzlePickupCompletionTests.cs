using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed class PuzzlePickupCompletionTests
{
    private const BindingFlags PrivateInstance = BindingFlags.NonPublic | BindingFlags.Instance;
    private const string CurtainPath = "Assets/04.Prefabs/UI/Popup/Puzzle/CurtainPuzzlePopup.prefab";
    private readonly Dictionary<FieldInfo, object> savedServices = new Dictionary<FieldInfo, object>();
    private readonly List<Object> ownedAssets = new List<Object>();
    private Dictionary<Type, Delegate> subscribers;
    private Dictionary<Type, Delegate> savedSubscribers;
    private GameObject root;
    private InventoryManager inventory;
    private PuzzleProgressManager progress;
    private PuzzleController controller;
    private PuzzleDefinition definition;
    private ItemDefinition item;
    private PuzzlePopupBase popup;
    private PuzzleItemPickup pickup;
    private PopupPuzzleRunner runner;
    private int completionCount;

    [SetUp]
    public void SetUp()
    {
        Assert.IsFalse(EditorApplication.isPlaying);
        subscribers = (Dictionary<Type, Delegate>)typeof(EventBus)
            .GetField("Subscribers", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
        savedSubscribers = new Dictionary<Type, Delegate>(subscribers);
        subscribers.Clear();
        foreach (FieldInfo field in typeof(GameServices).GetFields(BindingFlags.NonPublic | BindingFlags.Static))
        {
            savedServices.Add(field, field.GetValue(null));
            field.SetValue(null, null);
        }

        root = new GameObject("PuzzlePickupCompletionTests");
        inventory = root.AddComponent<InventoryManager>();
        progress = root.AddComponent<PuzzleProgressManager>();
        SetService("inventory", inventory);
        SetService("puzzleProgress", progress);
        definition = ScriptableObject.CreateInstance<PuzzleDefinition>();
        item = ScriptableObject.CreateInstance<ItemDefinition>();
        ownedAssets.Add(definition);
        ownedAssets.Add(item);
        Set(definition, "puzzleId", "pickup.test");
        Set(definition, "completionTiming", PuzzleCompletionTiming.AfterItemPickup);
        Set(definition, "autoClosePopupOnComplete", true);
        Set(item, "itemId", "pickup.item");
        Set(item, "stackable", false);
        controller = root.AddComponent<PuzzleController>();
        Set(controller, "definition", definition);
        Set(controller, "state", PuzzleState.InProgress);
        completionCount = 0;
        EventBus.Subscribe<PuzzleCompletedEvent>(OnCompleted);
        CreatePopup(false);
    }

    [TearDown]
    public void TearDown()
    {
        try
        {
            if (root != null)
            {
                Object.DestroyImmediate(root);
            }
            foreach (Object asset in ownedAssets)
            {
                Object.DestroyImmediate(asset);
            }
            ownedAssets.Clear();
        }
        finally
        {
            if (subscribers != null)
            {
                subscribers.Clear();
                foreach (KeyValuePair<Type, Delegate> pair in savedSubscribers)
                {
                    subscribers.Add(pair.Key, pair.Value);
                }
            }
            foreach (KeyValuePair<FieldInfo, object> pair in savedServices)
            {
                pair.Key.SetValue(null, pair.Value);
            }
            savedServices.Clear();
        }
    }

    [Test]
    public void PickupBeforeSolving_DoesNotGrantOrComplete()
    {
        Set(pickup, "requirePuzzleCompletion", false);
        pickup.OnPointerClick(null);
        Assert.AreEqual(0, inventory.GetQuantity(item));
        Assert.AreEqual(PuzzleState.InProgress, controller.State);
        Assert.AreEqual(0, completionCount);
    }

    [Test]
    public void Solving_EnablesPickupWithoutPublishingCompletion()
    {
        Assert.IsTrue(Solve());
        Assert.AreEqual(PuzzleState.Solved, controller.State);
        Assert.IsTrue(popup.IsItemPickupEnabled);
        Assert.IsFalse(popup.IsPuzzleCompleted);
        Assert.AreEqual(0, completionCount);
        Assert.AreEqual(0, inventory.GetQuantity(item));
    }

    [Test]
    public void SuccessfulPickup_CompletesOnceAndClosesThePuzzle()
    {
        Solve();
        pickup.OnPointerClick(null);
        Assert.AreEqual(1, inventory.GetQuantity(item));
        Assert.AreEqual(PuzzleState.Completed, controller.State);
        Assert.AreEqual(1, completionCount);
        Assert.IsFalse(popup.IsOpen);
        Assert.IsFalse(controller.IsPuzzleOpen);

        pickup.OnPointerClick(null);
        Assert.AreEqual(1, inventory.GetQuantity(item));
        Assert.AreEqual(1, completionCount);
    }

    [Test]
    public void FullInventory_DoesNotCompleteOrHideThePickup()
    {
        Solve();
        Assert.IsTrue(inventory.AddItem(item));
        pickup.OnPointerClick(null);
        Assert.AreEqual(PuzzleState.Solved, controller.State);
        Assert.AreEqual(0, completionCount);
        Assert.IsTrue(pickup.gameObject.activeSelf);
        Assert.IsTrue(popup.IsOpen);
    }

    [Test]
    public void RewardPickup_GrantsOnceBeforeCompleting()
    {
        SerializedObject settings = new SerializedObject(definition);
        SerializedProperty rewards = settings.FindProperty("rewards");
        rewards.arraySize = 1;
        rewards.GetArrayElementAtIndex(0).FindPropertyRelative("item").objectReferenceValue = item;
        rewards.GetArrayElementAtIndex(0).FindPropertyRelative("quantity").intValue = 1;
        settings.ApplyModifiedPropertiesWithoutUndo();
        Set(definition, "autoGrantRewardsOnComplete", false);
        Set(pickup, "claimPuzzleReward", true);
        Set(pickup, "completePuzzleOnPickup", false);

        Solve();
        pickup.OnPointerClick(null);

        Assert.AreEqual(1, inventory.GetQuantity(item));
        Assert.AreEqual(PuzzleState.Rewarded, controller.State);
        Assert.AreEqual(1, completionCount);
        Assert.IsFalse(popup.IsOpen);
        Assert.IsFalse(controller.ClaimReward());
        Assert.AreEqual(1, inventory.GetQuantity(item));
    }

    [Test]
    public void SolvedCurtain_ReopensFullyOpenAndRemembersItsSavedState()
    {
        Object.DestroyImmediate(popup.gameObject);
        CreatePopup(true);
        Set(popup, "openProgress", 1f);
        Invoke(popup, "TryComplete");
        Assert.AreEqual(PuzzleState.Solved, controller.State);
        float availableTime = (float)typeof(PuzzlePopupBase).GetField("itemPickupAvailableTime", PrivateInstance).GetValue(popup);
        popup.Close();
        Assert.IsTrue(progress.TryGetState(controller.PuzzleId, out PuzzleState state));
        Assert.AreEqual(PuzzleState.Solved, state);
        popup.InitializePuzzle(controller);
        Assert.AreEqual(1f, (float)typeof(CurtainPuzzlePopup).GetField("openProgress", PrivateInstance).GetValue(popup));
        Assert.AreEqual(availableTime, (float)typeof(PuzzlePopupBase).GetField("itemPickupAvailableTime", PrivateInstance).GetValue(popup));
        Set(popup, "itemPickupAvailableTime", Time.unscaledTime);
        Assert.IsTrue(popup.IsItemPickupEnabled);
    }

    [Test]
    public void CurtainConfiguration_WaitsForItsDusterAndClosesOnSuccess()
    {
        PuzzleDefinition curtain = AssetDatabase.LoadAssetAtPath<PuzzleDefinition>(
            "Assets/08.ScriptableObjects/Core/ChapterContent/Attic/Puzzle/Attic_Curtains.asset");
        Assert.AreEqual(PuzzleCompletionTiming.AfterItemPickup, curtain.CompletionTiming);
        Assert.IsTrue(curtain.AutoClosePopupOnComplete);
        PuzzleItemPickup configuredPickup = AssetDatabase.LoadAssetAtPath<GameObject>(CurtainPath)
            .GetComponentInChildren<PuzzleItemPickup>(true);
        SerializedObject settings = new SerializedObject(configuredPickup);
        Assert.IsTrue(settings.FindProperty("completePuzzleOnPickup").boolValue);
        Assert.IsTrue(settings.FindProperty("requirePuzzleCompletion").boolValue);
        Assert.AreEqual("attic_duster", ((ItemDefinition)settings.FindProperty("item").objectReferenceValue).ItemId);
    }

    [Test]
    public void DefaultCompletionTiming_StillCompletesWhenSolved()
    {
        Set(definition, "completionTiming", PuzzleCompletionTiming.WhenSolved);
        Assert.IsTrue(Solve());
        Assert.AreEqual(PuzzleState.Completed, controller.State);
        Assert.AreEqual(1, completionCount);
    }

    [TestCase("Clutter")]
    public void ConfiguredPuzzle_RestoresPendingPickupAndCompletesAfterReceivingItsItems(string puzzleName)
    {
        PuzzleDefinition source = AssetDatabase.LoadAssetAtPath<PuzzleDefinition>(
            "Assets/08.ScriptableObjects/Core/ChapterContent/Attic/Puzzle/Attic_" + puzzleName + ".asset");
        definition = Object.Instantiate(source);
        ownedAssets.Add(definition);
        Set(definition, "autoClosePopupDelay", 0f);
        Set(controller, "definition", definition);
        Object.DestroyImmediate(popup.gameObject);
        popup = Object.Instantiate(definition.PopupPrefab, root.transform);
        foreach (PlacementPuzzlePiece piece in popup.GetComponentsInChildren<PlacementPuzzlePiece>(true))
        {
            Invoke(piece, "Awake");
        }
        foreach (PlacementPuzzleSlot slot in popup.GetComponentsInChildren<PlacementPuzzleSlot>(true))
        {
            Invoke(slot, "Awake");
        }
        foreach (LadderScrewTarget screw in popup.GetComponentsInChildren<LadderScrewTarget>(true))
        {
            Invoke(screw, "Awake");
        }
        Invoke(popup, "Awake");
        pickup = popup.GetComponentInChildren<PuzzleItemPickup>(true);
        Assert.IsNotNull(pickup);
        item = definition.Rewards.Count > 0 ? definition.Rewards[0].Item :
            (ItemDefinition)new SerializedObject(pickup).FindProperty("item").objectReferenceValue;
        Set(popup.GetComponent<UIPresentation>(), "preset", null);
        Set(pickup, "puzzlePopup", popup);
        Set(runner, "activePopup", popup);
        popup.Hidden += _ => controller.NotifyRunnerClosed(runner);
        popup.InitializePuzzle(controller);
        popup.Show();
        pickup.OnPointerClick(null);
        Assert.IsFalse(inventory.HasItem(item));
        Assert.AreEqual(0, completionCount);

        Assert.IsTrue(Solve());
        Assert.AreEqual(PuzzleState.Solved, controller.State);
        Assert.AreEqual(0, completionCount);
        Assert.IsFalse(inventory.HasItem(item));
        popup.Close();
        popup.InitializePuzzle(controller);
        Set(controller, "activeRunner", runner);
        popup.Show();
        Assert.IsTrue(pickup.gameObject.activeInHierarchy);
        pickup.OnPointerClick(null);
        Assert.IsTrue(controller.IsSolved);
        Assert.AreNotEqual(PuzzleState.Solved, controller.State);
        Assert.AreEqual(1, completionCount);
        Assert.IsFalse(popup.IsOpen);
        if (definition.Rewards.Count > 0)
        {
            foreach (PuzzleReward reward in definition.Rewards)
            {
                Assert.AreEqual(reward.Quantity, inventory.GetQuantity(reward.Item));
            }
        }
        else
        {
            Assert.AreEqual(1, inventory.GetQuantity(item));
        }
        pickup.OnPointerClick(null);
        Assert.AreEqual(1, completionCount);
    }

    [TestCase("DeskLock")]
    [TestCase("Ladder")]
    [TestCase("Repair")]
    public void AutomaticReward_CompletesAfterGrantingItemsWithoutAdditionalPickupUI(string puzzleName)
    {
        ConfigureAutomaticReward(puzzleName);
        EventBus.Subscribe<PuzzleCompletedEvent>(eventData =>
        {
            if (eventData.Puzzle == controller)
            {
                foreach (PuzzleReward reward in definition.Rewards)
                {
                    Assert.AreEqual(reward.Quantity, inventory.GetQuantity(reward.Item));
                }
            }
        });

        Assert.IsTrue(Solve());
        Assert.AreEqual(PuzzleState.Rewarded, controller.State);
        Assert.AreEqual(1, completionCount);
        foreach (PuzzleReward reward in definition.Rewards)
        {
            Assert.AreEqual(reward.Quantity, inventory.GetQuantity(reward.Item));
        }
        Assert.IsFalse(Solve());
        Assert.AreEqual(1, completionCount);
    }

    [Test]
    public void BlockedAutomaticReward_DoesNotPartiallyGrantOrCompleteAndCanRetry()
    {
        ConfigureAutomaticReward("DeskLock");
        ItemDefinition blockedItem = definition.Rewards[1].Item;
        Assert.IsTrue(inventory.AddItem(blockedItem));
        Assert.IsFalse(Solve());
        Assert.AreEqual(PuzzleState.Solved, controller.State);
        Assert.IsFalse(inventory.HasItem(item));
        Assert.AreEqual(0, completionCount);
        Assert.IsTrue(inventory.RemoveItem(blockedItem));
        Assert.IsTrue(Solve());
        Assert.AreEqual(PuzzleState.Rewarded, controller.State);
        Assert.AreEqual(1, completionCount);
        foreach (PuzzleReward reward in definition.Rewards)
        {
            Assert.AreEqual(reward.Quantity, inventory.GetQuantity(reward.Item));
        }
    }

    private void ConfigureAutomaticReward(string puzzleName)
    {
        PuzzleDefinition source = AssetDatabase.LoadAssetAtPath<PuzzleDefinition>(
            "Assets/08.ScriptableObjects/Core/ChapterContent/Attic/Puzzle/Attic_" + puzzleName + ".asset");
        Assert.IsTrue(source.AutoGrantRewardsOnComplete);
        Assert.AreEqual(PuzzleCompletionTiming.AfterItemPickup, source.CompletionTiming);
        Assert.AreEqual(0, source.PopupPrefab.GetComponentsInChildren<PuzzleItemPickup>(true).Length);
        Assert.IsNull(source.PopupPrefab.transform.Find("PuzzleFrame/Body/RewardPickup"));
        definition = Object.Instantiate(source);
        ownedAssets.Add(definition);
        item = definition.Rewards[0].Item;
        Set(controller, "definition", definition);
        Object.DestroyImmediate(pickup.gameObject);
        pickup = null;
        popup.InitializePuzzle(controller);
    }

    [Test]
    public void EveryPuzzleWithItems_HasAReachableDeferredPickup()
    {
        int configuredCount = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:PuzzleDefinition"))
        {
            PuzzleDefinition configured = AssetDatabase.LoadAssetAtPath<PuzzleDefinition>(AssetDatabase.GUIDToAssetPath(guid));
            PuzzleItemPickup[] pickups = configured.PopupPrefab.GetComponentsInChildren<PuzzleItemPickup>(true);
            bool hasItems = PuzzleRewardGrantor.HasRewards(configured) || pickups.Length > 0;
            Assert.AreEqual(hasItems ? PuzzleCompletionTiming.AfterItemPickup : PuzzleCompletionTiming.WhenSolved,
                configured.CompletionTiming, configured.PuzzleId);
            if (!hasItems)
            {
                continue;
            }
            configuredCount++;
            if (configured.AutoGrantRewardsOnComplete)
            {
                Assert.IsTrue(PuzzleRewardGrantor.HasRewards(configured), configured.PuzzleId);
                Assert.AreEqual(0, pickups.Length, configured.PuzzleId);
                continue;
            }
            Assert.IsTrue(configured.AutoClosePopupOnComplete, configured.PuzzleId);
            Assert.AreEqual(1, pickups.Length, configured.PuzzleId);
            SerializedObject pickupSettings = new SerializedObject(pickups[0]);
            Assert.IsTrue(pickupSettings.FindProperty("requirePuzzleCompletion").boolValue, configured.PuzzleId);
            Assert.IsTrue(pickupSettings.FindProperty("completePuzzleOnPickup").boolValue, configured.PuzzleId);
            Assert.AreEqual(PuzzleRewardGrantor.HasRewards(configured),
                pickupSettings.FindProperty("claimPuzzleReward").boolValue, configured.PuzzleId);
        }
        Assert.AreEqual(6, configuredCount);
    }

    [Test]
    public void SolvedCurtain_CompletesTheLightingChecklistBeforeTheDusterEntry()
    {
        HintChecklistDefinition checklist = AssetDatabase.LoadAssetAtPath<HintChecklistDefinition>(
            "Assets/08.ScriptableObjects/UI/Hint/Chapter1HintChecklist.asset");
        PuzzleDefinition curtain = AssetDatabase.LoadAssetAtPath<PuzzleDefinition>(
            "Assets/08.ScriptableObjects/Core/ChapterContent/Attic/Puzzle/Attic_Curtains.asset");
        progress.SetState(curtain.PuzzleId, PuzzleState.Solved);
        Assert.IsTrue(checklist.Pages[0].Entries[0].IsCompleted(progress, null, inventory));
        Assert.IsFalse(checklist.Pages[0].Entries[1].IsCompleted(progress, null, inventory));
    }

    private void CreatePopup(bool curtain)
    {
        if (curtain)
        {
            popup = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(CurtainPath), root.transform)
                .GetComponent<CurtainPuzzlePopup>();
            pickup = popup.GetComponentInChildren<PuzzleItemPickup>(true);
        }
        else
        {
            GameObject popupObject = new GameObject("PickupPuzzle", typeof(RectTransform));
            popupObject.transform.SetParent(root.transform);
            popup = popupObject.AddComponent<SimplePuzzlePopup>();
            GameObject pickupObject = new GameObject("Pickup");
            pickupObject.transform.SetParent(popupObject.transform);
            pickup = pickupObject.AddComponent<PuzzleItemPickup>();
        }

        Set(popup.GetComponent<UIPresentation>(), "preset", null);
        popup.InitializePuzzle(controller);
        Set(pickup, "puzzlePopup", popup);
        Set(pickup, "item", item);
        Set(pickup, "completePuzzleOnPickup", true);
        runner = root.GetComponent<PopupPuzzleRunner>() ?? root.AddComponent<PopupPuzzleRunner>();
        Set(runner, "activePopup", popup);
        Set(controller, "activeRunner", runner);
        popup.Hidden += _ => controller.NotifyRunnerClosed(runner);
        popup.Show();
    }

    private bool Solve()
    {
        return (bool)typeof(PuzzlePopupBase).GetMethod("CompletePuzzle", PrivateInstance).Invoke(popup, null);
    }

    private void OnCompleted(PuzzleCompletedEvent eventData)
    {
        if (eventData.Puzzle == controller)
        {
            completionCount++;
            if (definition.CompletionTiming == PuzzleCompletionTiming.AfterItemPickup)
            {
                Assert.IsTrue(inventory.HasItem(item), "The completion event must follow successful acquisition.");
            }
        }
    }

    private static void SetService(string name, Component value)
    {
        typeof(GameServices).GetField(name, BindingFlags.NonPublic | BindingFlags.Static).SetValue(null, value);
    }

    private static void Set(object target, string name, object value)
    {
        Type type = target.GetType();
        while (type != null)
        {
            FieldInfo field = type.GetField(name, PrivateInstance);
            if (field != null)
            {
                field.SetValue(target, value);
                return;
            }
            type = type.BaseType;
        }
        throw new MissingFieldException(name);
    }

    private static void Invoke(object target, string method)
    {
        target.GetType().GetMethod(method, PrivateInstance).Invoke(target, null);
    }
}
