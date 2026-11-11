using System;
using NUnit.Framework;
using UnityEngine;

public sealed class MirrorWipeMaskTests
{
    [Test]
    public void StationaryStrokeErasesCircleAndRepeatingItDoesNotChangeProgress()
    {
        MirrorWipeMask mask = CreateOpaqueMask(11, 11);
        Vector2 center = new Vector2(0.5f, 0.5f);
        Vector2 radius = new Vector2(0.2f, 0.2f);

        Assert.That(mask.EraseStroke(center, center, radius), Is.True);
        Assert.That(mask.GetPixel(5, 5).a, Is.Zero);
        Assert.That(mask.GetPixel(7, 5).a, Is.Zero);
        Assert.That(mask.GetPixel(7, 7).a, Is.EqualTo(255));
        float fraction = mask.CleanedFraction;
        Assert.That(mask.EraseStroke(center, center, radius), Is.False);
        Assert.That(mask.CleanedFraction, Is.EqualTo(fraction));
    }

    [Test]
    public void LongStrokeErasesContinuousCapsuleBetweenSamples()
    {
        MirrorWipeMask mask = CreateOpaqueMask(21, 11);
        Assert.That(mask.EraseStroke(new Vector2(0.15f, 0.5f), new Vector2(0.85f, 0.5f),
            new Vector2(0.08f, 0.12f)), Is.True);

        for (int x = 3; x <= 17; x++)
        {
            Assert.That(mask.GetPixel(x, 5).a, Is.Zero, $"Gap at x={x}");
        }
        Assert.That(mask.GetPixel(10, 8).a, Is.EqualTo(255));
    }

    [Test]
    public void ProgressUsesOriginalVisibleAlphaAndExcludesTransparentMargins()
    {
        Color32[] pixels =
        {
            new Color32(1, 2, 3, 255), new Color32(4, 5, 6, 128),
            new Color32(7, 8, 9, 12), new Color32(10, 11, 12, 0)
        };
        MirrorWipeMask mask = new MirrorWipeMask(4, 1, pixels);
        Assert.That(mask.EraseStroke(new Vector2(0.125f, 0.5f), new Vector2(0.125f, 0.5f),
            new Vector2(0.1f, 0.4f)), Is.True);
        Assert.That(mask.CleanedFraction, Is.EqualTo(255f / 383f).Within(0.00001f));
        Assert.That(mask.EraseStroke(new Vector2(0.625f, 0.5f), new Vector2(0.625f, 0.5f),
            new Vector2(0.1f, 0.4f)), Is.True);
        Assert.That(mask.CleanedFraction, Is.EqualTo(255f / 383f).Within(0.00001f));
        Assert.That(new MirrorWipeMask(1, 1, new[] { new Color32(0, 0, 0, 12) }).CleanedFraction, Is.EqualTo(1f));
    }

    [Test]
    public void StrokeClipsOutsideImageAndCompletelyOutsideIsNoOp()
    {
        MirrorWipeMask mask = CreateOpaqueMask(10, 10);
        Assert.That(mask.EraseStroke(new Vector2(-0.5f, 0.5f), new Vector2(0.2f, 0.5f),
            new Vector2(0.1f, 0.1f)), Is.True);
        Assert.That(mask.GetPixel(0, 4).a, Is.Zero);
        Assert.That(mask.GetPixel(9, 4).a, Is.EqualTo(255));
        float fraction = mask.CleanedFraction;
        Assert.That(mask.EraseStroke(new Vector2(-2f, -2f), new Vector2(-1f, -1f),
            new Vector2(0.1f, 0.1f)), Is.False);
        Assert.That(mask.CleanedFraction, Is.EqualTo(fraction));
    }

    [Test]
    public void UnequalRadiiUseEllipticalDistance()
    {
        MirrorWipeMask mask = CreateOpaqueMask(11, 11);
        Vector2 center = new Vector2(0.5f, 0.5f);
        mask.EraseStroke(center, center, new Vector2(0.3f, 0.1f));
        Assert.That(mask.GetPixel(8, 5).a, Is.Zero);
        Assert.That(mask.GetPixel(5, 7).a, Is.EqualTo(255));
    }

    [Test]
    public void ErasingClonedPixelsPreservesOriginalArrayAndRgb()
    {
        Color32[] original = { new Color32(21, 42, 63, 255) };
        MirrorWipeMask mask = new MirrorWipeMask(1, 1, original);
        original[0] = new Color32(9, 9, 9, 0);
        Assert.That(mask.EraseStroke(Vector2.one * 0.5f, Vector2.one * 0.5f, Vector2.one), Is.True);
        Color32 erased = mask.GetPixel(0, 0);
        Assert.That(erased.r, Is.EqualTo(21));
        Assert.That(erased.g, Is.EqualTo(42));
        Assert.That(erased.b, Is.EqualTo(63));
        Assert.That(erased.a, Is.Zero);
        Assert.That(original[0].r, Is.EqualTo(9));
        Assert.That(mask.CleanedFraction, Is.EqualTo(1f));
    }

    [Test]
    public void InvalidDimensionsPixelsAndStrokeAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new MirrorWipeMask(0, 1, new Color32[0]));
        Assert.Throws<ArgumentNullException>(() => new MirrorWipeMask(1, 1, null));
        Assert.Throws<ArgumentException>(() => new MirrorWipeMask(2, 2, new Color32[3]));
        MirrorWipeMask mask = CreateOpaqueMask(1, 1);
        Assert.Throws<ArgumentOutOfRangeException>(() => mask.EraseStroke(Vector2.zero, Vector2.one, Vector2.zero));
        Assert.Throws<ArgumentOutOfRangeException>(() => mask.EraseStroke(new Vector2(float.NaN, 0f), Vector2.one, Vector2.one));
        Assert.Throws<ArgumentOutOfRangeException>(() => mask.GetPixel(1, 0));
    }

    private static MirrorWipeMask CreateOpaqueMask(int width, int height)
    {
        Color32[] pixels = new Color32[width * height];
        for (int i = 0; i < pixels.Length; i++)
        {
            pixels[i] = new Color32(20, 40, 60, 255);
        }

        return new MirrorWipeMask(width, height, pixels);
    }
}
