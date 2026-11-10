using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public sealed class SettingsMouseSelectionTests
{
    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
    private const BindingFlags PrivateStatic = BindingFlags.Static | BindingFlags.NonPublic;
    private SettingsAudioPreviewTests fixture;
    private SettingsManager settings;
    private UISettingPopup popup;
    private GameObject popupObject;
    private Scene eventScene;
    private GameObject eventObject;
    private EventSystem events;
    private List<EventSystem> registeredEvents;
    private List<EventSystem> savedEvents;

    [SetUp]
    public void SetUp()
    {
        registeredEvents = (List<EventSystem>)typeof(EventSystem).GetField("m_EventSystems", PrivateStatic).GetValue(null);
        savedEvents = new List<EventSystem>(registeredEvents);
        eventScene = EditorSceneManager.NewPreviewScene();
        eventObject = new GameObject("SettingsMouseTestEvents", typeof(EventSystem));
        SceneManager.MoveGameObjectToScene(eventObject, eventScene);
        events = eventObject.GetComponent<EventSystem>();
        if (!registeredEvents.Contains(events)) { Invoke(events, "OnEnable"); }
        EventSystem.current = events;
        fixture = new SettingsAudioPreviewTests();
        fixture.SetUp();
        settings = Get<SettingsManager>(fixture, "settings");
        popup = Get<UISettingPopup>(fixture, "popup");
        popupObject = Get<GameObject>(fixture, "popupObject");
        foreach (SettingChoiceOption option in popupObject.GetComponentsInChildren<SettingChoiceOption>(true)) { Invoke(option, "Awake"); }
        foreach (SettingToggleOption option in popupObject.GetComponentsInChildren<SettingToggleOption>(true)) { Invoke(option, "Awake"); }
    }

    [TearDown]
    public void TearDown()
    {
        try
        {
            fixture?.TearDown();
            if (events != null && registeredEvents.Contains(events)) { Invoke(events, "OnDisable"); }
            registeredEvents.Clear();
            registeredEvents.AddRange(savedEvents);
            if (eventObject != null) { Object.DestroyImmediate(eventObject); }
            if (eventScene.IsValid()) { EditorSceneManager.ClosePreviewScene(eventScene); }
        }
        finally
        {
            registeredEvents.Clear();
            registeredEvents.AddRange(savedEvents);
        }
    }

    [Test]
    public void PopupAndAllOptions_AreMouseOnlyWithoutInitialFocus()
    {
        AssertMouseInputTarget();
        AssertNoBorders();
        Selectable[] controls = popupObject.GetComponentsInChildren<Selectable>(true);
        Assert.That(controls.Length, Is.GreaterThan(0));
        foreach (Selectable control in controls)
        {
            Assert.That(control.navigation.mode, Is.EqualTo(Navigation.Mode.None), control.name);
        }
    }

    [Test]
    public void BlankRowLeftClick_OnlyShowsItsBorder()
    {
        Show(SettingCategory.Graphics);
        Transform row = Row(SettingOptionId.QualityLevel);
        Graphic background = row.Find("Background").GetComponent<Graphic>();
        Assert.That(background.raycastTarget, Is.True);
        string before = JsonUtility.ToJson(settings.Runtime);

        PointerEventData pointer = Pointer(PointerEventData.InputButton.Left);
        GameObject handler = ExecuteEvents.ExecuteHierarchy(background.gameObject, pointer, ExecuteEvents.pointerDownHandler);

        Assert.That(handler, Is.SameAs(row.gameObject));
        Assert.That(JsonUtility.ToJson(settings.Runtime), Is.EqualTo(before));
        AssertMouseInputTarget();
        AssertBorder(row);
    }

    [Test]
    public void ChildButtonAndSlider_PointerDownShowBorderWithoutChangingValues()
    {
        Show(SettingCategory.Graphics);
        Transform quality = Row(SettingOptionId.QualityLevel);
        Button choiceButton = quality.GetComponentsInChildren<Button>(true).First(button => button.IsInteractable());
        string beforeChoice = JsonUtility.ToJson(settings.Runtime);
        ExecuteEvents.Execute(choiceButton.gameObject, Pointer(PointerEventData.InputButton.Left), ExecuteEvents.pointerDownHandler);
        Assert.That(JsonUtility.ToJson(settings.Runtime), Is.EqualTo(beforeChoice));
        AssertMouseInputTarget();
        AssertBorder(quality);

        Transform brightness = Row(SettingOptionId.Brightness);
        Slider slider = brightness.GetComponentInChildren<Slider>(true);
        string beforeSlider = JsonUtility.ToJson(settings.Runtime);
        // A child slider's pointer event is delivered to both Selectable and the row feedback component.
        // Dispatch the component directly to isolate focus feedback from slider's position-dependent drag.
        SettingOptionFocus focus = slider.GetComponent<SettingOptionFocus>();
        Assert.That(focus, Is.Not.Null);
        focus.OnPointerDown(Pointer(PointerEventData.InputButton.Left));
        Assert.That(JsonUtility.ToJson(settings.Runtime), Is.EqualTo(beforeSlider));
        AssertMouseInputTarget();
        AssertBorder(brightness);
    }

    [Test]
    public void SwitchingRows_RestoresPreviousSiblingOrderAndKeepsOneBorder()
    {
        Show(SettingCategory.Graphics);
        Transform first = Row(SettingOptionId.ScreenMode);
        Transform second = Row(SettingOptionId.QualityLevel);
        int firstIndex = first.GetSiblingIndex();
        int secondIndex = second.GetSiblingIndex();

        ClickBackground(first, PointerEventData.InputButton.Left);
        AssertBorder(first);
        Assert.That(first.GetSiblingIndex(), Is.EqualTo(first.parent.childCount - 1));
        ClickBackground(second, PointerEventData.InputButton.Left);
        AssertBorder(second);
        Assert.That(first.GetSiblingIndex(), Is.LessThan(second.GetSiblingIndex()));
        Assert.That(second.GetSiblingIndex(), Is.EqualTo(second.parent.childCount - 1));

        Show(SettingCategory.Audio);
        AssertNoBorders();
        Assert.That(first.GetSiblingIndex(), Is.EqualTo(firstIndex));
        Assert.That(second.GetSiblingIndex(), Is.EqualTo(secondIndex));
        AssertMouseInputTarget();
    }

    [Test]
    public void RightClickAndDisabledRows_DoNotChangeTheActiveBorderOrValues()
    {
        Show(SettingCategory.Graphics);
        Transform first = Row(SettingOptionId.ScreenMode);
        ClickBackground(first, PointerEventData.InputButton.Left);
        string before = JsonUtility.ToJson(settings.Runtime);
        ClickBackground(Row(SettingOptionId.QualityLevel), PointerEventData.InputButton.Right);
        AssertBorder(first);
        Assert.That(JsonUtility.ToJson(settings.Runtime), Is.EqualTo(before));
        AssertMouseInputTarget();

        Show(SettingCategory.Game);
        Transform hint = Row(SettingOptionId.AutoHint);
        ClickBackground(hint, PointerEventData.InputButton.Left);
        Transform language = Row(SettingOptionId.Language);
        Assert.That(language.GetComponentsInChildren<Selectable>(true).All(control => !control.interactable), Is.True);
        ClickBackground(language, PointerEventData.InputButton.Left);
        AssertBorder(hint);
        Assert.That(JsonUtility.ToJson(settings.Runtime), Is.EqualTo(before));
        AssertMouseInputTarget();
    }

    [Test]
    public void OptionChangesPreviewImmediatelyAndTabResetCloseClearFeedback()
    {
        Show(SettingCategory.Game);
        SettingToggleOption hint = popupObject.GetComponentsInChildren<SettingToggleOption>(true)
            .Single(option => option.OptionId == SettingOptionId.AutoHint);
        Button off = (Button)new UnityEditor.SerializedObject(hint).FindProperty("offButton").objectReferenceValue;
        ExecuteEvents.Execute(off.gameObject, Pointer(PointerEventData.InputButton.Left), ExecuteEvents.pointerDownHandler);
        AssertBorder(hint.transform);
        off.onClick.Invoke();
        Assert.That(settings.Runtime.Game.AutoHint, Is.False);
        Assert.That(settings.Current.Game.AutoHint, Is.True);
        AssertMouseInputTarget();

        Show(SettingCategory.Graphics);
        AssertNoBorders();
        SettingSliderOption brightness = popupObject.GetComponentsInChildren<SettingSliderOption>(true)
            .Single(option => option.OptionId == SettingOptionId.Brightness);
        Slider slider = brightness.GetComponentInChildren<Slider>(true);
        slider.GetComponent<SettingOptionFocus>().OnPointerDown(Pointer(PointerEventData.InputButton.Left));
        slider.value = 0.4f;
        Assert.That(settings.Runtime.Graphics.Brightness, Is.EqualTo(0.4f).Within(0.0001f));
        AssertBorder(brightness.transform);
        AssertMouseInputTarget();

        popupObject.GetComponentsInChildren<Button>(true).Single(button => button.name == "ResetButton").onClick.Invoke();
        Assert.That(settings.Runtime.Game.AutoHint, Is.True);
        Assert.That(settings.Runtime.Graphics.Brightness, Is.EqualTo(1f).Within(0.0001f));
        AssertNoBorders();
        AssertMouseInputTarget();

        ClickBackground(Row(SettingOptionId.QualityLevel), PointerEventData.InputButton.Left);
        AssertBorder(Row(SettingOptionId.QualityLevel));
        popup.Close();
        AssertNoBorders();
        Assert.That(events.currentSelectedGameObject, Is.Null);
    }

    private PointerEventData Pointer(PointerEventData.InputButton button)
    {
        return new PointerEventData(events) { button = button };
    }

    private void ClickBackground(Transform row, PointerEventData.InputButton button)
    {
        Graphic background = row.Find("Background").GetComponent<Graphic>();
        ExecuteEvents.ExecuteHierarchy(background.gameObject, Pointer(button), ExecuteEvents.pointerDownHandler);
    }

    private void Show(SettingCategory category)
    {
        typeof(UISettingPopup).GetMethod("ShowCategory", PrivateInstance).Invoke(popup, new object[] { category });
    }

    private void AssertMouseInputTarget()
    {
        GameObject selected = events.currentSelectedGameObject;
        Assert.That(selected == null || selected == popup.gameObject, Is.True,
            "Mouse feedback must not select an interactive keyboard target.");
    }

    private void AssertBorder(Transform row)
    {
        Image[] borders = popupObject.GetComponentsInChildren<Image>(true)
            .Where(image => image.name == "HighlightBorder" && image.gameObject.activeInHierarchy).ToArray();
        Assert.That(borders, Has.Length.EqualTo(1));
        Assert.That(borders[0].transform.IsChildOf(row), Is.True);
    }

    private void AssertNoBorders()
    {
        Assert.That(popupObject.GetComponentsInChildren<Image>(true)
            .Count(image => image.name == "HighlightBorder" && image.gameObject.activeInHierarchy), Is.Zero);
    }

    private Transform Row(SettingOptionId id)
    {
        foreach (SettingChoiceOption option in popupObject.GetComponentsInChildren<SettingChoiceOption>(true))
        {
            if (option.OptionId == id) { return option.transform; }
        }
        foreach (SettingSliderOption option in popupObject.GetComponentsInChildren<SettingSliderOption>(true))
        {
            if (option.OptionId == id) { return option.transform; }
        }
        foreach (SettingToggleOption option in popupObject.GetComponentsInChildren<SettingToggleOption>(true))
        {
            if (option.OptionId == id) { return option.transform; }
        }
        throw new InvalidOperationException("Missing settings row: " + id);
    }

    private static T Get<T>(object target, string field)
    {
        return (T)target.GetType().GetField(field, PrivateInstance).GetValue(target);
    }

    private static void Invoke(object target, string method)
    {
        target.GetType().GetMethod(method, PrivateInstance).Invoke(target, null);
    }
}
