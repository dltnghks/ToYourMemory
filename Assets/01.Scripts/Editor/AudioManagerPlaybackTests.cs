using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

public sealed class AudioManagerPlaybackTests
{
    private readonly Dictionary<string, float> mixerValues = new Dictionary<string, float>();
    private GameObject root;
    private AudioManager manager;
    private SoundDefinition definition;
    private AudioClip clip;
    private AudioMixerConfig config;
    private bool previousBackground;

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        if (!Application.isPlaying)
        {
            yield return new EnterPlayMode();
        }

        previousBackground = Application.runInBackground;
        Application.runInBackground = true;
        EditorWindow.GetWindow(Type.GetType("UnityEditor.GameView,UnityEditor")).Focus();
        config = Resources.Load<AudioMixerConfig>(AudioMixerConfig.DefaultResourcePath);
        string[] parameters =
        {
            AudioMixerConfig.MasterVolumeParameter, AudioMixerConfig.BgmVolumeParameter,
            AudioMixerConfig.SfxVolumeParameter, AudioMixerConfig.UiVolumeParameter,
            AudioMixerConfig.AmbienceVolumeParameter, AudioMixerConfig.VoiceVolumeParameter,
            AudioMixerConfig.SceneMusicGainParameter
        };
        mixerValues.Clear();
        foreach (string parameter in parameters)
        {
            Assert.IsTrue(config.Mixer.GetFloat(parameter, out float value));
            mixerValues.Add(parameter, value);
        }

        clip = AudioClip.Create("AudioManagerPlaybackTests", 48000, 1, 24000, false);
        definition = ScriptableObject.CreateInstance<SoundDefinition>();
        SerializedObject sound = new SerializedObject(definition);
        sound.FindProperty("soundId").intValue = (int)SoundId.ObjectSlide;
        sound.FindProperty("volume").floatValue = 0.4f;
        sound.FindProperty("clips").arraySize = 1;
        sound.FindProperty("clips").GetArrayElementAtIndex(0).objectReferenceValue = clip;
        sound.ApplyModifiedPropertiesWithoutUndo();

        root = new GameObject("AudioManagerPlaybackTests");
        root.SetActive(false);
        if (Object.FindFirstObjectByType<AudioListener>() == null)
        {
            root.AddComponent<AudioListener>();
        }
        manager = root.AddComponent<AudioManager>();
        SerializedObject audio = new SerializedObject(manager);
        audio.FindProperty("resourcesDefinitionPath").stringValue = string.Empty;
        audio.FindProperty("initialPooledSources").intValue = 1;
        audio.FindProperty("soundDefinitions").arraySize = 1;
        audio.FindProperty("soundDefinitions").GetArrayElementAtIndex(0).objectReferenceValue = definition;
        audio.ApplyModifiedPropertiesWithoutUndo();
        root.SetActive(true);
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
        Object.DestroyImmediate(clip);
        foreach (KeyValuePair<string, float> entry in mixerValues)
        {
            config.Mixer.SetFloat(entry.Key, entry.Value);
        }
        Application.runInBackground = previousBackground;
        if (Application.isPlaying)
        {
            yield return new ExitPlayMode();
        }
    }

    [UnityTest]
    public IEnumerator InventoryAcquisitions_CoalesceSoundWithoutDroppingItemsOrEvents()
    {
        SerializedObject sound = new SerializedObject(definition);
        sound.FindProperty("soundId").intValue = (int)SoundId.ItemAcquired;
        sound.ApplyModifiedPropertiesWithoutUndo();
        manager.RebuildDefinitions();
        SetRange(0.1f, 0.5f);
        InventoryManager inventory = root.AddComponent<InventoryManager>();
        ItemDefinition first = ScriptableObject.CreateInstance<ItemDefinition>();
        ItemDefinition second = ScriptableObject.CreateInstance<ItemDefinition>();
        FieldInfo audioService = typeof(GameServices).GetField("audio", BindingFlags.Static | BindingFlags.NonPublic);
        object previousAudio = audioService.GetValue(null);
        FieldInfo subscriberField = typeof(EventBus).GetField("Subscribers", BindingFlags.Static | BindingFlags.NonPublic);
        Dictionary<Type, Delegate> subscribers = (Dictionary<Type, Delegate>)subscriberField.GetValue(null);
        Dictionary<Type, Delegate> previousSubscribers = new Dictionary<Type, Delegate>(subscribers);
        subscribers.Clear();
        List<ItemAcquiredEvent> acquired = new List<ItemAcquiredEvent>();
        Action<ItemAcquiredEvent> onAcquired = acquired.Add;
        EventBus.Subscribe(onAcquired);
        audioService.SetValue(null, manager);
        try
        {
            Assert.IsTrue(inventory.AddItem(first, 2, root));
            AudioSource source = Source("Pooled SFX Source 1");
            Assert.IsTrue(inventory.AddItem(second, 1, root));
            Assert.AreEqual(1, PlayingClipCount());
            yield return new WaitForSecondsRealtime(0.1f);
            int sample = source.timeSamples;
            Assert.That(sample, Is.GreaterThan(2400), "The test listener must advance native audio playback.");
            Assert.IsTrue(inventory.AddItem(first, 1, root));
            Assert.AreEqual(1, PlayingClipCount());
            Assert.That(source.timeSamples, Is.GreaterThanOrEqualTo(sample), "A second acquisition must not restart the active sound.");
            Assert.AreEqual(3, inventory.GetQuantity(first));
            Assert.AreEqual(1, inventory.GetQuantity(second));
            Assert.AreEqual(3, acquired.Count);
            Assert.AreSame(first, acquired[0].Item);
            Assert.AreEqual(2, acquired[0].Quantity);
            Assert.AreSame(second, acquired[1].Item);
            Assert.AreSame(root, acquired[2].Source);
            Assert.IsFalse(inventory.AddItem(null));
            Assert.AreEqual(3, acquired.Count);

            yield return new WaitForSecondsRealtime(0.45f);
            Assert.AreEqual(0, PlayingClipCount());
            Assert.IsTrue(inventory.ReturnItem(first));
            Assert.AreEqual(0, PlayingClipCount(), "Returning an item is silent.");
            Assert.AreEqual(3, acquired.Count);
            Assert.IsTrue(inventory.AddItem(second));
            Assert.AreEqual(1, PlayingClipCount(), "A later acquisition must play again after the clip finishes.");
            Assert.AreEqual(4, acquired.Count);
        }
        finally
        {
            audioService.SetValue(null, previousAudio);
            EventBus.Unsubscribe(onAcquired);
            subscribers.Clear();
            foreach (KeyValuePair<Type, Delegate> entry in previousSubscribers)
            {
                subscribers.Add(entry.Key, entry.Value);
            }
            Object.DestroyImmediate(first);
            Object.DestroyImmediate(second);
        }
    }

    [UnityTest]
    public IEnumerator NonOverlappingOneShot_PreservesPauseAndReleasesOnDisable()
    {
        SetRange(0.1f, 1.5f);
        bool previousPause = AudioListener.pause;
        try
        {
            manager.PlayIfNotPlaying(SoundId.ObjectSlide);
            AudioSource source = Source("Pooled SFX Source 1");
            yield return new WaitForSecondsRealtime(0.1f);
            int sample = source.timeSamples;
            AudioListener.pause = true;
            yield return null;
            manager.PlayIfNotPlaying(SoundId.ObjectSlide);
            Assert.IsNull(root.transform.Find("Pooled SFX Source 2"), "A paused sound still owns its voice.");
            Assert.AreSame(clip, source.clip);
            AudioListener.pause = false;
            yield return new WaitForSecondsRealtime(0.1f);
            Assert.That(source.timeSamples, Is.GreaterThan(sample));

            manager.enabled = false;
            Assert.IsNull(source.clip);
            manager.enabled = true;
            manager.PlayIfNotPlaying(SoundId.ObjectSlide);
            Assert.AreEqual(1, PlayingClipCount());
            manager.Play(SoundId.ObjectSlide);
            Assert.AreEqual(2, PlayingClipCount(), "Ordinary one-shots keep their existing overlapping playback policy.");
        }
        finally
        {
            AudioListener.pause = previousPause;
        }
    }

    private int PlayingClipCount()
    {
        int count = 0;
        foreach (AudioSource source in root.GetComponentsInChildren<AudioSource>())
        {
            if (source.clip == clip && source.isPlaying)
            {
                count++;
            }
        }

        return count;
    }

    [UnityTest]
    public IEnumerator OneShot_SeeksAndStopsAtSelectedEndWithPitchApplied()
    {
        SetRange(0.5f, 1f);
        SetPitch(2f);
        manager.Play(SoundId.ObjectSlide);
        AudioSource source = Source("Pooled SFX Source 1");
        Assert.That(source.timeSamples, Is.EqualTo(12000).Within(512));
        Assert.AreSame(config.SfxGroup, source.outputAudioMixerGroup);
        Assert.That(source.volume, Is.EqualTo(0.4f).Within(0.001f));
        yield return new WaitForSecondsRealtime(0.4f);

        Assert.IsFalse(source.isPlaying);
        Assert.IsNull(source.clip);
        Assert.AreSame(source, Invoke("GetAvailablePooledSource"));
    }

    [UnityTest]
    public IEnumerator CustomLoop_RepeatsSelectedRangeAndLateDisposeDoesNotStopReuse()
    {
        SetRange(0.5f, 0.8f);
        IDisposable loop = manager.PlayLoop(SoundId.ObjectSlide);
        AudioSource source = Source("Pooled SFX Source 1");
        Assert.IsFalse(source.loop);
        yield return new WaitForSecondsRealtime(0.75f);
        Assert.IsTrue(source.isPlaying);
        Assert.That(source.timeSamples, Is.InRange(12000, 20400));
        loop.Dispose();
        manager.Play(SoundId.ObjectSlide);
        loop.Dispose();
        Assert.AreSame(clip, source.clip);
        Assert.IsTrue(source.isPlaying);
    }

    [UnityTest]
    public IEnumerator NativeListenerPause_PreservesPositionAndPoolReservation()
    {
        SetRange(0.5f, 1.5f);
        manager.Play(SoundId.ObjectSlide);
        AudioSource source = Source("Pooled SFX Source 1");
        bool originalPause = AudioListener.pause;
        try
        {
            AudioListener.pause = true;
            yield return new WaitForSecondsRealtime(0.08f);
            int pausedPosition = source.timeSamples;
            yield return new WaitForSecondsRealtime(0.15f);
            Assert.That(source.timeSamples, Is.EqualTo(pausedPosition).Within(512));
            Assert.AreNotSame(source, Invoke("GetAvailablePooledSource"));
            AudioListener.pause = false;
            yield return new WaitForSecondsRealtime(0.1f);
            Assert.Greater(source.timeSamples, pausedPosition);
        }
        finally
        {
            AudioListener.pause = originalPause;
        }
    }

    [UnityTest]
    public IEnumerator ClipFade_MultipliesGainAndDoesNotChangeMixerUserVolume()
    {
        SetRange(0.5f, 1.8f, 0.4f, 0.2f);
        manager.PlayAt(SoundId.ObjectSlide, new Vector3(2f, 3f, 4f));
        AudioSource source = Source("Pooled SFX Source 1");
        Assert.That(source.volume, Is.EqualTo(0f).Within(0.02f));
        yield return new WaitForSecondsRealtime(0.2f);
        Assert.That(source.volume, Is.InRange(0.08f, 0.32f));
        manager.SetVolume(AudioChannel.Master, 0.5f);
        float gain = source.volume;
        Assert.IsTrue(config.Mixer.GetFloat(AudioMixerConfig.MasterVolumeParameter, out float db));
        Assert.That(db, Is.EqualTo(-6.0206f).Within(0.001f));
        Assert.That(source.volume, Is.EqualTo(gain));
        Assert.AreEqual(new Vector3(2f, 3f, 4f), source.transform.position);
    }

    [UnityTest]
    public IEnumerator PersistentChannels_UseSelectedRangeAndStopWithoutLeakingPlayback()
    {
        SetRange(0.5f, 0.8f, 0.05f, 0.05f);
        manager.PlayBgm(SoundId.ObjectSlide, 0f);
        manager.PlayAmbience(SoundId.ObjectSlide, 0f);
        AudioSource bgm = Source("BGM Source");
        AudioSource ambience = Source("Ambience Source");
        Assert.AreSame(config.SceneMusicGroup, bgm.outputAudioMixerGroup);
        Assert.AreSame(config.AmbienceGroup, ambience.outputAudioMixerGroup);
        yield return new WaitForSecondsRealtime(0.75f);
        Assert.IsTrue(bgm.isPlaying);
        Assert.IsTrue(ambience.isPlaying);
        Assert.That(bgm.timeSamples, Is.InRange(12000, 20400));
        Assert.That(ambience.timeSamples, Is.InRange(12000, 20400));
        manager.StopBgm(0f);
        manager.StopAmbience(0f);
        yield return new WaitForSecondsRealtime(0.05f);
        Assert.IsNull(bgm.clip);
        Assert.IsNull(ambience.clip);
    }

    [Test]
    public void ManagerDisable_StopsAllOwnedPlaybackAndReleasesSource()
    {
        SetRange(0.5f, 1.5f);
        manager.Play(SoundId.ObjectSlide);
        IDisposable loop = manager.PlayLoop(SoundId.ObjectSlide);
        manager.PlayBgm(SoundId.ObjectSlide, 0f);
        manager.enabled = false;
        foreach (AudioSource source in root.GetComponentsInChildren<AudioSource>())
        {
            Assert.IsFalse(source.isPlaying);
            Assert.IsNull(source.clip);
        }
        loop.Dispose();
        Assert.AreSame(Source("Pooled SFX Source 1"), Invoke("GetAvailablePooledSource"));
    }

    [Test]
    public void RawClipAndMissingDefinitionLookup_KeepFullClipDefaults()
    {
        SetRange(0.5f, 1f);
        SoundPlaybackSettings fallback = manager.GetPlaybackSettings(SoundId.None, clip);
        Assert.AreEqual(0, fallback.StartSample);
        Assert.AreEqual(clip.samples, fallback.EndSample);
        manager.PlayClip(clip);
        Assert.That(Source("Pooled SFX Source 1").timeSamples, Is.LessThan(1024));
    }

    [TestCase(AudioChannel.Ui, false)]
    [TestCase(AudioChannel.Sfx, true)]
    public void LoopPausePolicy_KeepsUiActiveAndPausesWorldAudio(AudioChannel channel, bool expectedPaused)
    {
        SerializedObject settings = new SerializedObject(definition);
        settings.FindProperty("channel").intValue = (int)channel;
        settings.ApplyModifiedPropertiesWithoutUndo();
        IDisposable loop = manager.PlayLoop(SoundId.ObjectSlide);
        try
        {
            loop.GetType().GetMethod("UpdateSource").Invoke(loop, new object[] { true });
            AudioSource source = Source("Pooled SFX Source 1");
            Assert.AreEqual(!expectedPaused, source.isPlaying);
            Assert.AreEqual(channel == AudioChannel.Ui, source.ignoreListenerPause);
            Assert.AreSame(channel == AudioChannel.Ui ? config.UiGroup : config.SfxGroup, source.outputAudioMixerGroup);
        }
        finally
        {
            loop.Dispose();
        }
    }

    [Test]
    public void PoolReuse_ResetsUiListenerPauseExceptionForWorldAudio()
    {
        SerializedObject settings = new SerializedObject(definition);
        settings.FindProperty("channel").intValue = (int)AudioChannel.Ui;
        settings.ApplyModifiedPropertiesWithoutUndo();
        IDisposable loop = manager.PlayLoop(SoundId.ObjectSlide);
        AudioSource source = Source("Pooled SFX Source 1");
        Assert.IsTrue(source.ignoreListenerPause);
        loop.Dispose();
        settings.FindProperty("channel").intValue = (int)AudioChannel.Sfx;
        settings.ApplyModifiedPropertiesWithoutUndo();
        manager.Play(SoundId.ObjectSlide);
        Assert.IsFalse(source.ignoreListenerPause);
        Assert.AreSame(config.SfxGroup, source.outputAudioMixerGroup);
    }

    private void SetRange(float start, float end, float fadeIn = 0f, float fadeOut = 0f)
    {
        SerializedObject serialized = new SerializedObject(definition);
        SerializedProperty ranges = serialized.FindProperty("clipSettings");
        ranges.arraySize = 1;
        SerializedProperty range = ranges.GetArrayElementAtIndex(0);
        range.FindPropertyRelative("clip").objectReferenceValue = clip;
        range.FindPropertyRelative("startSeconds").floatValue = start;
        range.FindPropertyRelative("endSeconds").floatValue = end;
        range.FindPropertyRelative("fadeInSeconds").floatValue = fadeIn;
        range.FindPropertyRelative("fadeOutSeconds").floatValue = fadeOut;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private void SetPitch(float pitch)
    {
        SerializedObject serialized = new SerializedObject(definition);
        serialized.FindProperty("pitchRange").vector2Value = new Vector2(pitch, pitch);
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private AudioSource Source(string name)
    {
        return root.transform.Find(name).GetComponent<AudioSource>();
    }

    private object Invoke(string method)
    {
        return typeof(AudioManager).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(manager, null);
    }
}
