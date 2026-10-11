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

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        if (!Application.isPlaying)
        {
            yield return new EnterPlayMode();
        }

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
        if (Application.isPlaying)
        {
            yield return new ExitPlayMode();
        }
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
