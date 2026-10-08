using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public sealed class SoundPlaybackSettingsTests
{
    private AudioClip clip;

    [SetUp]
    public void SetUp()
    {
        clip = AudioClip.Create("SoundPlaybackSettingsTests", 48000, 2, 24000, false);
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(clip);
    }

    [Test]
    public void UnconfiguredClip_PreservesFullRangeWithoutFades()
    {
        SoundPlaybackSettings playback = SoundPlaybackSettings.Resolve(clip, null);

        Assert.AreSame(clip, playback.Clip);
        Assert.AreEqual(0, playback.StartSample);
        Assert.AreEqual(clip.samples, playback.EndSample);
        Assert.That(playback.DurationSeconds, Is.EqualTo(2f));
        Assert.IsFalse(playback.HasCustomRange);
        Assert.That(playback.GetGain(1f), Is.EqualTo(1f));
    }

    [Test]
    public void ZeroEnd_UsesClipEndAndStereoFramesAreNotMultipliedByChannels()
    {
        SoundPlaybackSettings playback = SoundPlaybackSettings.Resolve(clip, Settings(0.25f, 0f));

        Assert.AreEqual(6000, playback.StartSample);
        Assert.AreEqual(48000, playback.EndSample);
        Assert.That(playback.EndSeconds, Is.EqualTo(2f));
        Assert.That(playback.DurationSeconds, Is.EqualTo(1.75f));
    }

    [TestCase(-3f, 9f, 0, 48000)]
    [TestCase(9f, 1f, 47999, 48000)]
    [TestCase(1f, 0.5f, 24000, 24001)]
    public void InvalidBounds_StayWithinClipAndRetainAtLeastOneSample(float start, float end, int expectedStart, int expectedEnd)
    {
        SoundPlaybackSettings playback = SoundPlaybackSettings.Resolve(clip, Settings(start, end));

        Assert.AreEqual(expectedStart, playback.StartSample);
        Assert.AreEqual(expectedEnd, playback.EndSample);
        Assert.Greater(playback.DurationSeconds, 0f);
    }

    [Test]
    public void NonFiniteAuthoredValues_UseSafeDefaults()
    {
        SoundPlaybackSettings playback = SoundPlaybackSettings.Resolve(clip,
            Settings(float.NaN, float.PositiveInfinity, float.NegativeInfinity, float.NaN));

        Assert.AreEqual(0, playback.StartSample);
        Assert.AreEqual(clip.samples, playback.EndSample);
        Assert.AreEqual(0f, playback.FadeInSeconds);
        Assert.AreEqual(0f, playback.FadeOutSeconds);
        Assert.AreEqual(0f, playback.GetGain(float.NaN));
        Assert.AreEqual(0f, playback.GetGain(float.PositiveInfinity));
    }

    [Test]
    public void FadeEnvelope_UsesOriginalClipTimeAndMutesOutsideRange()
    {
        SoundPlaybackSettings playback = SoundPlaybackSettings.Resolve(clip, Settings(0.5f, 1.5f, 0.2f, 0.2f));

        Assert.AreEqual(0f, playback.GetGain(0.4f));
        Assert.AreEqual(0f, playback.GetGain(0.5f));
        Assert.That(playback.GetGain(0.6f), Is.EqualTo(0.5f).Within(0.0001f));
        Assert.AreEqual(1f, playback.GetGain(1f));
        Assert.That(playback.GetGain(1.4f), Is.EqualTo(0.5f).Within(0.0001f));
        Assert.AreEqual(0f, playback.GetGain(1.5f));
    }

    [Test]
    public void LongFades_ClampToRangeAndMultiplyWhereTheyOverlap()
    {
        SoundPlaybackSettings playback = SoundPlaybackSettings.Resolve(clip, Settings(0.5f, 1.5f, 9f, 9f));

        Assert.AreEqual(1f, playback.FadeInSeconds);
        Assert.AreEqual(1f, playback.FadeOutSeconds);
        Assert.That(playback.GetGain(1f), Is.EqualTo(0.25f));
    }

    [Test]
    public void ClipVariants_ResolveTheirOwnRangesAndKeepUnconfiguredVariantsFull()
    {
        SoundDefinition definition = ScriptableObject.CreateInstance<SoundDefinition>();
        AudioClip variant = AudioClip.Create("ShortVariant", 12000, 1, 24000, false);
        try
        {
            SerializedObject serialized = new SerializedObject(definition);
            SerializedProperty settings = serialized.FindProperty("clipSettings");
            settings.arraySize = 2;
            SetSerializedSettings(settings.GetArrayElementAtIndex(0), clip, 0.5f, 1.5f);
            SetSerializedSettings(settings.GetArrayElementAtIndex(1), variant, 0.1f, 0.3f);
            serialized.ApplyModifiedPropertiesWithoutUndo();

            Assert.That(definition.GetPlaybackSettings(clip).DurationSeconds, Is.EqualTo(1f));
            Assert.That(definition.GetPlaybackSettings(variant).DurationSeconds, Is.EqualTo(0.2f).Within(0.0001f));

            settings.arraySize = 1;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            Assert.AreEqual(0, definition.GetPlaybackSettings(variant).StartSample);
            Assert.AreEqual(variant.samples, definition.GetPlaybackSettings(variant).EndSample);
        }
        finally
        {
            Object.DestroyImmediate(variant);
            Object.DestroyImmediate(definition);
        }
    }

    [Test]
    public void MissingClip_ResolvesSilentEmptySettings()
    {
        SoundPlaybackSettings playback = SoundPlaybackSettings.Resolve(null, Settings(0f, 1f));

        Assert.IsNull(playback.Clip);
        Assert.AreEqual(0f, playback.DurationSeconds);
        Assert.AreEqual(0f, playback.GetGain(0f));
    }

    private SoundClipSettings Settings(float start, float end, float fadeIn = 0f, float fadeOut = 0f)
    {
        SoundClipSettings settings = new SoundClipSettings();
        SetField(settings, "clip", clip);
        SetField(settings, "startSeconds", start);
        SetField(settings, "endSeconds", end);
        SetField(settings, "fadeInSeconds", fadeIn);
        SetField(settings, "fadeOutSeconds", fadeOut);
        return settings;
    }

    private static void SetSerializedSettings(SerializedProperty settings, AudioClip audioClip, float start, float end)
    {
        settings.FindPropertyRelative("clip").objectReferenceValue = audioClip;
        settings.FindPropertyRelative("startSeconds").floatValue = start;
        settings.FindPropertyRelative("endSeconds").floatValue = end;
        settings.FindPropertyRelative("fadeInSeconds").floatValue = 0f;
        settings.FindPropertyRelative("fadeOutSeconds").floatValue = 0f;
    }

    private static void SetField(object target, string name, object value)
    {
        typeof(SoundClipSettings).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    }
}
