using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public sealed class SoundSheetUiTests
{
    [Test]
    public void DialogueTimedCharacters_ReuseOneManagedLoopAndSkipReleasesSource()
    {
        GameObject root = LoadDialoguePresenter();
        using (UiAudioContext audio = new UiAudioContext())
        {
            try
            {
                DialoguePresenterBase presenter = root.GetComponent<DialoguePresenterBase>();
                presenter.ShowLine(new DialogueLineDefinition(), "ABC");
                DialogueTypewriter typewriter = (DialogueTypewriter)GetField(presenter, "typewriter");
                typewriter.Tick(1f, 1f);
                Invoke(presenter, "PlayTypewriterSound", 0);
                Assert.AreEqual(1, audio.LoopCount);
                AudioSource source = audio.Audio.GetComponentInChildren<AudioSource>();
                AudioSource[] sources = audio.Audio.GetComponentsInChildren<AudioSource>();
                foreach (AudioSource candidate in sources)
                {
                    if (candidate.clip != null)
                    {
                        source = candidate;
                    }
                }

                typewriter.Tick(1f, 1f);
                Invoke(presenter, "PlayTypewriterSound", 1);
                Assert.AreEqual(1, audio.LoopCount);
                Assert.IsTrue(presenter.TryCompleteCurrentLine());
                Assert.AreEqual(0, audio.LoopCount);
                Assert.IsNull(source.clip);
                Assert.IsNull(GetField(presenter, "typewriterSound"));
            }
            finally
            {
                root.GetComponent<UIPresentation>().Stop();
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }

    [Test]
    public void TutorialGauge_ResetReleasesManagedLoopReservation()
    {
        GameObject root = new GameObject("SoundSheetUiTests", typeof(RectTransform));
        using (UiAudioContext audio = new UiAudioContext())
        {
            try
            {
                TutorialPopupView view = root.AddComponent<TutorialPopupView>();
                IDisposable playback = audio.Audio.PlayLoop(SoundId.UiTutorialCloseGauge);
                Assert.IsNotNull(playback);
                SetField(view, "closeHoldSound", playback);
                Assert.AreEqual(1, audio.LoopCount);

                Invoke(view, "ResetHoldProgress");

                Assert.AreEqual(0, audio.LoopCount);
                Assert.IsNull(GetField(view, "closeHoldSound"));
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }

    [Test]
    public void AlbumHover_PreservesExplicitClickOverride()
    {
        GameObject root = CreateButton();
        try
        {
            Button button = root.GetComponent<Button>();
            UIButtonSound.Configure(button, SoundId.None);
            UIButtonSound.ConfigureDefault(button, SoundId.UiConfirm, SoundId.AlbumCardHover);
            UIButtonSound.ConfigureDefault(button, SoundId.UiCancel);

            UIButtonSound sound = root.GetComponent<UIButtonSound>();
            Assert.AreEqual(SoundId.None, GetField(sound, "clickSoundId"));
            Assert.AreEqual(SoundId.AlbumCardHover, GetField(sound, "hoverSoundId"));
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void ExistingConfigureSignature_PreservesChosenHover()
    {
        GameObject root = CreateButton();
        try
        {
            Button button = root.GetComponent<Button>();
            UIButtonSound.Configure(button, SoundId.UiConfirm, SoundId.AlbumCardHover);
            UIButtonSound.Configure(button, SoundId.UiCancel);

            UIButtonSound sound = root.GetComponent<UIButtonSound>();
            Assert.AreEqual(SoundId.UiCancel, GetField(sound, "clickSoundId"));
            Assert.AreEqual(SoundId.AlbumCardHover, GetField(sound, "hoverSoundId"));
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [TestCase(typeof(AlbumSlotView))]
    [TestCase(typeof(AlbumMemorySlotView))]
    public void AlbumCard_UsesDedicatedHover(Type viewType)
    {
        GameObject root = CreateButton();
        try
        {
            Component view = root.AddComponent(viewType);
            Invoke(view, "Awake");

            UIButtonSound sound = root.GetComponent<UIButtonSound>();
            Assert.AreEqual(SoundId.AlbumCardHover, GetField(sound, "hoverSoundId"));
            Assert.AreEqual(SoundId.UiConfirm, GetField(sound, "clickSoundId"));
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [TestCase("ResetHoldProgress")]
    [TestCase("OnDisable")]
    [TestCase("OnDestroy")]
    public void TutorialGauge_CleansUpPlayback(string lifecycleMethod)
    {
        GameObject root = new GameObject("SoundSheetUiTests", typeof(RectTransform));
        try
        {
            TutorialPopupView view = root.AddComponent<TutorialPopupView>();
            PlaybackHandle playback = new PlaybackHandle();
            SetField(view, "closeHoldSound", playback);
            SetField(view, "holdElapsedSeconds", 0.5f);

            Invoke(view, lifecycleMethod);
            Invoke(view, lifecycleMethod);

            Assert.AreEqual(1, playback.DisposeCount);
            Assert.IsNull(GetField(view, "closeHoldSound"));
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void TutorialGauge_NonInteractiveButtonCancelsProgressAndPlayback()
    {
        GameObject root = CreateButton();
        try
        {
            TutorialPopupView view = root.AddComponent<TutorialPopupView>();
            Button button = root.GetComponent<Button>();
            button.interactable = false;
            PlaybackHandle playback = new PlaybackHandle();
            SetField(view, "confirmButton", button);
            SetField(view, "canClose", true);
            SetField(view, "closedCallback", (Action)(() => { }));
            SetField(view, "holdElapsedSeconds", 0.5f);
            SetField(view, "closeHoldSound", playback);

            Invoke(view, "Update");

            Assert.AreEqual(0f, GetField(view, "holdElapsedSeconds"));
            Assert.AreEqual(1, playback.DisposeCount);
            Assert.IsNull(GetField(view, "closeHoldSound"));
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void DialogueTick_UsesParsedTextAndIgnoresWhitespaceAndHiddenFormatCharacters()
    {
        GameObject root = LoadDialoguePresenter();
        try
        {
            DialoguePresenterBase presenter = root.GetComponent<DialoguePresenterBase>();
            presenter.ShowLine(new DialogueLineDefinition(), "<b>A</b> \n\u200B\tZ");
            TMP_Text text = (TMP_Text)GetField(presenter, "dialogueText");
            DialogueTypewriter typewriter = (DialogueTypewriter)GetField(presenter, "typewriter");
            int finalLetterIndex = -1;
            for (int i = 0; i < text.textInfo.characterCount; i++)
            {
                if (text.textInfo.characterInfo[i].character == 'Z')
                {
                    finalLetterIndex = i;
                }
            }

            Assert.Greater(finalLetterIndex, 1);
            typewriter.Tick(1f, 1f);
            text.maxVisibleCharacters = 0;
            text.ForceMeshUpdate();
            Assert.IsFalse(text.textInfo.characterInfo[0].isVisible);
            Assert.IsTrue((bool)Invoke(presenter, "HasTypedTextCharacters", 0));

            typewriter.Tick(finalLetterIndex - 1f, 1f);
            Assert.IsFalse((bool)Invoke(presenter, "HasTypedTextCharacters", 1));
            typewriter.Tick(1f, 1f);
            Assert.IsTrue((bool)Invoke(presenter, "HasTypedTextCharacters", finalLetterIndex));
        }
        finally
        {
            root.GetComponent<UIPresentation>().Stop();
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    [Test]
    public void DialogueInstantCompletion_ReleasesPlaybackAndNextLineStartsSilent()
    {
        GameObject root = LoadDialoguePresenter();
        try
        {
            DialoguePresenterBase presenter = root.GetComponent<DialoguePresenterBase>();
            presenter.ShowLine(new DialogueLineDefinition(), "First line");
            PlaybackHandle firstPlayback = new PlaybackHandle();
            SetField(presenter, "typewriterSound", firstPlayback);
            SetField(presenter, "typewriterSoundStopTime", 999f);

            Assert.IsTrue(presenter.TryCompleteCurrentLine());
            Assert.AreEqual(1, firstPlayback.DisposeCount);
            Assert.IsNull(GetField(presenter, "typewriterSound"));
            Invoke(presenter, "UpdateTypewriter");
            Assert.IsNull(GetField(presenter, "typewriterSound"));
            presenter.ShowLine(new DialogueLineDefinition(), "Next line");
            Assert.IsNull(GetField(presenter, "typewriterSound"));
            Assert.AreEqual(0f, GetField(presenter, "typewriterSoundStopTime"));
        }
        finally
        {
            root.GetComponent<UIPresentation>().Stop();
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    [TestCase("OnDisable")]
    [TestCase("OnDestroy")]
    [TestCase("Hide")]
    public void DialogueVisibility_CleansUpPlayback(string lifecycleMethod)
    {
        GameObject root = LoadDialoguePresenter();
        try
        {
            DialoguePresenterBase presenter = root.GetComponent<DialoguePresenterBase>();
            presenter.ShowLine(new DialogueLineDefinition(), "First line");
            PlaybackHandle playback = new PlaybackHandle();
            SetField(presenter, "typewriterSound", playback);

            if (lifecycleMethod == "Hide")
            {
                presenter.Hide();
                presenter.Hide();
            }
            else
            {
                Invoke(presenter, lifecycleMethod);
                Invoke(presenter, lifecycleMethod);
            }

            Assert.AreEqual(1, playback.DisposeCount);
            Assert.IsNull(GetField(presenter, "typewriterSound"));
        }
        finally
        {
            root.GetComponent<UIPresentation>().Stop();
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    [Test]
    public void DialogueWhitespace_StopsPlaybackAfterGracePeriod()
    {
        GameObject root = LoadDialoguePresenter();
        try
        {
            DialoguePresenterBase presenter = root.GetComponent<DialoguePresenterBase>();
            presenter.ShowLine(new DialogueLineDefinition(), "   ");
            PlaybackHandle playback = new PlaybackHandle();
            SetField(presenter, "typewriterSound", playback);
            SetField(presenter, "typewriterSoundStopTime", -1f);
            DialogueTypewriter typewriter = (DialogueTypewriter)GetField(presenter, "typewriter");
            typewriter.Tick(1f, 1f);

            Invoke(presenter, "PlayTypewriterSound", 0);

            Assert.AreEqual(1, playback.DisposeCount);
            Assert.IsNull(GetField(presenter, "typewriterSound"));
        }
        finally
        {
            root.GetComponent<UIPresentation>().Stop();
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static GameObject CreateButton()
    {
        return new GameObject("SoundSheetUiTests", typeof(RectTransform), typeof(Image), typeof(Button));
    }

    private static GameObject LoadDialoguePresenter()
    {
        GameObject root = PrefabUtility.LoadPrefabContents("Assets/Resources/UI/Dialogue/FixedDialoguePresenter.prefab");
        Canvas canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        return root;
    }

    private static FieldInfo Field(object target, string name)
    {
        Type type = target is DialoguePresenterBase ? typeof(DialoguePresenterBase) : target.GetType();
        return type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
    }

    private static object GetField(object target, string name)
    {
        return Field(target, name).GetValue(target);
    }

    private static void SetField(object target, string name, object value)
    {
        Field(target, name).SetValue(target, value);
    }

    private static object Invoke(object target, string method, params object[] arguments)
    {
        Type type = target is DialoguePresenterBase ? typeof(DialoguePresenterBase) : target.GetType();
        return type.GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, arguments);
    }

    private sealed class PlaybackHandle : IDisposable
    {
        public int DisposeCount { get; private set; }

        public void Dispose()
        {
            DisposeCount++;
        }
    }

    private sealed class UiAudioContext : IDisposable
    {
        private readonly GameObject root;
        private readonly AudioClip clip;
        private readonly SoundDefinition[] definitions;
        private readonly FieldInfo audioCacheField;
        private readonly object previousAudioCache;

        public AudioManager Audio { get; }
        public int LoopCount => ((ICollection)GetField(Audio, "loopPlaybacks")).Count;

        public UiAudioContext()
        {
            audioCacheField = typeof(GameServices).GetField("audio", BindingFlags.Static | BindingFlags.NonPublic);
            previousAudioCache = audioCacheField.GetValue(null);
            clip = AudioClip.Create("SoundSheetUiTests", 24000, 1, 24000, false);
            SoundId[] ids = { SoundId.UiDialogueText, SoundId.UiTutorialCloseGauge };
            definitions = new SoundDefinition[ids.Length];
            for (int i = 0; i < ids.Length; i++)
            {
                definitions[i] = ScriptableObject.CreateInstance<SoundDefinition>();
                SerializedObject sound = new SerializedObject(definitions[i]);
                sound.FindProperty("soundId").intValue = (int)ids[i];
                sound.FindProperty("channel").intValue = (int)AudioChannel.Ui;
                sound.FindProperty("clips").arraySize = 1;
                sound.FindProperty("clips").GetArrayElementAtIndex(0).objectReferenceValue = clip;
                sound.ApplyModifiedPropertiesWithoutUndo();
            }

            root = new GameObject("SoundSheetUiTests Audio");
            root.SetActive(false);
            Audio = root.AddComponent<AudioManager>();
            SerializedObject manager = new SerializedObject(Audio);
            manager.FindProperty("resourcesDefinitionPath").stringValue = string.Empty;
            manager.FindProperty("initialPooledSources").intValue = 1;
            manager.FindProperty("soundDefinitions").arraySize = definitions.Length;
            for (int i = 0; i < definitions.Length; i++)
            {
                manager.FindProperty("soundDefinitions").GetArrayElementAtIndex(i).objectReferenceValue = definitions[i];
            }

            manager.ApplyModifiedPropertiesWithoutUndo();
            root.SetActive(true);
            if (((ICollection)GetField(Audio, "pooledSources")).Count == 0)
            {
                Invoke(Audio, "Awake");
            }

            audioCacheField.SetValue(null, Audio);
        }

        public void Dispose()
        {
            audioCacheField.SetValue(null, previousAudioCache);
            Object.DestroyImmediate(root);
            foreach (SoundDefinition definition in definitions)
            {
                Object.DestroyImmediate(definition);
            }

            Object.DestroyImmediate(clip);
        }
    }
}
