using NUnit.Framework;
using UnityEngine;

public sealed class UIPresentationStateTests
{
    private GameObject testObject;
    private TestPopup popup;
    private CanvasGroup canvasGroup;

    [SetUp]
    public void SetUp()
    {
        testObject = new GameObject("UIPresentationStateTests", typeof(RectTransform), typeof(CanvasGroup));
        canvasGroup = testObject.GetComponent<CanvasGroup>();
        popup = testObject.AddComponent<TestPopup>();
    }

    [TearDown]
    public void TearDown()
    {
        if (testObject != null)
        {
            Object.DestroyImmediate(testObject);
        }
    }

    [Test]
    public void Show_WithoutPresentation_BecomesVisibleAndInteractable()
    {
        popup.Show();

        Assert.IsTrue(popup.IsOpen);
        Assert.AreEqual(UIPresentationState.Visible, popup.PresentationState);
        Assert.AreEqual(1f, canvasGroup.alpha);
        Assert.IsTrue(canvasGroup.interactable);
        Assert.IsTrue(canvasGroup.blocksRaycasts);
    }

    [Test]
    public void Hide_WithoutPresentation_CompletesBeforeDeactivation()
    {
        popup.Show();
        popup.Hide();

        Assert.IsFalse(popup.IsOpen);
        Assert.AreEqual(UIPresentationState.Hidden, popup.PresentationState);
        Assert.AreEqual(0f, canvasGroup.alpha);
        Assert.IsFalse(canvasGroup.interactable);
        Assert.IsFalse(canvasGroup.blocksRaycasts);
        Assert.IsFalse(testObject.activeSelf);
    }

    private sealed class TestPopup : UIPopupBase
    {
    }
}