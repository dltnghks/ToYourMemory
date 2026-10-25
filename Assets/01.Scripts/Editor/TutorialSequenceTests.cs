using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

public sealed class TutorialSequenceTests
{
    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
    private const string MissingPanelWarning = "[TutorialPopupView] Animated panel or CanvasGroup is not assigned.";

    [Test]
    public void MoveTutorial_ContainsRotationPageWithMatchingArtworkAndCaptions()
    {
        TutorialDefinition move = AssetDatabase.LoadAssetAtPath<TutorialDefinition>(
            "Assets/Resources/Data/Tutorials/CH01/CH01_Tutorial_Move.asset");
        Assert.That(move.AdditionalPages.Count, Is.EqualTo(1));
        TutorialPopupView rotation = move.AdditionalPages[0];
        Assert.That(rotation, Is.Not.Null);
        Assert.That(rotation.name, Is.EqualTo("CH01_Tutorial_Rotation"));
        string[] sprites = rotation.GetComponentsInChildren<UnityEngine.UI.Image>(true)
            .Where(image => image.transform.IsChildOf(rotation.transform.Find("Surface/PopupCard/Content")))
            .Select(image => AssetDatabase.GetAssetPath(image.sprite)).ToArray();
        CollectionAssert.AreEquivalent(new[]
        {
            "Assets/06.UI/MainUI/Tutorial/GUI_UI_TutorialMouse_02.png",
            "Assets/06.UI/MainUI/Tutorial/GUI_UI_TutorialArrow_01.png",
            "Assets/06.UI/MainUI/Tutorial/GUI_UI_TutorialRotationarrow_01.png"
        }, sprites);
        string[] captions = rotation.GetComponentsInChildren<TMPro.TMP_Text>(true).Select(text => text.text).ToArray();
        CollectionAssert.IsSubsetOf(new[] { "조작법", "우클릭", "화면 방향 조정", "C를 길게 눌러 닫기" }, captions);
        Assert.That(ReadField(rotation, "confirmButton"), Is.Not.Null);
        Assert.That(ReadField(rotation, "closeHoldFill"), Is.Not.Null);
    }

    [Test]
    public void Presenter_KeepsOverlayAndPauseUntilAllPagesClose_AndCompletesOnce()
    {
        GameObject root = new GameObject("TutorialSequencePresenterTest");
        GameObject overlay = new GameObject("TutorialSequenceOverlay", typeof(RectTransform));
        GameObject first = new GameObject("FirstPage", typeof(RectTransform), typeof(TutorialPopupView));
        GameObject second = new GameObject("SecondPage", typeof(RectTransform), typeof(TutorialPopupView));
        TutorialDefinition definition = ScriptableObject.CreateInstance<TutorialDefinition>();
        ChapterOneTutorialPresenter presenter = root.AddComponent<ChapterOneTutorialPresenter>();
        int completed = 0;
        int callbacks = 0;
        Action<TutorialCompletedEvent> handler = data =>
        {
            if (data.Definition == definition) { completed++; }
        };
        EventBus.Subscribe(handler);
        try
        {
            overlay.SetActive(false);
            WriteField(presenter, "overlay", overlay);
            WriteField(definition, "popupPrefab", first.GetComponent<TutorialPopupView>());
            WriteField(definition, "additionalPages", new[] { second.GetComponent<TutorialPopupView>() });
            LogAssert.Expect(LogType.Warning, MissingPanelWarning);
            Assert.That(presenter.ShowTutorial(definition, () => callbacks++), Is.True);
            WriteField(presenter, "pausedGame", true);

            LogAssert.Expect(LogType.Warning, MissingPanelWarning);
            ClosePage(presenter);
            Assert.That(overlay.activeSelf, Is.True);
            Assert.That(ReadField(presenter, "pausedGame"), Is.True);
            Assert.That(((TutorialPopupView)ReadField(presenter, "activePopup")).name, Does.StartWith("SecondPage"));
            Assert.That(completed, Is.Zero);
            Assert.That(callbacks, Is.Zero);

            ClosePage(presenter);
            Assert.That(overlay.activeSelf, Is.False);
            Assert.That(ReadField(presenter, "pausedGame"), Is.False);
            Assert.That(completed, Is.EqualTo(1));
            Assert.That(callbacks, Is.EqualTo(1));
            Invoke(presenter, "CloseTutorial");
            Assert.That(completed, Is.EqualTo(1));
            Assert.That(callbacks, Is.EqualTo(1));
        }
        finally
        {
            EventBus.Unsubscribe(handler);
            TutorialPopupView active = ReadField(presenter, "activePopup") as TutorialPopupView;
            if (active != null) { Object.DestroyImmediate(active.gameObject); }
            WriteField(presenter, "overlay", null);
            Object.DestroyImmediate(root);
            Object.DestroyImmediate(overlay);
            Object.DestroyImmediate(first);
            Object.DestroyImmediate(second);
            Object.DestroyImmediate(definition);
        }
    }

    [Test]
    public void NewPage_WaitsForHeldCloseKeyToBeReleased()
    {
        Keyboard previousKeyboard = Keyboard.current;
        Keyboard keyboard = InputSystem.AddDevice<Keyboard>();
        GameObject root = new GameObject("TutorialCloseReleaseTest", typeof(RectTransform), typeof(TutorialPopupView));
        try
        {
            keyboard.MakeCurrent();
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.C));
            InputSystem.Update();
            TutorialPopupView view = root.GetComponent<TutorialPopupView>();
            LogAssert.Expect(LogType.Warning, MissingPanelWarning);
            view.Present(() => { });
            Assert.That(ReadField(view, "waitForCloseRelease"), Is.True);
            Invoke(view, "Update");
            Assert.That(ReadField(view, "holdElapsedSeconds"), Is.EqualTo(0f));
            Assert.That(ReadField(view, "waitForCloseRelease"), Is.True);

            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            InputSystem.Update();
            Invoke(view, "Update");
            Assert.That(ReadField(view, "waitForCloseRelease"), Is.False);
            Assert.That(ReadField(view, "holdElapsedSeconds"), Is.EqualTo(0f));
        }
        finally
        {
            Object.DestroyImmediate(root);
            InputSystem.RemoveDevice(keyboard);
            if (previousKeyboard != null) { previousKeyboard.MakeCurrent(); }
        }
    }

    private static void ClosePage(ChapterOneTutorialPresenter presenter)
    {
        TutorialPopupView view = (TutorialPopupView)ReadField(presenter, "activePopup");
        Object.DestroyImmediate(view.gameObject);
        WriteField(presenter, "activePopup", null);
        Invoke(presenter, "CloseTutorial");
    }

    private static object ReadField(object owner, string name) => owner.GetType().GetField(name, PrivateInstance).GetValue(owner);
    private static void WriteField(object owner, string name, object value) => owner.GetType().GetField(name, PrivateInstance).SetValue(owner, value);
    private static void Invoke(object owner, string name) => owner.GetType().GetMethod(name, PrivateInstance).Invoke(owner, null);
}
