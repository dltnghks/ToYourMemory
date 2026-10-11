using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

public sealed class PuzzleAutoCloseTests
{
    private readonly Dictionary<FieldInfo, object> savedServices = new Dictionary<FieldInfo, object>();
    private Dictionary<Type, Delegate> subscribers;
    private Dictionary<Type, Delegate> savedSubscribers;
    private GameObject root;
    private PuzzleDefinition definition;
    private ItemDefinition item;
    private InventoryManager inventory;
    private PuzzleController controller;
    private PuzzlePopupBase popup;
    private PuzzleItemPickup pickup;
    private PopupPuzzleRunner runner;
    private float previousTimeScale;
    private bool previousRunInBackground;

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        if (!Application.isPlaying)
        {
            yield return new EnterPlayMode();
        }

        previousTimeScale = Time.timeScale;
        previousRunInBackground = Application.runInBackground;
        Application.runInBackground = true;
        savedServices.Clear();
        foreach (FieldInfo field in typeof(GameServices).GetFields(BindingFlags.NonPublic | BindingFlags.Static))
        {
            savedServices.Add(field, field.GetValue(null));
            field.SetValue(null, null);
        }
        subscribers = (Dictionary<Type, Delegate>)typeof(EventBus)
            .GetField("Subscribers", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
        savedSubscribers = new Dictionary<Type, Delegate>(subscribers);
        subscribers.Clear();

        root = new GameObject("PuzzleAutoCloseTests");
        root.SetActive(false);
        inventory = root.AddComponent<InventoryManager>();
        typeof(GameServices).GetField("inventory", BindingFlags.NonPublic | BindingFlags.Static).SetValue(null, inventory);
        PuzzleProgressManager progress = root.AddComponent<PuzzleProgressManager>();
        typeof(GameServices).GetField("puzzleProgress", BindingFlags.NonPublic | BindingFlags.Static).SetValue(null, progress);
        definition = ScriptableObject.CreateInstance<PuzzleDefinition>();
        Set(definition, "puzzleId", "auto.close.test");
        Set(definition, "initialState", PuzzleState.InProgress);
        Set(definition, "autoClosePopupOnComplete", true);
        item = ScriptableObject.CreateInstance<ItemDefinition>();
        Set(item, "itemId", "auto.close.item");
        controller = root.AddComponent<PuzzleController>();
        Set(controller, "definition", definition);
        runner = root.AddComponent<PopupPuzzleRunner>();
        GameObject popupRoot = new GameObject("TestPopup", typeof(RectTransform));
        popupRoot.transform.SetParent(root.transform, false);
        popup = popupRoot.AddComponent<SimplePuzzlePopup>();
        Set(popup.GetComponent<UIPresentation>(), "preset", null);
        GameObject pickupRoot = new GameObject("Pickup");
        pickupRoot.transform.SetParent(popupRoot.transform, false);
        pickup = pickupRoot.AddComponent<PuzzleItemPickup>();
        Set(pickup, "item", item);
        Set(pickup, "completePuzzleOnPickup", true);
        Set(pickup, "closePopupAfterPickup", true);
        root.SetActive(true);
        popup.Hidden += _ => controller.NotifyRunnerClosed(runner);
        OpenPopup();
        yield return null;
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        if (root != null)
        {
            Object.DestroyImmediate(root);
        }
        Object.DestroyImmediate(definition);
        Object.DestroyImmediate(item);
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
        Time.timeScale = previousTimeScale;
        Application.runInBackground = previousRunInBackground;
        if (Application.isPlaying)
        {
            yield return new ExitPlayMode();
        }
    }

    [Test]
    public void DefaultZeroDelay_ClosesImmediately()
    {
        Assert.AreEqual(0f, definition.AutoClosePopupDelay);
        Assert.IsTrue(controller.CompletePuzzle());
        Assert.IsFalse(popup.IsOpen);
        Assert.IsFalse(controller.IsPuzzleOpen);
    }

    [UnityTest]
    public IEnumerator Completion_DelaysClosingUsingUnscaledTime()
    {
        Set(definition, "autoClosePopupDelay", 0.3f);
        Time.timeScale = 0f;
        Assert.IsTrue(controller.CompletePuzzle());
        Assert.AreEqual(PuzzleState.Completed, controller.State);
        Assert.IsTrue(popup.IsOpen);
        yield return WaitForPlayerTime(0.1f);
        Assert.IsTrue(popup.IsOpen);
        yield return WaitForPlayerTime(0.3f);
        Assert.IsFalse(popup.IsOpen);
    }

    [UnityTest]
    public IEnumerator AutomaticReward_DelaysClosingEvenAfterControllerIsDisabled()
    {
        Set(definition, "completionTiming", PuzzleCompletionTiming.AfterItemPickup);
        Set(definition, "autoClosePopupDelay", 0.2f);
        ConfigureReward();

        Assert.IsTrue(controller.SolvePuzzle());
        Assert.IsTrue(inventory.HasItem(item));
        Assert.AreEqual(PuzzleState.Rewarded, controller.State);
        Assert.IsFalse(controller.enabled);
        Assert.IsTrue(popup.IsOpen);
        yield return WaitForPlayerTime(0.3f);
        Assert.IsFalse(popup.IsOpen);
    }

    [UnityTest]
    public IEnumerator ManualReward_DoesNotCancelThePendingAutomaticClose()
    {
        Set(definition, "autoClosePopupDelay", 0.3f);
        Set(definition, "autoGrantRewardsOnComplete", false);
        ConfigureReward();
        Assert.IsTrue(controller.CompletePuzzle());
        Assert.IsTrue(controller.ClaimReward());
        Assert.IsFalse(controller.enabled);
        Assert.IsTrue(popup.IsOpen);
        yield return WaitForPlayerTime(0.4f);
        Assert.IsFalse(popup.IsOpen);
    }

    private void ConfigureReward()
    {
        SerializedObject settings = new SerializedObject(definition);
        SerializedProperty rewards = settings.FindProperty("rewards");
        rewards.arraySize = 1;
        rewards.GetArrayElementAtIndex(0).FindPropertyRelative("item").objectReferenceValue = item;
        rewards.GetArrayElementAtIndex(0).FindPropertyRelative("quantity").intValue = 1;
        settings.ApplyModifiedPropertiesWithoutUndo();
    }

    [UnityTest]
    public IEnumerator PickupCloseFlag_RespectsTheDefinitionDelay()
    {
        Set(definition, "completionTiming", PuzzleCompletionTiming.AfterItemPickup);
        Set(definition, "autoClosePopupDelay", 0.2f);
        Assert.IsTrue(controller.SolvePuzzle());
        pickup.OnPointerClick(null);
        Assert.IsTrue(inventory.HasItem(item));
        Assert.AreEqual(PuzzleState.Completed, controller.State);
        Assert.IsTrue(popup.IsOpen);
        yield return WaitForPlayerTime(0.3f);
        Assert.IsFalse(popup.IsOpen);
    }

    [UnityTest]
    public IEnumerator ManualClose_CancelsTheOldTimerBeforeReopening()
    {
        Set(definition, "autoClosePopupDelay", 0.2f);
        controller.CompletePuzzle();
        Assert.IsTrue(popup.IsOpen);
        popup.Close();
        Assert.IsFalse(controller.IsPuzzleOpen);
        OpenPopup();
        yield return WaitForPlayerTime(0.3f);
        Assert.IsTrue(popup.IsOpen);
    }

    [UnityTest]
    public IEnumerator DisabledAutomaticClose_KeepsThePopupOpen()
    {
        Set(definition, "autoClosePopupOnComplete", false);
        Set(definition, "autoClosePopupDelay", 0.2f);
        controller.CompletePuzzle();
        yield return WaitForPlayerTime(0.3f);
        Assert.IsTrue(popup.IsOpen);
    }

    private void OpenPopup()
    {
        popup.InitializePuzzle(controller);
        Set(runner, "activePopup", popup);
        Set(controller, "activeRunner", runner);
        popup.Show();
    }

    private static IEnumerator WaitForPlayerTime(float duration)
    {
        int initialFrame = Time.frameCount;
        float deadline = Time.unscaledTime + duration;
        double timeout = EditorApplication.timeSinceStartup + 10d;
        while (Time.unscaledTime < deadline)
        {
            Assert.Less(EditorApplication.timeSinceStartup, timeout, "The player loop stopped advancing.");
            yield return null;
        }
        Assert.Greater(Time.frameCount, initialFrame);
        yield return null;
    }

    private static void Set(object target, string name, object value)
    {
        Type type = target.GetType();
        while (type != null)
        {
            FieldInfo field = type.GetField(name, BindingFlags.NonPublic | BindingFlags.Instance);
            if (field != null)
            {
                field.SetValue(target, value);
                return;
            }
            type = type.BaseType;
        }
        throw new MissingFieldException(name);
    }
}
