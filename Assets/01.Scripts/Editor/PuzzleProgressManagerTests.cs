using NUnit.Framework;
using UnityEngine;

public sealed class PuzzleProgressManagerTests
{
    private GameObject testObject;
    private PuzzleProgressManager progressManager;

    [SetUp]
    public void SetUp()
    {
        testObject = new GameObject("PuzzleProgressManagerTests");
        progressManager = testObject.AddComponent<PuzzleProgressManager>();
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(testObject);
    }

    [Test]
    public void CutProgress_SavesCompletedTarget()
    {
        progressManager.SaveCutProgress("repair", "Cardigan");

        Assert.IsTrue(progressManager.IsCutCompleted("repair", "Cardigan"));
        Assert.IsFalse(progressManager.IsCutCompleted("repair", "Pants"));
    }

    [Test]
    public void ClearCutProgress_PreservesPlacementProgress()
    {
        progressManager.SavePlacement("repair", "Cardigan", "Cardigan");
        progressManager.SaveCutProgress("repair", "Cardigan");

        progressManager.ClearCutProgress("repair");

        Assert.IsFalse(progressManager.IsCutCompleted("repair", "Cardigan"));
        Assert.IsTrue(progressManager.TryGetPlacement("repair", "Cardigan", out string slotId));
        Assert.AreEqual("Cardigan", slotId);
    }

    [Test]
    public void SewProgress_AlsoRecordsTheRequiredCut()
    {
        progressManager.SaveSewProgress("repair", "Cardigan");

        Assert.IsTrue(progressManager.IsSewCompleted("repair", "Cardigan"));
        Assert.IsTrue(progressManager.IsCutCompleted("repair", "Cardigan"));
        Assert.IsFalse(progressManager.IsSewCompleted("repair", "Pants"));
    }

    [Test]
    public void ClearSewProgress_PreservesCutsAndPlacements()
    {
        progressManager.SavePlacement("repair", "fabric", "Cardigan");
        progressManager.SaveSewProgress("repair", "Cardigan");

        progressManager.ClearSewProgress("repair");

        Assert.IsFalse(progressManager.IsSewCompleted("repair", "Cardigan"));
        Assert.IsTrue(progressManager.IsCutCompleted("repair", "Cardigan"));
        Assert.IsTrue(progressManager.TryGetPlacement("repair", "fabric", out _));
    }

    [Test]
    public void ClearCutProgress_AlsoClearsDependentSewing()
    {
        progressManager.SaveSewProgress("repair", "Cardigan");

        progressManager.ClearCutProgress("repair");

        Assert.IsFalse(progressManager.IsCutCompleted("repair", "Cardigan"));
        Assert.IsFalse(progressManager.IsSewCompleted("repair", "Cardigan"));
    }
}
