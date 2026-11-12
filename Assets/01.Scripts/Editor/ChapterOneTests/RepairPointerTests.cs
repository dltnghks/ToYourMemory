using System;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

[Category("CH1")]
public sealed class RepairPointerTests
{
    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
    private const BindingFlags PrivateStatic = BindingFlags.Static | BindingFlags.NonPublic;
    private RepairSewingTests fixture;
    private ChapterOneFlowTestFixture flow;
    private RepairPuzzlePopup popup;
    private RepairSewTarget[] targets;
    private PuzzleItemUseController itemUse;
    private ItemDefinition sewingKit;

    [SetUp]
    public void SetUp()
    {
        fixture = new RepairSewingTests();
        fixture.SetUp();
        flow = Get<ChapterOneFlowTestFixture>(fixture, "fixture");
        popup = Get<RepairPuzzlePopup>(fixture, "popup");
        targets = Get<RepairSewTarget[]>(fixture, "targets");
        itemUse = Get<PuzzleItemUseController>(fixture, "itemUse");
        sewingKit = Get<ItemDefinition>(fixture, "sewingKit");
        Invoke(fixture, "PlaceAllFabrics", false);
        Invoke(fixture, "Cut", targets[0]);
        Assert.That(targets[0].CanUseItem(sewingKit), Is.True);
        Assert.That(targets[1].CutTarget.IsComplete, Is.False);
    }

    [TearDown]
    public void TearDown()
    {
        fixture?.TearDown();
    }

    [Test]
    public void MixedCutAndSew_OnlyReadyHoveredGarmentShowsCenter()
    {
        IPuzzleItemUsePointerProvider provider = popup;
        GameObject ready = Garment(targets[0]).gameObject;
        GameObject uncut = Garment(targets[1]).gameObject;

        Assert.That(provider.ShouldShowPointerCenter(sewingKit, ready, null), Is.True);
        Assert.That(provider.ShouldShowPointerCenter(sewingKit, uncut, null), Is.False);
        Assert.That(provider.ShouldShowPointerCenter(sewingKit, ready, null), Is.True, "Hover changes must be evaluated for each target.");
    }

    [Test]
    public void WrongItemAndCompletedGarment_DoNotShowCenter()
    {
        IPuzzleItemUsePointerProvider provider = popup;
        GameObject ready = Garment(targets[0]).gameObject;
        Assert.That(provider.ShouldShowPointerCenter(null, ready, null), Is.False);
        Assert.That(provider.ShouldShowPointerCenter(flow.Doorknob, ready, null), Is.False);
        Assert.That(provider.ShouldShowPointerCenter(sewingKit, ready, null), Is.True);

        targets[0].OnPointerDown(null);
        targets[0].OnPointerClick(null);
        Assert.That(targets[0].IsComplete, Is.True);
        Assert.That(provider.ShouldShowPointerCenter(sewingKit, ready, null), Is.False);
    }

    [Test]
    public void BlockedHoverAndOtherPopup_DoNotShowCenter()
    {
        IPuzzleItemUsePointerProvider provider = popup;
        GameObject blocker = new GameObject("BlockingTopmostUi");
        GameObject foreignPopup = Object.Instantiate(popup.gameObject);
        try
        {
            RepairSewTarget other = foreignPopup.GetComponentInChildren<RepairSewTarget>(true);
            Assert.That(other, Is.Not.Null);
            Assert.That(provider.ShouldShowPointerCenter(sewingKit, null, null), Is.False);
            Assert.That(provider.ShouldShowPointerCenter(sewingKit, blocker, null), Is.False,
                "The actual topmost UI hit, not an occluded garment, determines hover.");
            Assert.That(provider.ShouldShowPointerCenter(sewingKit, other.gameObject, null), Is.False);
            Assert.That(provider.ShouldShowPointerCenter(sewingKit, null, other), Is.False);
        }
        finally
        {
            Object.DestroyImmediate(blocker);
            Object.DestroyImmediate(foreignPopup);
        }
    }

    [Test]
    public void ActiveUseTarget_TakesPriorityOverTheCurrentHover()
    {
        IPuzzleItemUsePointerProvider provider = popup;
        GameObject uncut = Garment(targets[1]).gameObject;
        GameObject ready = Garment(targets[0]).gameObject;

        Assert.That(provider.ShouldShowPointerCenter(sewingKit, uncut, targets[0]), Is.True);
        Assert.That(provider.ShouldShowPointerCenter(sewingKit, null, targets[0]), Is.True);
        Assert.That(provider.ShouldShowPointerCenter(sewingKit, ready, targets[1]), Is.False,
            "A different hover must not override the in-flight use target.");
        Assert.That(provider.ShouldShowPointerCenter(flow.Doorknob, ready, targets[0]), Is.False);
    }

    [Test]
    public void ActiveCutDrag_HidesCenterEvenOverAnotherReadyGarment()
    {
        IPuzzleItemUsePointerProvider provider = popup;
        RepairCutTarget cut = targets[1].CutTarget;
        SerializedProperty path = new SerializedObject(cut).FindProperty("requiredPath");
        Vector2 first = path.GetArrayElementAtIndex(0).vector2Value;
        Vector2 second = path.GetArrayElementAtIndex(1).vector2Value;
        PointerEventData point = (PointerEventData)typeof(RepairSewingTests).GetMethod("PointerAt", PrivateStatic)
            .Invoke(null, new object[] { cut, Vector2.Lerp(first, second, 0.1f) });

        cut.OnPointerDown(point);
        Assert.That((bool)typeof(RepairCutTarget).GetProperty("IsDragging", PrivateInstance).GetValue(cut), Is.True);
        Assert.That(provider.ShouldShowPointerCenter(sewingKit, Garment(targets[0]).gameObject, null), Is.False);
        Assert.That(provider.ShouldShowPointerCenter(sewingKit, null, targets[0]), Is.False);
        cut.OnPointerUp(point);
        Assert.That((bool)typeof(RepairCutTarget).GetProperty("IsDragging", PrivateInstance).GetValue(cut), Is.False);
        Assert.That(provider.ShouldShowPointerCenter(sewingKit, Garment(targets[0]).gameObject, null), Is.True);
    }

    [Test]
    public void CancelUse_ResetsTheActualIndicatorCenter()
    {
        PuzzleItemUsePointerGraphic graphic = Get<PuzzleItemUsePointerGraphic>(itemUse, "pointerIndicatorGraphic");
        Assert.That(graphic, Is.Not.Null);
        Assert.That(graphic.raycastTarget, Is.False);
        graphic.SetCenterVisible(true);
        Assert.That(graphic.CenterVisible, Is.True);

        itemUse.CancelUse();

        Assert.That(itemUse.IsUsingItem, Is.False);
        Assert.That(graphic.CenterVisible, Is.False);
        Assert.That(graphic.gameObject.activeSelf, Is.False);
    }

    [Test]
    public void PointerMesh_AddsOnlyTheScaledCenterDiskWhenEnabled()
    {
        PuzzleItemUsePointerGraphic graphic = Get<PuzzleItemUsePointerGraphic>(itemUse, "pointerIndicatorGraphic");
        Assert.That(graphic, Is.Not.Null);
        Assert.That(graphic.raycastTarget, Is.False);
        graphic.SetLineWidth(3f);
        MethodInfo populate = typeof(PuzzleItemUsePointerGraphic).GetMethod("OnPopulateMesh", PrivateInstance,
            null, new[] { typeof(VertexHelper) }, null);
        using (VertexHelper ring = new VertexHelper())
        using (VertexHelper filled = new VertexHelper())
        {
            graphic.SetCenterVisible(false);
            populate.Invoke(graphic, new object[] { ring });
            graphic.SetCenterVisible(true);
            populate.Invoke(graphic, new object[] { filled });
            Assert.That(ring.currentVertCount, Is.GreaterThan(0));
            Assert.That(filled.currentVertCount, Is.GreaterThan(ring.currentVertCount));

            UIVertex ringVertex = default;
            UIVertex centerVertex = default;
            UIVertex diskVertex = default;
            ring.PopulateUIVertex(ref ringVertex, 0);
            filled.PopulateUIVertex(ref centerVertex, ring.currentVertCount);
            filled.PopulateUIVertex(ref diskVertex, ring.currentVertCount + 1);
            float radius = Vector3.Distance(ringVertex.position, centerVertex.position);
            float diskRadius = Vector3.Distance(diskVertex.position, centerVertex.position);
            Assert.That(radius, Is.GreaterThan(0f));
            Assert.That(diskRadius / radius, Is.EqualTo(27f / 43f).Within(0.001f));
        }
    }

    private static Image Garment(RepairSewTarget target)
    {
        return (Image)new SerializedObject(target).FindProperty("garmentImage").objectReferenceValue;
    }

    private static T Get<T>(object target, string field)
    {
        return (T)target.GetType().GetField(field, PrivateInstance).GetValue(target);
    }

    private static object Invoke(object target, string method, params object[] arguments)
    {
        return target.GetType().GetMethod(method, PrivateInstance).Invoke(target, arguments);
    }
}
