using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

[Category("CH1")]
public sealed class PuzzleVignetteStateTests
{
    private const string CurtainId = "attic_curtains";
    private ChapterOneFlowTestFixture fixture;
    private GameObject root;
    private Volume volume;
    private VolumeProfile sharedProfile;
    private PuzzleVignetteState observer;

    [SetUp]
    public void SetUp()
    {
        fixture = new ChapterOneFlowTestFixture();
        fixture.SeedPuzzleState(CurtainId, PuzzleState.Available);
        root = new GameObject("PuzzleVignetteStateTests");
        volume = root.AddComponent<Volume>();
        sharedProfile = ScriptableObject.CreateInstance<VolumeProfile>();
        Vignette vignette = sharedProfile.Add<Vignette>(true);
        vignette.intensity.value = 0.74f;
        Bloom bloom = sharedProfile.Add<Bloom>(true);
        bloom.intensity.value = 2f;
        volume.sharedProfile = sharedProfile;
        CreateObserver();
    }

    [TearDown]
    public void TearDown()
    {
        try
        {
            DestroyObserver();
            if (root != null)
            {
                Object.DestroyImmediate(root);
            }

            if (sharedProfile != null)
            {
                foreach (VolumeComponent component in sharedProfile.components)
                {
                    Object.DestroyImmediate(component);
                }

                Object.DestroyImmediate(sharedProfile);
            }
        }
        finally
        {
            fixture?.Dispose();
        }
    }

    [Test]
    public void CurtainCompletionAndReset_UpdateIntensityImmediately()
    {
        AssertIntensity(0.74f);
        PuzzleController curtain = fixture.Puzzle(CurtainId);

        Assert.That(curtain.CompletePuzzle(), Is.True);

        Assert.That(curtain.State, Is.EqualTo(PuzzleState.Completed));
        AssertIntensity(0f);

        curtain.ResetProgressToAvailable();

        AssertIntensity(0.74f);
    }

    [TestCase(PuzzleState.Completed)]
    [TestCase(PuzzleState.Rewarded)]
    public void ExistingCompletion_RestoresIntensityWithoutAnotherCompletionEvent(PuzzleState state)
    {
        DestroyObserver();
        fixture.SeedPuzzleState(CurtainId, state);

        CreateObserver();

        AssertIntensity(0f);
    }

    [Test]
    public void ReenabledObserver_CatchesCompletionWhileItWasDisabled()
    {
        Invoke(observer, "OnDisable");
        fixture.Puzzle(CurtainId).CompletePuzzle();
        AssertIntensity(0.74f);

        Invoke(observer, "OnEnable");

        AssertIntensity(0f);
    }

    [Test]
    public void AnotherPuzzleCompletion_DoesNotChangeCurtainIntensity()
    {
        fixture.Puzzle("attic_repair").CompletePuzzle();

        AssertIntensity(0.74f);
    }

    [Test]
    public void Completion_PreservesSharedProfileAndOtherOverrides()
    {
        fixture.Puzzle(CurtainId).CompletePuzzle();

        Assert.That(volume.profile, Is.Not.SameAs(sharedProfile));
        Assert.That(sharedProfile.TryGet(out Vignette sharedVignette), Is.True);
        Assert.That(sharedVignette.intensity.value, Is.EqualTo(0.74f).Within(0.0001f));
        Assert.That(volume.profile.TryGet(out Bloom runtimeBloom), Is.True);
        Assert.That(runtimeBloom.intensity.value, Is.EqualTo(2f));
        Assert.That(runtimeBloom.intensity.overrideState, Is.True);
        Assert.That(sharedProfile.TryGet(out Bloom sharedBloom), Is.True);
        Assert.That(sharedBloom.intensity.value, Is.EqualTo(2f));
    }

    [Test]
    public void DestroyedObserver_ReleasesItsRuntimeProfileAndComponents()
    {
        VolumeProfile runtimeProfile = volume.profile;
        VolumeComponent[] components = runtimeProfile.components.ToArray();

        DestroyObserver();

        Assert.That(volume.HasInstantiatedProfile(), Is.False);
        Assert.That(runtimeProfile == null, Is.True);
        foreach (VolumeComponent component in components)
        {
            Assert.That(component == null, Is.True);
        }

        Assert.That(sharedProfile != null, Is.True);
    }

    private void CreateObserver()
    {
        observer = root.AddComponent<PuzzleVignetteState>();
        SerializedObject settings = new SerializedObject(observer);
        settings.FindProperty("puzzleController").objectReferenceValue = fixture.Puzzle(CurtainId);
        settings.FindProperty("targetVolume").objectReferenceValue = volume;
        settings.FindProperty("beforeIntensity").floatValue = 0.74f;
        settings.FindProperty("afterIntensity").floatValue = 0f;
        settings.ApplyModifiedPropertiesWithoutUndo();
        Invoke(observer, "OnDisable");
        Invoke(observer, "OnEnable");
        Invoke(observer, "Start");
    }

    private void DestroyObserver()
    {
        if (observer != null)
        {
            Invoke(observer, "OnDisable");
            // Edit Mode does not run destruction callbacks for runtime-only behaviours.
            Invoke(observer, "OnDestroy");
            Object.DestroyImmediate(observer);
            observer = null;
        }
    }

    private void AssertIntensity(float expected)
    {
        Assert.That(volume.profile.TryGet(out Vignette vignette), Is.True);
        Assert.That(vignette.active, Is.True);
        Assert.That(vignette.intensity.overrideState, Is.True);
        Assert.That(vignette.intensity.value, Is.EqualTo(expected).Within(0.0001f));
    }

    private static void Invoke(object target, string method)
    {
        target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, null);
    }
}
