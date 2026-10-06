using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

public sealed class AudioManagerMixerTests
{
    private static readonly string[] UserVolumeParameters =
    {
        AudioMixerConfig.MasterVolumeParameter,
        AudioMixerConfig.BgmVolumeParameter,
        AudioMixerConfig.SfxVolumeParameter,
        AudioMixerConfig.UiVolumeParameter,
        AudioMixerConfig.AmbienceVolumeParameter,
        AudioMixerConfig.VoiceVolumeParameter
    };

    private readonly Dictionary<string, float> originalVolumes = new Dictionary<string, float>();
    private GameObject root;
    private AudioManager manager;
    private AudioMixerConfig config;

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        // The native mixer accepts parameter changes only while audio is running.
        if (!Application.isPlaying)
        {
            yield return new EnterPlayMode();
        }

        config = Resources.Load<AudioMixerConfig>(AudioMixerConfig.DefaultResourcePath);
        Assert.IsNotNull(config);
        Assert.IsNotNull(config.Mixer);
        originalVolumes.Clear();
        for (int i = 0; i < UserVolumeParameters.Length; i++)
        {
            string parameter = UserVolumeParameters[i];
            Assert.IsTrue(config.Mixer.GetFloat(parameter, out float originalVolume), parameter);
            originalVolumes.Add(parameter, originalVolume);
            Assert.IsTrue(config.Mixer.SetFloat(parameter, 0f), parameter);
        }

        root = new GameObject("AudioManagerMixerTests");
        Assert.IsTrue(config.Mixer.GetFloat(AudioMixerConfig.SceneMusicGainParameter, out float originalSceneMusicGain));
        originalVolumes.Add(AudioMixerConfig.SceneMusicGainParameter, originalSceneMusicGain);
        Assert.IsTrue(config.Mixer.SetFloat(AudioMixerConfig.SceneMusicGainParameter, 0f));
        root.SetActive(false);
        manager = root.AddComponent<AudioManager>();
        SerializedObject settings = new SerializedObject(manager);
        settings.FindProperty("resourcesDefinitionPath").stringValue = string.Empty;
        settings.FindProperty("initialPooledSources").intValue = 1;
        settings.ApplyModifiedPropertiesWithoutUndo();
        Invoke(manager, "Awake");
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        if (root != null)
        {
            Object.DestroyImmediate(root);
        }

        if (config != null && config.Mixer != null)
        {
            foreach (KeyValuePair<string, float> entry in originalVolumes)
            {
                config.Mixer.SetFloat(entry.Key, entry.Value);
            }
        }

        if (Application.isPlaying)
        {
            yield return new ExitPlayMode();
        }
    }

    [Test]
    public void VolumesReceivedBeforeStart_AreAppliedWhenStartRuns()
    {
        manager.SetVolume(AudioChannel.Master, 0.25f);
        manager.SetVolume(AudioChannel.Sfx, 0.5f);

        Assert.That(manager.MasterVolume, Is.EqualTo(0.25f));
        Assert.That(manager.SfxVolume, Is.EqualTo(0.5f));
        AssertMixerVolume(AudioMixerConfig.MasterVolumeParameter, 0f);
        AssertMixerVolume(AudioMixerConfig.SfxVolumeParameter, 0f);

        Invoke(manager, "Start");

        AssertMixerVolume(AudioMixerConfig.MasterVolumeParameter, -12.0412f);
        AssertMixerVolume(AudioMixerConfig.SfxVolumeParameter, -6.0206f);
    }

    [TestCase(AudioChannel.Master, AudioMixerConfig.MasterVolumeParameter)]
    [TestCase(AudioChannel.Bgm, AudioMixerConfig.BgmVolumeParameter)]
    [TestCase(AudioChannel.Sfx, AudioMixerConfig.SfxVolumeParameter)]
    [TestCase(AudioChannel.Ui, AudioMixerConfig.UiVolumeParameter)]
    [TestCase(AudioChannel.Ambience, AudioMixerConfig.AmbienceVolumeParameter)]
    [TestCase(AudioChannel.Voice, AudioMixerConfig.VoiceVolumeParameter)]
    public void HalfVolume_ControlsOnlyTheRequestedMixerParameter(AudioChannel channel, string parameter)
    {
        Invoke(manager, "Start");

        manager.SetVolume(channel, 0.5f);

        for (int i = 0; i < UserVolumeParameters.Length; i++)
        {
            string currentParameter = UserVolumeParameters[i];
            AssertMixerVolume(currentParameter, currentParameter == parameter ? -6.0206f : 0f);
        }
    }

    [TestCase(-1f, 0f, -80f)]
    [TestCase(0f, 0f, -80f)]
    [TestCase(0.000001f, 0.000001f, -80f)]
    [TestCase(1f, 1f, 0f)]
    [TestCase(2f, 1f, 0f)]
    public void VolumeBounds_ClampUserValuesAndKeepFiniteMixerAttenuation(float input, float expectedVolume, float expectedDb)
    {
        Invoke(manager, "Start");

        manager.SetVolume(AudioChannel.Master, input);

        Assert.That(manager.MasterVolume, Is.EqualTo(expectedVolume));
        AssertMixerVolume(AudioMixerConfig.MasterVolumeParameter, expectedDb);
    }

    [Test]
    public void UserVolumeChanges_PreserveTheSourceGainAndOutputGroup()
    {
        Invoke(manager, "Start");
        AudioSource source = GetAvailablePooledSource();
        SetSourceGain(source, AudioChannel.Ui, 0.37f);

        manager.SetVolume(AudioChannel.Master, 0.1f);
        manager.SetVolume(AudioChannel.Sfx, 0.5f);
        manager.SetVolume(AudioChannel.Ui, 0.25f);

        Assert.That(source.volume, Is.EqualTo(0.37f).Within(0.0001f));
        Assert.AreSame(config.UiGroup, source.outputAudioMixerGroup);
        AssertMixerVolume(AudioMixerConfig.MasterVolumeParameter, -20f);
        AssertMixerVolume(AudioMixerConfig.SfxVolumeParameter, -6.0206f);
        AssertMixerVolume(AudioMixerConfig.UiVolumeParameter, -12.0412f);
    }

    [Test]
    public void ReusedPoolSource_ChangesOutputForEachChannel()
    {
        AudioSource ui = GetAvailablePooledSource();
        SetSourceGain(ui, AudioChannel.Ui, 0.8f);
        Assert.AreSame(config.UiGroup, ui.outputAudioMixerGroup);

        AudioSource sfx = GetAvailablePooledSource();
        SetSourceGain(sfx, AudioChannel.Sfx, 0.6f);
        Assert.AreSame(ui, sfx);
        Assert.AreSame(config.SfxGroup, sfx.outputAudioMixerGroup);

        AudioSource voice = GetAvailablePooledSource();
        SetSourceGain(voice, AudioChannel.Voice, 0.4f);
        Assert.AreSame(ui, voice);
        Assert.AreSame(config.VoiceGroup, voice.outputAudioMixerGroup);
        Assert.That(voice.volume, Is.EqualTo(0.4f).Within(0.0001f));
    }

    [Test]
    public void ResourceConfig_RoutesDefaultSourcesToTheirGroups()
    {
        Assert.AreSame(config.SceneMusicGroup, GetChildSource("BGM Source").outputAudioMixerGroup);
        Assert.AreSame(config.AmbienceGroup, GetChildSource("Ambience Source").outputAudioMixerGroup);
        Assert.AreSame(config.UiGroup, GetChildSource("UI Source").outputAudioMixerGroup);
        Assert.AreSame(config.SfxGroup, GetChildSource("SFX Source").outputAudioMixerGroup);
    }

    [Test]
    public void DuckReceivedBeforeStart_IsAppliedWhenStartRuns()
    {
        root.SetActive(true);
        System.IDisposable duck = manager.DuckSceneMusic(-12f, 0f);
        Assert.IsNotNull(duck);
        AssertMixerVolume(AudioMixerConfig.SceneMusicGainParameter, 0f);

        Invoke(manager, "Start");
        AssertMixerVolume(AudioMixerConfig.SceneMusicGainParameter, -12f);
        duck.Dispose();
        AssertMixerVolume(AudioMixerConfig.SceneMusicGainParameter, 0f);
    }

    [Test]
    public void OverlappingDucks_KeepTheStrongestRequestUntilItIsReleased()
    {
        root.SetActive(true);
        Invoke(manager, "Start");
        System.IDisposable first = manager.DuckSceneMusic(-12f, 0f);
        System.IDisposable second = manager.DuckSceneMusic(-20f, 0f);
        AssertMixerVolume(AudioMixerConfig.SceneMusicGainParameter, -20f);

        second.Dispose();
        AssertMixerVolume(AudioMixerConfig.SceneMusicGainParameter, -12f);
        second.Dispose();
        AssertMixerVolume(AudioMixerConfig.SceneMusicGainParameter, -12f);
        first.Dispose();
        AssertMixerVolume(AudioMixerConfig.SceneMusicGainParameter, 0f);
    }

    [Test]
    public void DuckRelease_RestoresTheOriginalSceneMusicGain()
    {
        root.SetActive(true);
        Invoke(manager, "Start");
        Assert.IsTrue(config.Mixer.SetFloat(AudioMixerConfig.SceneMusicGainParameter, -3f));
        System.IDisposable duck = manager.DuckSceneMusic(-12f, 0f);
        AssertMixerVolume(AudioMixerConfig.SceneMusicGainParameter, -15f);

        duck.Dispose();
        AssertMixerVolume(AudioMixerConfig.SceneMusicGainParameter, -3f);
    }

    [Test]
    public void UserVolumeChanges_DoNotOverwriteSceneMusicDuckOrItsRelease()
    {
        root.SetActive(true);
        Invoke(manager, "Start");
        System.IDisposable duck = manager.DuckSceneMusic(-12f, 0f);
        manager.SetVolume(AudioChannel.Master, 0.5f);
        manager.SetVolume(AudioChannel.Bgm, 0.25f);
        AssertMixerVolume(AudioMixerConfig.SceneMusicGainParameter, -12f);

        duck.Dispose();
        AssertMixerVolume(AudioMixerConfig.SceneMusicGainParameter, 0f);
        AssertMixerVolume(AudioMixerConfig.MasterVolumeParameter, -6.0206f);
        AssertMixerVolume(AudioMixerConfig.BgmVolumeParameter, -12.0412f);
    }

    [Test]
    public void DisablingManager_RestoresSceneMusicAndInvalidatesOutstandingDucks()
    {
        root.SetActive(true);
        Invoke(manager, "Start");
        System.IDisposable duck = manager.DuckSceneMusic(-12f, 0f);
        manager.enabled = false;
        AssertMixerVolume(AudioMixerConfig.SceneMusicGainParameter, 0f);

        duck.Dispose();
        AssertMixerVolume(AudioMixerConfig.SceneMusicGainParameter, 0f);
        Assert.IsNull(manager.DuckSceneMusic(-12f, 0f));
    }

    [TestCase(-100f, -80f)]
    [TestCase(5f, 0f)]
    public void DuckBounds_ClampAttenuation(float input, float expectedDb)
    {
        root.SetActive(true);
        Invoke(manager, "Start");
        System.IDisposable duck = manager.DuckSceneMusic(input, 0f);
        AssertMixerVolume(AudioMixerConfig.SceneMusicGainParameter, expectedDb);
        duck.Dispose();
        AssertMixerVolume(AudioMixerConfig.SceneMusicGainParameter, 0f);
    }

    private void AssertMixerVolume(string parameter, float expected)
    {
        Assert.IsTrue(config.Mixer.GetFloat(parameter, out float actual), parameter);
        Assert.That(actual, Is.EqualTo(expected).Within(0.001f), parameter);
    }

    [Test]
    public void PausedLoopSource_IsReservedUntilItsHandleIsReleased()
    {
        PrepareLoopDefinition();
        System.IDisposable loop = manager.PlayLoop(SoundId.ObjectSlide);
        Assert.IsNotNull(loop);
        AudioSource source = GetChildSource("Pooled SFX Source 1");
        Assert.IsTrue(source.loop);
        Assert.AreSame(config.SfxGroup, source.outputAudioMixerGroup);
        source.Pause();
        Assert.AreNotSame(source, GetAvailablePooledSource());

        loop.Dispose();
        Assert.IsFalse(source.loop);
        Assert.IsNull(source.clip);
        Assert.AreSame(source, GetAvailablePooledSource());
        manager.Play(SoundId.ObjectSlide);
        AudioClip oneShot = source.clip;
        loop.Dispose();
        Assert.AreSame(oneShot, source.clip);
    }

    [Test]
    public void LoopTargetRemoval_StopsAudioAndReleasesPoolSource()
    {
        PrepareLoopDefinition();
        GameObject target = new GameObject("Loop Target");
        target.transform.SetParent(root.transform);
        System.IDisposable loop = manager.PlayLoop(SoundId.ObjectSlide, target.transform);
        AudioSource source = GetChildSource("Pooled SFX Source 1");
        Object.DestroyImmediate(target);
        Invoke(manager, "LateUpdate");
        Assert.IsNull(source.clip);
        Assert.IsFalse(source.loop);
        loop.Dispose();
    }

    [Test]
    public void DisablingManager_StopsOwnedLoopPlayback()
    {
        PrepareLoopDefinition();
        System.IDisposable loop = manager.PlayLoop(SoundId.ObjectSlide);
        AudioSource source = GetChildSource("Pooled SFX Source 1");
        manager.enabled = false;
        Assert.IsNull(source.clip);
        Assert.IsFalse(source.loop);
        loop.Dispose();
        Assert.IsNull(manager.PlayLoop(SoundId.ObjectSlide));
    }

    [Test]
    public void LoopWithoutAnAssignedClip_DoesNotReserveASource()
    {
        PrepareLoopDefinition();
        SoundDefinition emptyDefinition = Resources.Load<SoundDefinition>("Audio/Sound_Chapter01Ambience");
        Assert.IsNotNull(emptyDefinition);
        Assert.IsNull(emptyDefinition.GetClip());
        typeof(AudioManager).GetField("soundDefinitions", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(manager, new List<SoundDefinition> { emptyDefinition });
        manager.RebuildDefinitions();
        Assert.IsNull(manager.PlayLoop(SoundId.Chapter01Ambience));
        Assert.IsNull(manager.PlayLoop(SoundId.None));
        Assert.AreSame(GetChildSource("Pooled SFX Source 1"), GetAvailablePooledSource());
    }

    [Test]
    public void RoutedExternalSource_PreservesClipPitchAndSpatialSettings()
    {
        PrepareLoopDefinition();
        AudioSource source = root.AddComponent<AudioSource>();
        AudioClip clip = Resources.Load<SoundDefinition>("Audio/Sound_ObjectSlide").GetClip();
        source.clip = clip;
        source.pitch = 1.17f;
        source.spatialBlend = 0.6f;
        Assert.IsTrue(manager.RouteSource(source, AudioChannel.Sfx, 0.37f));
        Assert.AreSame(config.SfxGroup, source.outputAudioMixerGroup);
        Assert.AreSame(clip, source.clip);
        Assert.That(source.pitch, Is.EqualTo(1.17f).Within(0.0001f));
        Assert.That(source.spatialBlend, Is.EqualTo(0.6f).Within(0.0001f));
        manager.SetVolume(AudioChannel.Sfx, 0f);
        Assert.That(source.volume, Is.EqualTo(0.37f).Within(0.0001f));
    }

    private void PrepareLoopDefinition()
    {
        root.SetActive(true);
        Invoke(manager, "Start");
        SoundDefinition definition = Resources.Load<SoundDefinition>("Audio/Sound_ObjectSlide");
        Assert.IsNotNull(definition);
        typeof(AudioManager).GetField("soundDefinitions", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(manager, new List<SoundDefinition> { definition });
        manager.RebuildDefinitions();
    }

    private AudioSource GetChildSource(string name)
    {
        Transform sourceTransform = root.transform.Find(name);
        Assert.IsNotNull(sourceTransform, name);
        return sourceTransform.GetComponent<AudioSource>();
    }

    private AudioSource GetAvailablePooledSource()
    {
        return (AudioSource)Invoke(manager, "GetAvailablePooledSource");
    }

    private void SetSourceGain(AudioSource source, AudioChannel channel, float gain)
    {
        // Prepare a playing source's gain without starting audio in EditMode.
        Invoke(manager, "SetSourceVolume", source, channel, gain);
    }

    private static object Invoke(object instance, string method, params object[] args)
    {
        MethodInfo target = instance.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(target, method);
        return target.Invoke(instance, args);
    }
}
