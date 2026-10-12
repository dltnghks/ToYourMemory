using System.Reflection;
using DG.Tweening;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public sealed class UIButtonMotionTests
{
    private const string PhotoListPrefabPath = "Assets/Resources/UI/Popup/InGame/Album/AlbumPhotoList.prefab";
    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

    private GameObject photoList;

    [SetUp]
    public void SetUp()
    {
        photoList = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PhotoListPrefabPath));
    }

    [TearDown]
    public void TearDown()
    {
        foreach (UIButtonMotion motion in photoList.GetComponentsInChildren<UIButtonMotion>(true))
        {
            typeof(UIButtonMotion).GetMethod("OnDisable", PrivateInstance).Invoke(motion, null);
        }

        Object.DestroyImmediate(photoList);
    }

    [TestCase("MemorySlot01")]
    [TestCase("MemorySlot02")]
    [TestCase("MemorySlot03")]
    [TestCase("MemorySlot04")]
    public void PhotoHover_ExitRestoresFrameBelowTapeBeforeShrinkCompletes(string slotName)
    {
        UIButtonMotion motion = CreateMotion(slotName, out RectTransform frame);
        int originalSlotIndex = motion.transform.GetSiblingIndex();
        int originalFrameIndex = frame.GetSiblingIndex();
        Vector3 originalScale = frame.localScale;

        motion.OnPointerEnter(null);
        DOTween.Complete(frame, true);
        Assert.AreEqual(frame.parent.childCount - 1, frame.GetSiblingIndex());
        Assert.Greater(frame.localScale.x, originalScale.x);

        motion.OnPointerExit(null);
        Assert.AreEqual(originalFrameIndex, frame.GetSiblingIndex(), "Frame must return below the tape on pointer exit.");
        Assert.AreEqual(originalSlotIndex, motion.transform.GetSiblingIndex());
        DOTween.Complete(frame, true);
        Assert.That(Vector3.Distance(originalScale, frame.localScale), Is.LessThan(0.0001f));
    }

    [Test]
    public void PhotoHover_CancelledShrinkCannotLeaveFrameAboveTape()
    {
        UIButtonMotion motion = CreateMotion("MemorySlot01", out RectTransform frame);
        int originalFrameIndex = frame.GetSiblingIndex();
        for (int i = 0; i < 3; i++)
        {
            motion.OnPointerEnter(null);
            DOTween.Complete(frame, true);
            motion.OnPointerExit(null);
            DOTween.Kill(frame);
            Assert.AreEqual(originalFrameIndex, frame.GetSiblingIndex());
        }
    }

    [Test]
    public void PhotoHover_MovingBetweenPhotosKeepsTheirOriginalOrder()
    {
        UIButtonMotion first = CreateMotion("MemorySlot01", out RectTransform firstFrame);
        UIButtonMotion second = CreateMotion("MemorySlot02", out RectTransform secondFrame);
        int firstIndex = first.transform.GetSiblingIndex();
        int secondIndex = second.transform.GetSiblingIndex();
        int firstFrameIndex = firstFrame.GetSiblingIndex();
        int secondFrameIndex = secondFrame.GetSiblingIndex();

        first.OnPointerEnter(null);
        first.OnPointerExit(null);
        second.OnPointerEnter(null);
        DOTween.Kill(firstFrame);
        second.OnPointerExit(null);
        DOTween.Kill(secondFrame);

        Assert.AreEqual(firstIndex, first.transform.GetSiblingIndex());
        Assert.AreEqual(secondIndex, second.transform.GetSiblingIndex());
        Assert.AreEqual(firstFrameIndex, firstFrame.GetSiblingIndex());
        Assert.AreEqual(secondFrameIndex, secondFrame.GetSiblingIndex());
    }

    [TestCase("MemorySlot01")]
    [TestCase("MemorySlot02")]
    [TestCase("MemorySlot03")]
    [TestCase("MemorySlot04")]
    public void PhotoHover_ReopeningListRestoresOriginalOrder(string slotName)
    {
        UIButtonMotion motion = CreateMotion(slotName, out RectTransform frame);
        int originalSlotIndex = motion.transform.GetSiblingIndex();
        int originalFrameIndex = frame.GetSiblingIndex();
        for (int i = 0; i < 3; i++)
        {
            motion.OnPointerEnter(null);
            DOTween.Complete(frame, true);
            photoList.SetActive(false);
            typeof(UIButtonMotion).GetMethod("OnDisable", PrivateInstance).Invoke(motion, null);
            photoList.SetActive(true);
            typeof(UIButtonMotion).GetMethod("OnEnable", PrivateInstance).Invoke(motion, null);
            Canvas.ForceUpdateCanvases();

            Assert.AreEqual(originalSlotIndex, motion.transform.GetSiblingIndex());
            Assert.AreEqual(originalFrameIndex, frame.GetSiblingIndex());
            Assert.That(Vector3.Distance(Vector3.one, frame.localScale), Is.LessThan(0.0001f));
        }
    }

    private UIButtonMotion CreateMotion(string slotName, out RectTransform frame)
    {
        UIButtonMotion motion = photoList.transform.Find(slotName).GetComponent<UIButtonMotion>();
        motion.GetComponent<UnityEngine.UI.Button>().interactable = true;
        SerializedObject data = new SerializedObject(motion);
        frame = data.FindProperty("motionTarget").objectReferenceValue as RectTransform;
        typeof(UIButtonMotion).GetMethod("OnEnable", PrivateInstance).Invoke(motion, null);
        return motion;
    }
}
