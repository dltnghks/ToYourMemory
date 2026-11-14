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
    public void DevelopmentSetup_OnlyFirstTwoChaptersAreCompletedAndUnlocked()
    {
        fixture.SceneFlow.InitializeSceneAudio(SceneId.TestScene);
        typeof(SceneFlowManager).GetMethod("ConfigureCompletedChaptersForDevelopment", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(fixture.SceneFlow, new object[] { ChapterId.Stairs });
        ProgressMapPopup popup = CreatePopup();
        popup.Show();
        foreach (ChapterId chapter in new[] { ChapterId.Attic, ChapterId.Stairs, ChapterId.LivingRoom, ChapterId.Hallway, ChapterId.OwnerRoom })
        {
            bool available = chapter == ChapterId.Attic || chapter == ChapterId.Stairs;
            Assert.That(fixture.SceneFlow.IsChapterCompleted(chapter), Is.EqualTo(available), chapter.ToString());
            Assert.That(fixture.SceneFlow.IsChapterUnlocked(chapter), Is.EqualTo(available), chapter.ToString());
            SerializedProperty entry = GetDestination(popup, chapter);
            Assert.That(((Button)entry.FindPropertyRelative("slotButton").objectReferenceValue).interactable, Is.True);
            Assert.That(((Button)entry.FindPropertyRelative("indexButton").objectReferenceValue).interactable, Is.True);
            Assert.That(((GameObject)entry.FindPropertyRelative("lockedOverlay").objectReferenceValue).activeSelf, Is.EqualTo(!available));
        }
    }

    [Test]
    public void ResetProgress_RemovesDevelopmentChapterLimitForNormalProgression()
    {
        typeof(SceneFlowManager).GetMethod("ConfigureCompletedChaptersForDevelopment", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(fixture.SceneFlow, new object[] { ChapterId.Stairs });
        Assert.That(fixture.SceneFlow.IsChapterUnlocked(ChapterId.LivingRoom), Is.False);
        fixture.SceneFlow.ResetChapterProgress();
        fixture.SceneFlow.CompleteChapter(ChapterId.Stairs);
        fixture.SceneFlow.CompleteChapter(ChapterId.LivingRoom);
        Assert.That(fixture.SceneFlow.IsChapterUnlocked(ChapterId.LivingRoom), Is.True);
        Assert.That(fixture.SceneFlow.IsChapterCompleted(ChapterId.Attic), Is.False);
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
        fixture.SceneFlow.CompleteChapter(ChapterId.Attic);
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
            Assert.That(slot.interactable, Is.True, slot.name);
            Assert.That(index.interactable, Is.EqualTo(slot.interactable), index.name);
            Assert.That(slot.targetGraphic.raycastTarget, Is.True);
            Assert.That(index.targetGraphic.raycastTarget, Is.True);
        }

        Assert.That(popup.TryTravelTo(ChapterId.Stairs), Is.False);
        Assert.That(popup.TryTravelTo(ChapterId.LivingRoom), Is.False);
        fixture.SceneFlow.InitializeSceneAudio(SceneId.Chapter01Attic);
        popup.RefreshDestinations();
        Assert.That(popupObject.transform.Find("MapPanel/MapSlotStairs").GetComponent<Button>().interactable, Is.True);
        Assert.That(popupObject.transform.Find("MapPanel/MapSlotAttic").GetComponent<Button>().interactable, Is.True);
    }

    [TestCase(ChapterId.Attic)]
    [TestCase(ChapterId.Stairs)]
    public void CompletedDestination_HoverEnlargesOnlyTheNameTag(ChapterId chapter)
    {
        fixture.SceneFlow.CompleteChapter(chapter);
        fixture.SceneFlow.InitializeSceneAudio(chapter == ChapterId.Attic ? SceneId.Chapter02Stairs : SceneId.Chapter01Attic);
        ProgressMapPopup popup = CreatePopup();
        popup.Show();
        SerializedProperty destination = GetDestination(popup, chapter);
        Button slot = (Button)destination.FindPropertyRelative("slotButton").objectReferenceValue;
        Button label = (Button)destination.FindPropertyRelative("indexButton").objectReferenceValue;
        UnityEngine.UI.Image image = (UnityEngine.UI.Image)destination.FindPropertyRelative("progressImage").objectReferenceValue;
        Assert.That(slot.interactable && label.interactable, Is.True);
        Assert.That(label.GetComponent<UIButtonMotion>(), Is.Null);
        UIButtonMotion motion = slot.GetComponent<UIButtonMotion>();
        Assert.That(motion, Is.Not.Null);
        Assert.That(new SerializedObject(motion).FindProperty("motionTarget").objectReferenceValue, Is.SameAs(label.transform));
        typeof(UIButtonMotion).GetMethod("OnEnable", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(motion, null);
        Vector3 slotScale = slot.transform.localScale;
        Vector3 imageScale = image.transform.lossyScale;
        Vector3 labelScale = label.transform.localScale;

        ExecuteEvents.Execute(slot.gameObject, new PointerEventData(null), ExecuteEvents.pointerEnterHandler);
        DOTween.Complete(label.transform);
        Assert.That(Vector3.Distance(label.transform.localScale, labelScale * 1.05f), Is.LessThan(0.0001f));
        DispatchHover(label.transform, true);
        DOTween.Complete(label.transform);
        Assert.That(Vector3.Distance(label.transform.localScale, labelScale * 1.05f), Is.LessThan(0.0001f));
        Assert.That(slot.transform.localScale, Is.EqualTo(slotScale));
        Assert.That(image.transform.lossyScale, Is.EqualTo(imageScale));
        DispatchHover(label.transform, false);
        DOTween.Complete(label.transform);
        Assert.That(label.transform.localScale, Is.EqualTo(labelScale));
        motion.OnPointerEnter(new PointerEventData(null));
        DOTween.Complete(label.transform);
        popup.Hide();
        // Edit Mode does not dispatch MonoBehaviour.OnDisable on the instantiated UI.
        typeof(UIButtonMotion).GetMethod("OnDisable", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(motion, null);
        Assert.That(label.transform.localScale, Is.EqualTo(labelScale));
        Assert.That(image.transform.lossyScale, Is.EqualTo(imageScale));
    }

    [TestCase(ChapterId.Attic)]
    [TestCase(ChapterId.Stairs)]
    [TestCase(ChapterId.LivingRoom)]
    [TestCase(ChapterId.OwnerRoom)]
    [TestCase(ChapterId.Hallway)]
    public void IncompleteDestination_HoverEnlargesOnlyTheNameTag(ChapterId chapter)
    {
        fixture.SceneFlow.InitializeSceneAudio(SceneId.Chapter02Stairs);
        ProgressMapPopup popup = CreatePopup();
        popup.Show();
        SerializedProperty destination = GetDestination(popup, chapter);
        Button slot = (Button)destination.FindPropertyRelative("slotButton").objectReferenceValue;
        Button label = (Button)destination.FindPropertyRelative("indexButton").objectReferenceValue;
        Assert.That(fixture.SceneFlow.IsChapterCompleted(chapter), Is.False);
        Assert.That(slot.interactable && label.interactable, Is.True);
        UIButtonMotion motion = slot.GetComponent<UIButtonMotion>();
        Assert.That(motion, Is.Not.Null);
        Assert.That(motion.enabled, Is.True);
        Assert.That(new SerializedObject(motion).FindProperty("motionTarget").objectReferenceValue, Is.SameAs(label.transform));
        typeof(UIButtonMotion).GetMethod("OnEnable", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(motion, null);
        Vector3 slotScale = slot.transform.localScale;
        Vector3 labelScale = label.transform.localScale;
        DispatchHover(label.transform, true);
        DOTween.Complete(label.transform);
        Assert.That(slot.transform.localScale, Is.EqualTo(slotScale));
        Assert.That(Vector3.Distance(label.transform.localScale, labelScale * 1.05f), Is.LessThan(0.0001f));
        DispatchHover(label.transform, false);
        DOTween.Complete(label.transform);
        Assert.That(label.transform.localScale, Is.EqualTo(labelScale));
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

    private static void DispatchHover(Transform target, bool entered)
    {
        // uGUI sends enter/exit to every ancestor; ExecuteHierarchy stops at the child Button.
        while (target != null)
        {
            if (entered)
            {
                ExecuteEvents.Execute(target.gameObject, new PointerEventData(null), ExecuteEvents.pointerEnterHandler);
            }
            else
            {
                ExecuteEvents.Execute(target.gameObject, new PointerEventData(null), ExecuteEvents.pointerExitHandler);
            }
            target = target.parent;
        }
    }

    [Test]
    public void Prefab_WiresEveryCardAndKeepsLockGraphicsPassive()
    {
        ProgressMapPopup popup = CreatePopup();
        SerializedProperty destinations = new SerializedObject(popup).FindProperty("destinations");
        for (int i = 0; i < destinations.arraySize; i++)
        {
            SerializedProperty destination = destinations.GetArrayElementAtIndex(i);
            ChapterId chapter = (ChapterId)destination.FindPropertyRelative("chapterId").enumValueIndex;
            UnityEngine.UI.Image image = destination.FindPropertyRelative("progressImage").objectReferenceValue as UnityEngine.UI.Image;
            GameObject overlay = destination.FindPropertyRelative("lockedOverlay").objectReferenceValue as GameObject;
            Sprite before = destination.FindPropertyRelative("beforeImage").objectReferenceValue as Sprite;
            Sprite after = destination.FindPropertyRelative("afterImage").objectReferenceValue as Sprite;
            Sprite current = destination.FindPropertyRelative("currentImage").objectReferenceValue as Sprite;
            Assert.That(image, Is.Not.Null);
            Assert.That(overlay, Is.Not.Null);
            Assert.That(before, Is.Not.Null);
            Assert.That(after, Is.Not.Null);
            Assert.That(AssetDatabase.GetAssetPath(after), Is.EqualTo(ArtPath("AfterClear", chapter)));
            Assert.That(AssetDatabase.GetAssetPath(before), Is.EqualTo(ArtPath(chapter == ChapterId.Attic ? "AfterClear" : "BeforeClear", chapter)));
            if (chapter == ChapterId.Attic || chapter == ChapterId.Stairs)
            {
                Assert.That(current, Is.Not.Null);
                Assert.That(AssetDatabase.GetAssetPath(current), Is.EqualTo(CurrentArtPath(chapter)));
            }
            else
            {
                Assert.That(current, Is.Null);
            }
            Assert.That(image.raycastTarget, Is.False);
            Assert.That(image.preserveAspect, Is.True);
            Assert.That(overlay.activeSelf, Is.EqualTo(chapter != ChapterId.Attic));
            Assert.That(image.sprite, Is.SameAs(chapter == ChapterId.Attic ? after : before));
            foreach (UnityEngine.UI.Graphic graphic in overlay.GetComponentsInChildren<UnityEngine.UI.Graphic>(true))
            {
                Assert.That(graphic.raycastTarget, Is.False);
            }
            UnityEngine.UI.Image icon = overlay.transform.Find("LockIcon").GetComponent<UnityEngine.UI.Image>();
            Assert.That(AssetDatabase.GetAssetPath(icon.sprite), Is.EqualTo("Assets/06.UI/MainUI/Map/GUI_UI_IconLock_01.png"));
        }
    }

    [Test]
    public void NewProgress_ShowsOnlyTheAtticUnlocked()
    {
        fixture.SceneFlow.InitializeSceneAudio(SceneId.Chapter01Attic);
        ProgressMapPopup popup = CreatePopup();
        popup.Show();
        AssertCard(popup, ChapterId.Attic, true);
        AssertCard(popup, ChapterId.Stairs, false);
        AssertCard(popup, ChapterId.LivingRoom, false);
        AssertCard(popup, ChapterId.Hallway, false);
        AssertCard(popup, ChapterId.OwnerRoom, false);
    }

    [Test]
    public void CurrentChapter_StaysVisuallyUnlockedAndInteractive()
    {
        fixture.SceneFlow.InitializeSceneAudio(SceneId.Chapter02Stairs);
        ProgressMapPopup popup = CreatePopup();
        popup.Show();
        AssertCard(popup, ChapterId.Attic, true);
        AssertCard(popup, ChapterId.Stairs, true);
        UnityEngine.UI.Button button = (UnityEngine.UI.Button)GetDestination(popup, ChapterId.Stairs)
            .FindPropertyRelative("slotButton").objectReferenceValue;
        Assert.That(button.interactable, Is.True);
    }

    [Test]
    public void ChapterCompletion_RefreshesTheNextCardWithoutReopening()
    {
        fixture.SceneFlow.InitializeSceneAudio(SceneId.Chapter01Attic);
        ProgressMapPopup popup = CreatePopup();
        popup.Show();
        AssertCard(popup, ChapterId.Stairs, false);
        fixture.SceneFlow.CompleteChapter(ChapterId.Attic);
        AssertCard(popup, ChapterId.Stairs, true);
        UnityEngine.UI.Button button = (UnityEngine.UI.Button)GetDestination(popup, ChapterId.Stairs)
            .FindPropertyRelative("slotButton").objectReferenceValue;
        Assert.That(button.interactable, Is.True);
        fixture.SceneFlow.CompleteChapter(ChapterId.Stairs);
        Assert.That(button.interactable, Is.True);
    }

    [Test]
    public void VisitedChapter_StaysUnlockedAfterReturningToTheAttic()
    {
        fixture.SceneFlow.InitializeSceneAudio(SceneId.Chapter03LivingRoom);
        fixture.SceneFlow.InitializeSceneAudio(SceneId.Chapter01Attic);
        ProgressMapPopup popup = CreatePopup();
        popup.Show();
        AssertCard(popup, ChapterId.LivingRoom, true);
    }

    [Test]
    public void ResetProgress_RestoresLocksWhenThePopupIsReopened()
    {
        fixture.SceneFlow.InitializeSceneAudio(SceneId.Chapter02Stairs);
        ProgressMapPopup popup = CreatePopup();
        popup.Show();
        AssertCard(popup, ChapterId.Stairs, true);
        popup.Close();
        fixture.SceneFlow.ResetChapterProgress();
        fixture.SceneFlow.InitializeSceneAudio(SceneId.Chapter01Attic);
        popup.Show();
        AssertCard(popup, ChapterId.Stairs, false);
    }

    [Test]
    public void CurrentChapter_RefreshMovesImageBetweenAtticAndStairs()
    {
        fixture.SceneFlow.InitializeSceneAudio(SceneId.Chapter01Attic);
        ProgressMapPopup popup = CreatePopup();
        popup.Show();
        AssertCard(popup, ChapterId.Attic, true);

        fixture.SceneFlow.InitializeSceneAudio(SceneId.Chapter02Stairs);
        popup.RefreshDestinations();
        AssertCard(popup, ChapterId.Attic, true);
        AssertCard(popup, ChapterId.Stairs, true);

        fixture.SceneFlow.InitializeSceneAudio(SceneId.Chapter01Attic);
        popup.RefreshDestinations();
        AssertCard(popup, ChapterId.Attic, true);
        AssertCard(popup, ChapterId.Stairs, true);
    }

    [Test]
    public void ReopeningMap_RestoresCurrentChapterImage()
    {
        fixture.SceneFlow.InitializeSceneAudio(SceneId.Chapter02Stairs);
        ProgressMapPopup popup = CreatePopup();
        popup.Show();
        AssertCard(popup, ChapterId.Stairs, true);
        popup.Close();
        fixture.SceneFlow.InitializeSceneAudio(SceneId.Chapter01Attic);
        popup.Show();
        AssertCard(popup, ChapterId.Attic, true);
        AssertCard(popup, ChapterId.Stairs, true);
    }

    [TestCase(SceneId.Chapter03LivingRoom, ChapterId.LivingRoom)]
    [TestCase(SceneId.Chapter04Hallway, ChapterId.Hallway)]
    [TestCase(SceneId.Chapter05OwnerRoom, ChapterId.OwnerRoom)]
    public void CurrentChapterWithoutSpecificImage_UsesUnlockedImage(SceneId scene, ChapterId chapter)
    {
        fixture.SceneFlow.InitializeSceneAudio(scene);
        Assert.That(fixture.SceneFlow.CurrentChapterId, Is.EqualTo(chapter));
        ProgressMapPopup popup = CreatePopup();
        popup.Show();
        AssertCard(popup, chapter, true);
    }

    private static SerializedProperty GetDestination(ProgressMapPopup popup, ChapterId chapter)
    {
        SerializedProperty destinations = new SerializedObject(popup).FindProperty("destinations");
        for (int i = 0; i < destinations.arraySize; i++)
        {
            SerializedProperty destination = destinations.GetArrayElementAtIndex(i);
            if ((ChapterId)destination.FindPropertyRelative("chapterId").enumValueIndex == chapter)
            {
                return destination;
            }
        }
        Assert.Fail("Missing map destination: " + chapter);
        return null;
    }

    private void AssertCard(ProgressMapPopup popup, ChapterId chapter, bool unlocked)
    {
        SerializedProperty destination = GetDestination(popup, chapter);
        UnityEngine.UI.Image image = (UnityEngine.UI.Image)destination.FindPropertyRelative("progressImage").objectReferenceValue;
        GameObject overlay = (GameObject)destination.FindPropertyRelative("lockedOverlay").objectReferenceValue;
        Assert.That(overlay.activeSelf, Is.EqualTo(!unlocked));
        bool hasCurrentArt = chapter == ChapterId.Attic || chapter == ChapterId.Stairs;
        string expectedPath = fixture.SceneFlow.CurrentChapterId == chapter && hasCurrentArt
            ? CurrentArtPath(chapter)
            : ArtPath(unlocked ? "AfterClear" : "BeforeClear", chapter);
        Assert.That(AssetDatabase.GetAssetPath(image.sprite), Is.EqualTo(expectedPath));
    }

    private static string CurrentArtPath(ChapterId chapter)
    {
        return "Assets/06.UI/MainUI/Map/Current/Chap_" + ((int)chapter).ToString("00") + "_Lolo_image.png";
    }

    private static string ArtPath(string state, ChapterId chapter)
    {
        return "Assets/06.UI/MainUI/Map/" + state + "/Chap_" + ((int)chapter).ToString("00") + "_image.png";
    }
}
