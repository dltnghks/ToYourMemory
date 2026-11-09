using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;

public sealed class HintChecklistPlaybackTests
{
    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
    [UnityTearDown]
    public IEnumerator TearDown()
    {
        if (Application.isPlaying)
        {
            yield return new ExitPlayMode();
        }
    }

    [UnityTest]
    public IEnumerator AutomaticCompletion_UsesRuntimeAnimationsAndPreservesManualOwnership()
    {
        yield return new EnterPlayMode();
        GameServices.Manager.gameObject.SetActive(false);
        Run(test => test.AutomaticCompletion_OpensChecksAndClosesWithoutPausingGameplay());
        Run(test => test.CompletionInManuallyOpenedPanel_DoesNotAutoCloseIt());
        Run(test => test.CompletionDuringOtherStates_WaitsForPlaying(GameState.Puzzle));
        Run(test => test.CompletionDuringOtherStates_WaitsForPlaying(GameState.Cutscene));
        Run(test => test.CompletionDuringOtherStates_WaitsForPlaying(GameState.Paused));
        Run(test => test.CompletionWhileParentIsHidden_IsRetainedUntilDialogueEnds());
        Run(test => test.SeveralGoalsCompletedTogether_AreCheckedInOneOpening());
        Run(test => test.ManualDismissal_DoesNotImmediatelyReopen());
        Run(test => test.OpenPopup_DefersChecksUntilItCloses());
        Run(test => test.ManualPanelHiddenDuringCompletion_ReopensWithoutAutomaticClosing());
        Run(test => test.AutomaticHintsOff_DoesNotQueueAnOldGoalWhenEnabledAgain());
        Run(test => test.AlreadyCompletedProgressAndSessionRestore_DoNotQueueAutomaticOpening());
        Run(test => test.Reenable_DoesNotDuplicateTracking_AndDestroyUnsubscribes());
        yield return new ExitPlayMode();
    }

    private static void Run(Action<HintChecklistTests> check)
    {
        HintChecklistTests fixture = new HintChecklistTests();
        fixture.SetUp();
        try
        {
            check(fixture);
        }
        finally
        {
            fixture.TearDown();
        }
    }

    [UnityTest]
    public IEnumerator AutomaticDrawer_HoldsForRealTimeAndManualDrawerStaysOpen()
    {
        yield return new EnterPlayMode();
        GameServices.Manager.gameObject.SetActive(false);
        HintChecklistTests fixture = new HintChecklistTests();
        fixture.SetUp();
        bool previousBackground = Application.runInBackground;
        Application.runInBackground = true;
        try
        {
            GameServices.Settings.Current.Game.AutoHint = true;
            GameObject root = (GameObject)typeof(HintChecklistTests).GetField("root", PrivateInstance).GetValue(fixture);
            GameObject cameraObject = new GameObject("HintChecklistPlaybackCamera", typeof(Camera));
            cameraObject.transform.SetParent(root.transform, false);
            Camera camera = cameraObject.GetComponent<Camera>();
            camera.cullingMask = 0;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.12f, 0.15f, 0.18f);
            GameObject canvasObject = new GameObject("HintChecklistPlaybackCanvas", typeof(RectTransform), typeof(Canvas),
                typeof(UnityEngine.UI.CanvasScaler), typeof(UnityEngine.UI.GraphicRaycaster));
            canvasObject.transform.SetParent(root.transform, false);
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            UnityEngine.UI.CanvasScaler scaler = canvasObject.GetComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            HintChecklist view = (HintChecklist)typeof(HintChecklistTests).GetMethod("CreateChecklist", PrivateInstance).Invoke(fixture, null);
            view.transform.SetParent(canvasObject.transform, false);
            HintChecklistDefinition definition = AssetDatabase.LoadAssetAtPath<HintChecklistDefinition>(
                "Assets/08.ScriptableObjects/UI/Hint/Chapter1HintChecklist.asset");
            ItemDefinition duster = AssetDatabase.LoadAssetAtPath<ItemDefinition>(
                "Assets/08.ScriptableObjects/Core/ChapterContent/Attic/Inventory/Attic_Duster.asset");
            FlowProgressManager progress = GameServices.FlowProgress;
            float previousTimeScale = Time.timeScale;

            EventBus.Publish(new ItemAcquiredEvent(duster, 1));
            double deadline = Time.realtimeSinceStartupAsDouble + 2d;
            while (!view.IsExpanded && Time.realtimeSinceStartupAsDouble < deadline)
            {
                yield return null;
            }
            Assert.That(view.IsExpanded, Is.True);
            deadline = Time.realtimeSinceStartupAsDouble + 5d;
            while (view.IsPresentingCompletion && Time.realtimeSinceStartupAsDouble < deadline)
            {
                yield return null;
            }
            Assert.That(view.IsPresentingCompletion, Is.False);
            Assert.That(progress.WasChecklistEntryPresented(definition, definition.Pages[0].Entries[1]), Is.True);
            double holdStarted = Time.realtimeSinceStartupAsDouble;
            ScreenCapture.CaptureScreenshot("Temp/HintChecklistAutoOpen.png");
            yield return new WaitForSecondsRealtime(1.1f);
            Assert.That(view.IsExpanded, Is.True, "The completion must remain visible during its hold.");
            deadline = Time.realtimeSinceStartupAsDouble + 2d;
            while (view.IsExpanded && Time.realtimeSinceStartupAsDouble < deadline)
            {
                yield return null;
            }
            Assert.That(view.IsExpanded, Is.False);
            Assert.That(Time.realtimeSinceStartupAsDouble - holdStarted, Is.InRange(1.4d, 2.1d));
            Assert.That(Time.timeScale, Is.EqualTo(previousTimeScale));
            yield return new WaitForSecondsRealtime(0.4f);
            ScreenCapture.CaptureScreenshot("Temp/HintChecklistAutoClosed.png");
            yield return null;

            view.SetExpanded(true, false);
            GameServices.PuzzleProgress.SetState("attic_curtains", PuzzleState.Rewarded);
            EventBus.Publish(new FlowProgressChangedEvent(progress));
            deadline = Time.realtimeSinceStartupAsDouble + 5d;
            while (view.IsPresentingCompletion && Time.realtimeSinceStartupAsDouble < deadline)
            {
                yield return null;
            }
            Assert.That(view.IsPresentingCompletion, Is.False);
            yield return new WaitForSecondsRealtime(1.7f);
            Assert.That(view.IsExpanded, Is.True, "A manually opened panel must not inherit the automatic timer.");
            view.SetExpanded(false, false);
        }
        finally
        {
            Application.runInBackground = previousBackground;
            fixture.TearDown();
        }
        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator FreshChapter_StaysOpenPastTheAutomaticHoldUntilTabPointerClick()
    {
        yield return new EnterPlayMode();
        GameServices.Manager.gameObject.SetActive(false);
        HintChecklistTests fixture = new HintChecklistTests();
        fixture.SetUp();
        bool previousBackground = Application.runInBackground;
        Application.runInBackground = true;
        try
        {
            GameServices.Settings.Current.Game.AutoHint = true;
            GameObject root = (GameObject)typeof(HintChecklistTests).GetField("root", PrivateInstance).GetValue(fixture);
            GameObject cameraObject = new GameObject("HintChecklistInitialCamera", typeof(Camera));
            cameraObject.transform.SetParent(root.transform, false);
            Camera camera = cameraObject.GetComponent<Camera>();
            camera.cullingMask = 0;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.12f, 0.15f, 0.18f);
            GameObject canvasObject = new GameObject("HintChecklistInitialCanvas", typeof(RectTransform), typeof(Canvas),
                typeof(UnityEngine.UI.CanvasScaler), typeof(UnityEngine.UI.GraphicRaycaster));
            canvasObject.transform.SetParent(root.transform, false);
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            UnityEngine.UI.CanvasScaler scaler = canvasObject.GetComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            GameObject eventObject = new GameObject("HintChecklistInitialEventSystem", typeof(EventSystem));
            eventObject.transform.SetParent(root.transform, false);
            EventSystem events = eventObject.GetComponent<EventSystem>();

            HintChecklist view = (HintChecklist)typeof(HintChecklistTests).GetMethod("CreateChecklist", PrivateInstance).Invoke(fixture, null);
            view.transform.SetParent(canvasObject.transform, false);
            view.ConfigureChapter(ChapterId.Attic);
            double deadline = Time.realtimeSinceStartupAsDouble + 3d;
            while (!view.IsExpanded && Time.realtimeSinceStartupAsDouble < deadline)
            {
                yield return null;
            }
            Assert.That(view.IsExpanded, Is.True, "A new chapter should open the checklist without any completed goal.");
            yield return new WaitForSecondsRealtime(2f);
            Assert.That(view.IsExpanded, Is.True, "The first open must outlast the ordinary automatic-close delay.");
            ScreenCapture.CaptureScreenshot("Temp/HintChecklistInitialOpen.png");
            yield return null;

            UnityEngine.UI.Button tab = (UnityEngine.UI.Button)new SerializedObject(view)
                .FindProperty("toggleButton").objectReferenceValue;
            Assert.That(tab.IsInteractable(), Is.True);
            PointerEventData pointer = new PointerEventData(events) { button = PointerEventData.InputButton.Left };
            ExecuteEvents.Execute(tab.gameObject, pointer, ExecuteEvents.pointerClickHandler);
            Assert.That(view.IsExpanded, Is.False, "The player's tab click must dismiss the initial opening.");
            yield return new WaitForSecondsRealtime(0.4f);
            view.gameObject.SetActive(false);
            yield return null;
            view.gameObject.SetActive(true);
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.That(view.IsExpanded, Is.False, "Reactivating the checklist must respect the explicit dismissal.");
        }
        finally
        {
            Application.runInBackground = previousBackground;
            fixture.TearDown();
        }
        yield return new ExitPlayMode();
    }
}
