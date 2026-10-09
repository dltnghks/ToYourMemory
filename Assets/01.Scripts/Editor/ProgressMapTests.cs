using System.Reflection;
using DG.Tweening;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[Category("CH1")]
public sealed class ProgressMapTests
{
    private const string PrefabPath = "Assets/Resources/UI/Popup/InGame/ProgressMapPopup.prefab";
    private ChapterOneFlowTestFixture fixture;
    private GameObject popupObject;

    [SetUp]
    public void SetUp()
    {
        fixture = new ChapterOneFlowTestFixture();
        DataRegistry data = fixture.SceneFlow.gameObject.AddComponent<DataRegistry>();
        data.Initialize();
        typeof(GameServices).GetField("data", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, data);
    }

    [TearDown]
    public void TearDown()
    {
        if (popupObject != null)
        {
            Object.DestroyImmediate(popupObject);
        }

        fixture?.Dispose();
    }

    [Test]
    public void EnteringStairs_AllowsAtticReturnAndKeepsStairsUnlocked()
    {
        SceneFlowManager flow = fixture.SceneFlow;
        flow.InitializeSceneAudio(SceneId.Chapter01Attic);
        Assert.That(flow.CanTravelToChapter(ChapterId.Stairs), Is.False);

        flow.InitializeSceneAudio(SceneId.Chapter02Stairs);
        Assert.That(flow.CanTravelToChapter(ChapterId.Attic), Is.True);
        Assert.That(flow.CanTravelToChapter(ChapterId.Stairs), Is.False);
        Assert.That(flow.CanTravelToChapter(ChapterId.LivingRoom), Is.False);

        flow.InitializeSceneAudio(SceneId.Chapter01Attic);
        Assert.That(flow.CanTravelToChapter(ChapterId.Stairs), Is.True);
        Assert.That(flow.CanTravelToChapter(ChapterId.Attic), Is.False);

        flow.ResetChapterProgress();
        Assert.That(flow.IsChapterUnlocked(ChapterId.Attic), Is.True);
        Assert.That(flow.CanTravelToChapter(ChapterId.Stairs), Is.False);
    }

    [Test]
    public void CompletingAttic_UnlocksStairsAndTransitionBlocksTravel()
    {
        SceneFlowManager flow = fixture.SceneFlow;
        flow.InitializeSceneAudio(SceneId.Chapter01Attic);
        flow.CompleteChapter(ChapterId.Attic);
        Assert.That(flow.CanTravelToChapter(ChapterId.Stairs), Is.True);

        FieldInfo travelling = typeof(SceneFlowManager).GetField("isTravelling", BindingFlags.Instance | BindingFlags.NonPublic);
        travelling.SetValue(flow, true);
        Assert.That(flow.IsTransitioning, Is.True);
        Assert.That(flow.CanTravelToChapter(ChapterId.Stairs), Is.False);
        Assert.That(flow.TryTravelToChapter(ChapterId.Stairs), Is.False);
    }

    [Test]
    public void Popup_ImageAndIndexShareUnlockRulesForEveryMap()
    {
        fixture.SceneFlow.InitializeSceneAudio(SceneId.Chapter02Stairs);
        ProgressMapPopup popup = CreatePopup();
        popup.Show();
        Assert.That(popup.IsOpen, Is.True);

        SerializedProperty destinations = new SerializedObject(popup).FindProperty("destinations");
        Assert.That(destinations.arraySize, Is.EqualTo(5));
        for (int i = 0; i < destinations.arraySize; i++)
        {
            SerializedProperty destination = destinations.GetArrayElementAtIndex(i);
            ChapterId chapter = (ChapterId)destination.FindPropertyRelative("chapterId").enumValueIndex;
            Button slot = destination.FindPropertyRelative("slotButton").objectReferenceValue as Button;
            Button index = destination.FindPropertyRelative("indexButton").objectReferenceValue as Button;
            Assert.That(slot, Is.Not.Null);
            Assert.That(index, Is.Not.Null);
            Assert.That(slot.interactable, Is.EqualTo(chapter == ChapterId.Attic), slot.name);
            Assert.That(index.interactable, Is.EqualTo(slot.interactable), index.name);
            Assert.That(slot.targetGraphic.raycastTarget, Is.True);
            Assert.That(index.targetGraphic.raycastTarget, Is.True);
        }

        Assert.That(popup.TryTravelTo(ChapterId.Stairs), Is.False);
        Assert.That(popup.TryTravelTo(ChapterId.LivingRoom), Is.False);
        fixture.SceneFlow.InitializeSceneAudio(SceneId.Chapter01Attic);
        popup.RefreshDestinations();
        Assert.That(popupObject.transform.Find("MapPanel/MapSlotStairs").GetComponent<Button>().interactable, Is.True);
        Assert.That(popupObject.transform.Find("MapPanel/MapSlotAttic").GetComponent<Button>().interactable, Is.False);
    }

    [TestCase("MapSlotAttic")]
    [TestCase("MapSlotStairs")]
    [TestCase("MapSlotLivingroom")]
    [TestCase("MapSlotMastersRoom")]
    [TestCase("MapSlotHallway")]
    public void SlotHover_EnlargesWholeSlotEvenWhenTravelIsDisabled(string slotName)
    {
        fixture.SceneFlow.InitializeSceneAudio(SceneId.Chapter02Stairs);
        ProgressMapPopup popup = CreatePopup();
        popup.Show();
        Transform slot = popupObject.transform.Find("MapPanel/" + slotName);
        UIButtonMotion motion = slot.GetComponent<UIButtonMotion>();
        Assert.That(motion, Is.Not.Null);
        Vector3 original = slot.localScale;
        typeof(UIButtonMotion).GetMethod("OnEnable", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(motion, null);

        motion.OnPointerEnter(new PointerEventData(null));
        DOTween.Complete(slot);
        Assert.That(Vector3.Distance(slot.localScale, original * 1.05f), Is.LessThan(0.0001f));

        motion.OnPointerExit(new PointerEventData(null));
        DOTween.Complete(slot);
        Assert.That(Vector3.Distance(slot.localScale, original), Is.LessThan(0.0001f));

        motion.OnPointerEnter(new PointerEventData(null));
        DOTween.Complete(slot);
        popup.Hide();
        // Edit Mode does not dispatch MonoBehaviour.OnDisable on the instantiated UI.
        typeof(UIButtonMotion).GetMethod("OnDisable", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(motion, null);
        Assert.That(Vector3.Distance(slot.localScale, original), Is.LessThan(0.0001f));
    }

    private ProgressMapPopup CreatePopup()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        Assert.That(prefab, Is.Not.Null);
        popupObject = Object.Instantiate(prefab);
        UIPresentation presentation = popupObject.GetComponent<UIPresentation>();
        SerializedObject serialized = new SerializedObject(presentation);
        serialized.FindProperty("preset").objectReferenceValue = null;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        return popupObject.GetComponent<ProgressMapPopup>();
    }
}
