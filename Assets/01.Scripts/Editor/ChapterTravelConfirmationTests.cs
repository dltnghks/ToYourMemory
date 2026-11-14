using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

[Category("CH1")]
public sealed class ChapterTravelConfirmationTests
{
    private const string MapPath = "Assets/Resources/UI/Popup/InGame/ProgressMapPopup.prefab";
    private const string ConfirmationPath = "Assets/Resources/UI/Popup/InGame/ChapterTravelConfirmationPopup.prefab";
    private ChapterOneFlowTestFixture fixture;
    private GameObject core;
    private UIManager manager;
    private ProgressMapPopup map;
    private ChapterTravelConfirmationPopup confirmation;
    private object previousManagerInstance;

    [SetUp]
    public void SetUp()
    {
        fixture = new ChapterOneFlowTestFixture();
        DataRegistry data = fixture.SceneFlow.gameObject.AddComponent<DataRegistry>();
        data.Initialize();
        SetService("data", data);
        core = new GameObject("ChapterTravelConfirmationTests");
        ResourceManager resources = core.AddComponent<ResourceManager>();
        SetService("resources", resources);

        FieldInfo instance = typeof(UIManager).GetField("<Instance>k__BackingField", BindingFlags.Static | BindingFlags.NonPublic);
        previousManagerInstance = instance.GetValue(null);
        instance.SetValue(null, null);
        manager = core.AddComponent<UIManager>();
        SerializedObject settings = new SerializedObject(manager);
        settings.FindProperty("dontDestroyOnLoad").boolValue = false;
        settings.ApplyModifiedPropertiesWithoutUndo();
        typeof(UIManager).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(manager, null);
        SetService("ui", manager);

        ProgressMapPopup mapPrefab = AssetDatabase.LoadAssetAtPath<ProgressMapPopup>(MapPath);
        ChapterTravelConfirmationPopup confirmationPrefab = AssetDatabase.LoadAssetAtPath<ChapterTravelConfirmationPopup>(ConfirmationPath);
        Assert.That(mapPrefab, Is.Not.Null);
        Assert.That(confirmationPrefab, Is.Not.Null);
        map = manager.GetPopup(mapPrefab);
        confirmation = manager.GetPopup(confirmationPrefab);
        DisablePresentation(map);
        DisablePresentation(confirmation);
        fixture.SceneFlow.InitializeSceneAudio(SceneId.Chapter01Attic);
        fixture.SceneFlow.CompleteChapter(ChapterId.Attic);
        fixture.SceneFlow.CompleteChapter(ChapterId.Stairs);
        manager.OpenPopup(map);
    }

    [TearDown]
    public void TearDown()
    {
        if (manager != null && manager.RootCanvas != null)
        {
            Object.DestroyImmediate(manager.RootCanvas.gameObject);
        }
        if (core != null)
        {
            Object.DestroyImmediate(core);
        }
        typeof(UIManager).GetField("<Instance>k__BackingField", BindingFlags.Static | BindingFlags.NonPublic)
            .SetValue(null, previousManagerInstance);
        fixture?.Dispose();
    }

    [Test]
    public void Prefabs_ReferenceConfirmationAndWireControls()
    {
        ProgressMapPopup mapPrefab = AssetDatabase.LoadAssetAtPath<ProgressMapPopup>(MapPath);
        ChapterTravelConfirmationPopup popupPrefab = AssetDatabase.LoadAssetAtPath<ChapterTravelConfirmationPopup>(ConfirmationPath);
        Assert.That(new SerializedObject(mapPrefab).FindProperty("travelConfirmationPrefab").objectReferenceValue, Is.SameAs(popupPrefab));
        SerializedObject serialized = new SerializedObject(popupPrefab);
        Assert.That(serialized.FindProperty("confirmButton").objectReferenceValue, Is.Not.Null);
        Assert.That(serialized.FindProperty("cancelButton").objectReferenceValue, Is.Not.Null);
        Assert.That(serialized.FindProperty("destinationText").objectReferenceValue, Is.Not.Null);
        Assert.That(popupPrefab.GetComponent<ExitConfirmationPopup>(), Is.Null);
    }

    [Test]
    public void LockedAndCurrentDestinations_DoNotOpenConfirmation()
    {
        Assert.That(map.TryTravelTo(ChapterId.Attic), Is.False);
        Assert.That(map.TryTravelTo(ChapterId.LivingRoom), Is.False);
        Assert.That(manager.TopPopup, Is.SameAs(map));
        Assert.That(confirmation.IsOpen, Is.False);
    }

    [Test]
    public void UnlockedButIncompleteDestination_CannotOpenConfirmationFromEitherButton()
    {
        fixture.SceneFlow.ResetChapterProgress();
        fixture.SceneFlow.CompleteChapter(ChapterId.Attic);
        map.RefreshDestinations();
        Assert.That(fixture.SceneFlow.IsChapterUnlocked(ChapterId.Stairs), Is.True);
        Assert.That(fixture.SceneFlow.IsChapterCompleted(ChapterId.Stairs), Is.False);
        Assert.That(map.TryTravelTo(ChapterId.Stairs), Is.False);
        foreach (string field in new[] { "slotButton", "indexButton" })
        {
            Button button = DestinationButton(ChapterId.Stairs, field, false);
            button.onClick.Invoke();
            Assert.That(manager.TopPopup, Is.SameAs(map));
            Assert.That(confirmation.IsOpen, Is.False);
        }
    }

    [Test]
    public void CompletionRevokedBeforeConfirm_RejectsStillUnlockedDestination()
    {
        OpenConfirmation();
        fixture.SceneFlow.ResetChapterProgress();
        fixture.SceneFlow.CompleteChapter(ChapterId.Attic);
        Assert.That(fixture.SceneFlow.CanTravelToChapter(ChapterId.Stairs), Is.True);
        Assert.That(fixture.SceneFlow.IsChapterCompleted(ChapterId.Stairs), Is.False);
        Assert.That(confirmation.ConfirmTravel(), Is.False);
        AssertMapRemainsOpen();
    }

    [TestCase("slotButton")]
    [TestCase("indexButton")]
    public void DestinationButton_OpensConfirmationWithoutStartingTravel(string field)
    {
        DestinationButton(ChapterId.Stairs, field).onClick.Invoke();
        Assert.That(manager.TopPopup, Is.SameAs(confirmation));
        Assert.That(confirmation.IsOpen, Is.True);
        Assert.That(confirmation.Destination, Is.EqualTo(ChapterId.Stairs));
        Assert.That(fixture.SceneFlow.IsTransitioning, Is.False);
        Assert.That(fixture.SceneFlow.CurrentChapterId, Is.EqualTo(ChapterId.Attic));
    }

    [Test]
    public void AtticCard_OpensConfirmationWhenReturningFromStairs()
    {
        fixture.SceneFlow.InitializeSceneAudio(SceneId.Chapter02Stairs);
        map.RefreshDestinations();
        DestinationButton(ChapterId.Attic, "slotButton").onClick.Invoke();
        Assert.That(manager.TopPopup, Is.SameAs(confirmation));
        Assert.That(confirmation.IsOpen, Is.True);
        Assert.That(confirmation.Destination, Is.EqualTo(ChapterId.Attic));
        Assert.That(fixture.SceneFlow.IsTransitioning, Is.False);
        Assert.That(fixture.SceneFlow.CurrentChapterId, Is.EqualTo(ChapterId.Stairs));
    }

    [Test]
    public void CancelButton_LeavesMapOpenWithoutTravel()
    {
        OpenConfirmation();
        Button cancel = (Button)new SerializedObject(confirmation).FindProperty("cancelButton").objectReferenceValue;
        cancel.onClick.Invoke();
        AssertMapRemainsOpen();
    }

    [Test]
    public void CloseButton_LeavesMapOpenWithoutTravel()
    {
        OpenConfirmation();
        Button close = (Button)new SerializedObject(confirmation).FindProperty("closeButton").objectReferenceValue;
        Assert.That(close, Is.Not.Null);
        close.onClick.Invoke();
        AssertMapRemainsOpen();
    }

    [Test]
    public void Back_CancelsConfirmationAndKeepsMapOpen()
    {
        OpenConfirmation();
        Assert.That(manager.HandleBack(), Is.True);
        AssertMapRemainsOpen();
    }

    [Test]
    public void DuplicateRequest_DoesNotReplacePendingConfirmation()
    {
        OpenConfirmation();
        Assert.That(map.TryTravelTo(ChapterId.Stairs), Is.False);
        Assert.That(manager.GetPopup(AssetDatabase.LoadAssetAtPath<ChapterTravelConfirmationPopup>(ConfirmationPath)), Is.SameAs(confirmation));
        Assert.That(manager.TopPopup, Is.SameAs(confirmation));
        Assert.That(confirmation.Destination, Is.EqualTo(ChapterId.Stairs));
    }

    [Test]
    public void Confirm_ClosesOnceEvenWhenEditModeTravelFails()
    {
        OpenConfirmation();
        Button confirm = (Button)new SerializedObject(confirmation).FindProperty("confirmButton").objectReferenceValue;
        confirm.onClick.Invoke();
        AssertMapRemainsOpen();
        Assert.That(confirmation.ConfirmTravel(), Is.False);
        Assert.That(fixture.SceneFlow.IsTransitioning, Is.False);
    }

    [Test]
    public void ResetBeforeConfirm_RejectsStaleDestination()
    {
        OpenConfirmation();
        fixture.SceneFlow.ResetChapterProgress();
        fixture.SceneFlow.InitializeSceneAudio(SceneId.Chapter01Attic);
        Assert.That(fixture.SceneFlow.CanTravelToChapter(ChapterId.Stairs), Is.False);
        Assert.That(confirmation.ConfirmTravel(), Is.False);
        AssertMapRemainsOpen();
    }

    [Test]
    public void TransitionBeforeConfirm_RejectsRequest()
    {
        OpenConfirmation();
        FieldInfo travelling = typeof(SceneFlowManager).GetField("isTravelling", BindingFlags.Instance | BindingFlags.NonPublic);
        travelling.SetValue(fixture.SceneFlow, true);
        try
        {
            Assert.That(confirmation.ConfirmTravel(), Is.False);
            Assert.That(confirmation.IsOpen, Is.False);
            Assert.That(fixture.SceneFlow.CurrentChapterId, Is.EqualTo(ChapterId.Attic));
        }
        finally
        {
            travelling.SetValue(fixture.SceneFlow, false);
        }
    }

    [Test]
    public void HiddenMap_CancelsPendingConfirmation()
    {
        OpenConfirmation();
        map.Close();
        Assert.That(confirmation.IsOpen, Is.False);
        Assert.That(confirmation.ConfirmTravel(), Is.False);
        Assert.That(fixture.SceneFlow.IsTransitioning, Is.False);
    }

    [Test]
    public void CancelThenRequestAnotherDestination_UpdatesCachedPopup()
    {
        OpenConfirmation();
        confirmation.CancelTravel();
        fixture.SceneFlow.InitializeSceneAudio(SceneId.Chapter02Stairs);
        map.RefreshDestinations();
        Assert.That(map.TryTravelTo(ChapterId.Attic), Is.True);
        Assert.That(manager.TopPopup, Is.SameAs(confirmation));
        Assert.That(confirmation.Destination, Is.EqualTo(ChapterId.Attic));
        Assert.That(fixture.SceneFlow.IsTransitioning, Is.False);
    }

    private void OpenConfirmation()
    {
        Assert.That(map.TryTravelTo(ChapterId.Stairs), Is.True);
        Assert.That(manager.TopPopup, Is.SameAs(confirmation));
    }

    private void AssertMapRemainsOpen()
    {
        Assert.That(confirmation.IsOpen, Is.False);
        Assert.That(map.IsOpen, Is.True);
        Assert.That(manager.TopPopup, Is.SameAs(map));
        Assert.That(fixture.SceneFlow.IsTransitioning, Is.False);
        Assert.That(fixture.SceneFlow.CurrentChapterId, Is.EqualTo(ChapterId.Attic));
    }

    private Button DestinationButton(ChapterId chapter, string field, bool interactable = true)
    {
        SerializedProperty destinations = new SerializedObject(map).FindProperty("destinations");
        for (int i = 0; i < destinations.arraySize; i++)
        {
            SerializedProperty destination = destinations.GetArrayElementAtIndex(i);
            if ((ChapterId)destination.FindPropertyRelative("chapterId").enumValueIndex == chapter)
            {
                Button button = (Button)destination.FindPropertyRelative(field).objectReferenceValue;
                Assert.That(button, Is.Not.Null);
                Assert.That(button.interactable, Is.EqualTo(interactable));
                return button;
            }
        }
        Assert.Fail("Missing destination: " + chapter);
        return null;
    }

    private static void DisablePresentation(UIBase popup)
    {
        SerializedObject presentation = new SerializedObject(popup.GetComponent<UIPresentation>());
        presentation.FindProperty("preset").objectReferenceValue = null;
        presentation.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetService(string name, Component service)
    {
        typeof(GameServices).GetField(name, BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, service);
    }
}
